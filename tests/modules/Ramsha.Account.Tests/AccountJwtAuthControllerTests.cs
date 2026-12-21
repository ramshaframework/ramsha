using System.IdentityModel.Tokens.Jwt;
using System.Linq.Expressions;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.Account.Auth.JwtAuth;
using Ramsha.AspNetCore;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Identity.Domain;
using Ramsha.Jwt.Domain;
using SignInResult = Microsoft.AspNetCore.Identity.SignInResult;
using JwtController = Ramsha.Account.Auth.JwtAuth.AccountController<
    Ramsha.Identity.Domain.RamshaIdentityUser, System.Guid,
    Ramsha.Account.Auth.JwtAuth.RamshaJwtAuthenticateRequest,
    Ramsha.Account.Auth.JwtAuth.RamshaJwtRefreshRequest,
    Ramsha.Account.Auth.JwtAuth.RamshaJwtAuthResponse>;

namespace Ramsha.Tests;

public sealed class AccountJwtAuthControllerTests : IDisposable
{
    private const string SigningKey = "ramsha-auth-flow-test-signing-key-not-for-production-1234567890";

    private readonly Mock<UserManager<RamshaIdentityUser>> _users;
    private readonly Mock<IUserClaimsPrincipalFactory<RamshaIdentityUser>> _claims = new();
    private readonly Mock<SignInManager<RamshaIdentityUser>> _signIn;
    private readonly Mock<IRefreshTokenRepository> _repository = new();
    private readonly Mock<IRamshaCookieService> _cookies = new();
    private readonly RefreshTokenManager _tokens;
    private readonly JwtController _controller;
    private readonly RamshaIdentityUser _user = new(Guid.NewGuid(), "alice")
    {
        Email = "alice@example.com",
        EmailConfirmed = true
    };

