using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json;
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
    private readonly List<string> _cookiesWritten = [];
    private readonly RamshaRefreshTokenOptions _refreshOptions = new();
    private readonly RecordingLogger<JwtController> _logger = new();
    private readonly RefreshTokenManager _tokens;
    private readonly JwtController _controller;
    private readonly RamshaIdentityUser _user = new(Guid.NewGuid(), "alice")
    {
        Email = "alice@example.com",
        EmailConfirmed = true,
        SecurityStamp = "stable-stamp"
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
                new Claim(ClaimTypes.Role, "Member"),
                new Claim("AspNet.Identity.SecurityStamp", _user.SecurityStamp!)
            ], "test")));

        _signIn = new Mock<SignInManager<RamshaIdentityUser>>(
            _users.Object,
            Mock.Of<IHttpContextAccessor>(),
            _claims.Object,
            Options.Create(new IdentityOptions()),
            NullLogger<SignInManager<RamshaIdentityUser>>.Instance,
            Mock.Of<IAuthenticationSchemeProvider>(),
            Mock.Of<IUserConfirmation<RamshaIdentityUser>>());

        _cookies.Setup(c => c.SetCookieValue(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CookieOptions>()))
            .Callback<string, string, CookieOptions>((_, value, _) => _cookiesWritten.Add(value));
        _tokens = new RefreshTokenManager(_repository.Object);

        var refreshOptions = new Mock<IOptionsSnapshot<RamshaRefreshTokenOptions>>();
        refreshOptions.SetupGet(o => o.Value).Returns(_refreshOptions);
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
            refreshOptions.Object,
            _cookies.Object,
            new RefreshTokenGenerator(refreshOptions.Object),
            _logger)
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
            .Setup(s => s.PasswordSignInAsync("alice", "wrong", false, true))
            .ReturnsAsync(SignInResult.Failed);

        // Act
        var result = await _controller.AuthenticateAsync(new() { UserName = "alice", Password = "wrong" });

        // Assert
        Assert.Null(result.Value);
        var error = Assert.IsType<RamshaActionResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, error.StatusCode);
        _signIn.Verify(s => s.PasswordSignInAsync("alice", "wrong", false, true), Times.Once);
        var entry = Assert.Single(_logger.Entries);
        Assert.Equal(JwtAuthSecurityEvents.LoginFailed, entry.Event);
        Assert.DoesNotContain("wrong", entry.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("alice", entry.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AuthenticateAsync_creates_refresh_token_and_sets_cookie_without_changing_security_stamp()
    {
        // Arrange
        ArrangeValidSignIn();

        // Act
        var result = await _controller.AuthenticateAsync(new() { UserName = "alice", Password = "correct" });

        // Assert
        Assert.Null(result.Result);
        var response = Assert.IsType<RamshaJwtAuthResponse>(result.Value);
        Assert.Equal(_user.Id.ToString(), response.UserId);
        Assert.Equal("alice", response.Username);
        Assert.True(response.IsVerified);
        Assert.Equal(["Member"], response.Role);
        Assert.Null(response.RefreshToken);
        Assert.Single(_cookiesWritten);
        Assert.Equal("stable-stamp", _user.SecurityStamp);

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(response.AccessToken);
        Assert.Contains(jwt.Claims, c => c.Type == ClaimTypes.NameIdentifier && c.Value == _user.Id.ToString());
        Assert.Contains(jwt.Claims, c => c.Type == "AspNet.Identity.SecurityStamp" && c.Value == "stable-stamp");

        _repository.Verify(
            r => r.AddAsync(It.Is<RamshaRefreshToken>(t => t.Token == _cookiesWritten[0] && t.UserId == _user.Id.ToString()),
                It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Once);
        _cookies.Verify(
            c => c.SetCookieValue(
                RamshaJwtAuthCookiesNames.RefreshToken,
                _cookiesWritten[0],
                It.Is<CookieOptions>(o => o.HttpOnly && o.Secure)),
            Times.Once);
        _users.Verify(u => u.UpdateSecurityStampAsync(It.IsAny<RamshaIdentityUser>()), Times.Never);
        _users.Verify(u => u.UpdateAsync(It.IsAny<RamshaIdentityUser>()), Times.Never);
        _signIn.Verify(s => s.PasswordSignInAsync("alice", "correct", false, true), Times.Once);
    }

    [Fact]
    public void Authenticate_response_omits_a_null_refresh_token_when_serialized()
    {
        var response = new RamshaJwtAuthResponse
        {
            UserId = _user.Id.ToString(),
            Username = _user.UserName!,
            Email = _user.Email!,
            Role = ["Member"],
            IsVerified = true,
            AccessToken = "access",
            RefreshTokenExpiration = DateTime.UtcNow.AddDays(1)
        };

        var json = JsonSerializer.Serialize(response);

        using var document = JsonDocument.Parse(json);
        Assert.False(document.RootElement.TryGetProperty("RefreshToken", out _));
    }

    [Fact]
    public async Task AuthenticateAsync_returns_refresh_token_only_when_return_in_response_option_is_enabled()
    {
        ArrangeValidSignIn();
        _refreshOptions.ReturnRefreshTokenInResponse = true;

        var result = await _controller.AuthenticateAsync(new() { UserName = "alice", Password = "correct" });

        var response = Assert.IsType<RamshaJwtAuthResponse>(result.Value);
        Assert.False(string.IsNullOrEmpty(response.RefreshToken));
        Assert.Equal(_cookiesWritten.Single(), response.RefreshToken);
        Assert.Contains("\"RefreshToken\"", JsonSerializer.Serialize(response));
    }

    [Fact]
    public async Task AuthenticateAsync_creates_distinct_refresh_tokens_for_multiple_logins_without_reusing_existing_session()
    {
        var existing = await _tokens.CreateAsync(_user.Id.ToString(), "existing-active", DateTime.UtcNow.AddDays(5));
        _repository.Invocations.Clear();
        ArrangeValidSignIn();
        _repository.Setup(r => r.GetAllActiveForUser(_user.Id.ToString())).ReturnsAsync([existing]);

        var first = await _controller.AuthenticateAsync(new() { UserName = "alice", Password = "correct" });
        var second = await _controller.AuthenticateAsync(new() { UserName = "alice", Password = "correct" });

        Assert.Null(first.Value?.RefreshToken);
        Assert.Null(second.Value?.RefreshToken);
        var firstToken = _cookiesWritten[0];
        var secondToken = _cookiesWritten[1];
        Assert.NotEqual(existing.Token, firstToken);
        Assert.NotEqual(existing.Token, secondToken);
        Assert.NotEqual(firstToken, secondToken);
        Assert.True(existing.IsActive);
        _repository.Verify(
            r => r.AddAsync(It.IsAny<RamshaRefreshToken>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()),
            Times.Exactly(2));
        _repository.Verify(r => r.GetAllActiveForUser(It.IsAny<string>()), Times.Never);
        _cookies.Verify(c => c.SetCookieValue(RamshaJwtAuthCookiesNames.RefreshToken, firstToken,
            It.IsAny<CookieOptions>()), Times.Once);
        _cookies.Verify(c => c.SetCookieValue(RamshaJwtAuthCookiesNames.RefreshToken, secondToken,
            It.IsAny<CookieOptions>()), Times.Once);
        _users.Verify(u => u.UpdateSecurityStampAsync(It.IsAny<RamshaIdentityUser>()), Times.Never);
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
        _signIn
            .Setup(s => s.PasswordSignInAsync("alice", "correct", false, true))
            .ReturnsAsync(SignInResult.Success);
    }

    private void SetupFindToken(RamshaRefreshToken? token)
    {
        _repository
            .Setup(r => r.FindByTokenAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(token);
    }

    public void Dispose() => _users.Object.Dispose();
}