    public AccountJwtAuthControllerTests()
    {
        _users = new Mock<UserManager<RamshaIdentityUser>>(
            Mock.Of<IUserStore<RamshaIdentityUser>>(),
            Options.Create(new IdentityOptions()),
            Mock.Of<IPasswordHasher<RamshaIdentityUser>>(),
            Array.Empty<IUserValidator<RamshaIdentityUser>>(),
            Array.Empty<IPasswordValidator<RamshaIdentityUser>>(),
            Mock.Of<ILookupNormalizer>(),
            new IdentityErrorDescriber(),
            Mock.Of<IServiceProvider>(),
            NullLogger<UserManager<RamshaIdentityUser>>.Instance);

        _claims
            .Setup(c => c.CreateAsync(_user))
            .ReturnsAsync(new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, _user.Id.ToString()),
                new Claim(ClaimTypes.Name, _user.UserName!),
                new Claim(ClaimTypes.Role, "Member")
            ], "test")));

        _signIn = new Mock<SignInManager<RamshaIdentityUser>>(
            _users.Object,
            Mock.Of<IHttpContextAccessor>(),
            _claims.Object,
            Options.Create(new IdentityOptions()),
            NullLogger<SignInManager<RamshaIdentityUser>>.Instance,
            Mock.Of<IAuthenticationSchemeProvider>(),
            Mock.Of<IUserConfirmation<RamshaIdentityUser>>());

        _tokens = new RefreshTokenManager(_repository.Object);

        var refreshOptions = Mock.Of<IOptionsSnapshot<RamshaRefreshTokenOptions>>(
            o => o.Value == new RamshaRefreshTokenOptions());
        var jwtOptions = Mock.Of<IOptionsSnapshot<RamshaJwTValidationOptions>>(
            o => o.Value == new RamshaJwTValidationOptions
            {
                Issuer = "tests",
                Audience = "tests",
                SecurityKey = SigningKey,
                AccessTokenExpiration = TimeSpan.FromMinutes(15)
            });

        _controller = new JwtController(
            _users.Object,
            _signIn.Object,
            _tokens,
            _repository.Object,
            jwtOptions,
            refreshOptions,
            _cookies.Object,
            new RefreshTokenGenerator(refreshOptions))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
    }

    [Fact]
    public async Task AuthenticateAsync_returns_bad_request_when_user_does_not_exist()
    {
        // Arrange
        _users.Setup(u => u.FindByNameAsync("ghost")).ReturnsAsync((RamshaIdentityUser?)null);

        // Act
        var result = await _controller.AuthenticateAsync(new() { UserName = "ghost", Password = "pw" });

        // Assert
        Assert.Null(result.Value);
        var error = Assert.IsType<RamshaActionResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, error.StatusCode);
    }

    [Fact]
    public async Task AuthenticateAsync_returns_bad_request_when_password_is_invalid()
    {
        // Arrange
        _users.Setup(u => u.FindByNameAsync("alice")).ReturnsAsync(_user);
        _signIn
            .Setup(s => s.PasswordSignInAsync("alice", "wrong", false, false))
            .ReturnsAsync(SignInResult.Failed);

        // Act
        var result = await _controller.AuthenticateAsync(new() { UserName = "alice", Password = "wrong" });

        // Assert
        Assert.Null(result.Value);
        var error = Assert.IsType<RamshaActionResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, error.StatusCode);
    }

    [Fact]
    public async Task AuthenticateAsync_creates_refresh_token_and_sets_cookie_when_none_active()
    {
        // Arrange
        ArrangeValidSignIn();
        _users.Setup(u => u.UpdateAsync(_user)).ReturnsAsync(IdentityResult.Success);
        _repository.Setup(r => r.GetAllActiveForUser(_user.Id.ToString())).ReturnsAsync([]);

        // Act
        var result = await _controller.AuthenticateAsync(new() { UserName = "alice", Password = "correct" });

        // Assert
        Assert.Null(result.Result);
        var response = Assert.IsType<RamshaJwtAuthResponse>(result.Value);
        Assert.Equal(_user.Id.ToString(), response.UserId);
        Assert.Equal("alice", response.Username);
        Assert.True(response.IsVerified);
        Assert.Equal(["Member"], response.Role);

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(response.AccessToken);
        Assert.Contains(jwt.Claims, c => c.Type == ClaimTypes.NameIdentifier && c.Value == _user.Id.ToString());

        _repository.Verify(
            r => r.AddAsync(It.IsAny<RamshaRefreshToken>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()),
            Times.Once);
        _cookies.Verify(
            c => c.SetCookieValue(
                RamshaJwtAuthCookiesNames.RefreshToken,
                It.IsAny<string>(),
                It.Is<CookieOptions>(o => o.HttpOnly && o.Secure)),
            Times.Once);
    }

    [Fact]
    public async Task AuthenticateAsync_reuses_existing_active_refresh_token()
    {
        // Arrange
        var existing = await _tokens.CreateAsync(_user.Id.ToString(), "existing-active", DateTime.UtcNow.AddDays(5));
        _repository.Invocations.Clear();
        ArrangeValidSignIn();
        _repository.Setup(r => r.GetAllActiveForUser(_user.Id.ToString())).ReturnsAsync([existing]);

        // Act
        var result = await _controller.AuthenticateAsync(new() { UserName = "alice", Password = "correct" });

        // Assert
        Assert.NotNull(result.Value);
        _repository.Verify(
            r => r.AddAsync(It.IsAny<RamshaRefreshToken>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()),
            Times.Never);
        _cookies.Verify(
            c => c.SetCookieValue(
                RamshaJwtAuthCookiesNames.RefreshToken,
                "existing-active",
                It.IsAny<CookieOptions>()),
            Times.Once);
    }

    [Fact]
    public async Task RevokeAsync_returns_not_found_when_no_token_is_provided()
    {
        // Act
        var result = Assert.IsType<RamshaActionResult>(await _controller.RevokeAsync());

        // Assert
        Assert.Equal(StatusCodes.Status404NotFound, result.StatusCode);
    }

    [Fact]
    public async Task RevokeAsync_returns_not_found_when_token_does_not_exist()
    {
        // Arrange
        SetupFindToken(null);

        // Act
        var result = Assert.IsType<RamshaActionResult>(await _controller.RevokeAsync("unknown"));

        // Assert
        Assert.Equal(StatusCodes.Status404NotFound, result.StatusCode);
    }

    [Fact]
    public async Task RevokeAsync_reads_cookie_revokes_token_and_signs_out_when_autoSignout_is_true()
    {
        // Arrange
        var token = await _tokens.CreateAsync(_user.Id.ToString(), "cookie-tok", DateTime.UtcNow.AddDays(1));
        _cookies.Setup(c => c.GetCookieValue(RamshaJwtAuthCookiesNames.RefreshToken)).Returns(token.Token);
        SetupFindToken(token);

        // Act
        var result = Assert.IsType<RamshaActionResult>(await _controller.RevokeAsync(autoSignout: true));

        // Assert
        Assert.Equal(StatusCodes.Status200OK, result.StatusCode);
        Assert.True(token.IsRevoked);
        _signIn.Verify(s => s.SignOutAsync(), Times.Once);
        _cookies.Verify(c => c.RemoveCookie(RamshaJwtAuthCookiesNames.RefreshToken), Times.Once);
    }

    [Fact]
    public async Task RevokeAsync_skips_sign_out_when_autoSignout_is_false()
    {
        // Arrange
        var token = await _tokens.CreateAsync(_user.Id.ToString(), "no-signout-tok", DateTime.UtcNow.AddDays(1));
        SetupFindToken(token);

        // Act
        var result = Assert.IsType<RamshaActionResult>(await _controller.RevokeAsync("no-signout-tok", autoSignout: false));

        // Assert
        Assert.Equal(StatusCodes.Status200OK, result.StatusCode);
        Assert.True(token.IsRevoked);
        _signIn.Verify(s => s.SignOutAsync(), Times.Never);
        _cookies.Verify(c => c.RemoveCookie(RamshaJwtAuthCookiesNames.RefreshToken), Times.Once);
    }

    private void ArrangeValidSignIn()
    {
        _users.Setup(u => u.FindByNameAsync("alice")).ReturnsAsync(_user);
        _users.Setup(u => u.GetRolesAsync(_user)).ReturnsAsync(["Member"]);
        _users.Setup(u => u.UpdateSecurityStampAsync(_user)).ReturnsAsync(IdentityResult.Success);
        _signIn
            .Setup(s => s.PasswordSignInAsync("alice", "correct", false, false))
            .ReturnsAsync(SignInResult.Success);
    }

    private void SetupFindToken(RamshaRefreshToken? token)
    {
        _repository
            .Setup(r => r.FindAsync(
                It.IsAny<Expression<Func<RamshaRefreshToken, bool>>>(),
                It.IsAny<IEnumerable<Expression<Func<RamshaRefreshToken, object>>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(token);
    }

    public void Dispose() => _users.Object.Dispose();
}
