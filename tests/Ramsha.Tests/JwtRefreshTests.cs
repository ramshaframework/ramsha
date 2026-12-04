using System.IdentityModel.Tokens.Jwt;
using System.Linq.Expressions;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Moq;
using Ramsha.Account.Auth.JwtAuth;
using Ramsha.AspNetCore;
using Ramsha.Identity.Domain;
using Ramsha.Jwt.Domain;
using Controller = Ramsha.Account.Auth.JwtAuth.AccountController<
    Ramsha.Identity.Domain.RamshaIdentityUser, System.Guid,
    Ramsha.Account.Auth.JwtAuth.RamshaJwtAuthenticateRequest,
    Ramsha.Account.Auth.JwtAuth.RamshaJwtRefreshRequest,
    Ramsha.Account.Auth.JwtAuth.RamshaJwtAuthResponse>;

namespace Ramsha.Tests;

public sealed class JwtRefreshTests : IDisposable
{
    private const string Key = "ramsha-regression-test-signing-key-not-for-production-1234567890";
    private readonly Mock<IRefreshTokenRepository> _repository = new();
    private readonly Mock<IRamshaCookieService> _cookies = new();
    private readonly Mock<IUserClaimsPrincipalFactory<RamshaIdentityUser>> _claims = new();
    private readonly Mock<UserManager<RamshaIdentityUser>> _users;
    private readonly RefreshTokenManager _tokens;
    private readonly Controller _controller;
    private readonly RamshaIdentityUser _owner = new(Guid.NewGuid(), "owner");

    public JwtRefreshTests()
    {
        _users = new Mock<UserManager<RamshaIdentityUser>>(
            Mock.Of<IUserStore<RamshaIdentityUser>>(), Options.Create(new IdentityOptions()),
            Mock.Of<IPasswordHasher<RamshaIdentityUser>>(), Array.Empty<IUserValidator<RamshaIdentityUser>>(),
            Array.Empty<IPasswordValidator<RamshaIdentityUser>>(), Mock.Of<ILookupNormalizer>(),
            new IdentityErrorDescriber(), Mock.Of<IServiceProvider>(),
            NullLogger<UserManager<RamshaIdentityUser>>.Instance);
        _users.Setup(u => u.FindByIdAsync(_owner.Id.ToString())).ReturnsAsync(_owner);
        _users.Setup(u => u.GetRolesAsync(_owner)).ReturnsAsync(new List<string> { "Reader" });
        _claims.Setup(c => c.CreateAsync(_owner)).ReturnsAsync(new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, _owner.Id.ToString()),
            new Claim(ClaimTypes.Role, "Reader")
        }, "test")));
        var signIn = new SignInManager<RamshaIdentityUser>(
            _users.Object, Mock.Of<IHttpContextAccessor>(), _claims.Object, Options.Create(new IdentityOptions()),
            NullLogger<SignInManager<RamshaIdentityUser>>.Instance, Mock.Of<IAuthenticationSchemeProvider>(),
            Mock.Of<IUserConfirmation<RamshaIdentityUser>>());
        _tokens = new RefreshTokenManager(_repository.Object);
        var refreshOptions = Mock.Of<IOptionsSnapshot<RamshaRefreshTokenOptions>>(o => o.Value == new RamshaRefreshTokenOptions());
        var jwtOptions = Mock.Of<IOptionsSnapshot<RamshaJwTValidationOptions>>(o => o.Value == new RamshaJwTValidationOptions
        {
            Issuer = "tests", Audience = "tests", SecurityKey = Key, AccessTokenExpiration = TimeSpan.FromMinutes(15)
        });
        _controller = new Controller(_users.Object, signIn, _tokens, _repository.Object, jwtOptions,
            refreshOptions, _cookies.Object, new RefreshTokenGenerator(refreshOptions))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Valid_refresh_uses_current_owner_claims_even_with_another_users_signed_token(bool includeOldToken)
    {
        var token = await ArrangeToken(DateTime.UtcNow.AddDays(1));
        // A correctly signed but expired access token from a different, privileged user.
        var otherId = Guid.NewGuid().ToString();
        var oldToken = SignedOldToken(otherId, "Administrator");
        var result = await _controller.RefreshAsync(new()
        {
            RefreshToken = token.Token,
            OldAccessToken = includeOldToken ? oldToken : null
        });

        Assert.Null(result.Result);
        var response = Assert.IsType<RamshaJwtAuthResponse>(result.Value);
        var principal = new JwtSecurityTokenHandler().ValidateToken(response.AccessToken, new TokenValidationParameters
        {
            ValidIssuer = "tests", ValidAudience = "tests",
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key)),
            ValidateIssuerSigningKey = true, ValidateLifetime = true
        }, out _);
        Assert.Equal(_owner.Id.ToString(), principal.FindFirst(ClaimTypes.NameIdentifier)?.Value);
        Assert.NotEqual(otherId, principal.FindFirst(ClaimTypes.NameIdentifier)?.Value);
        Assert.True(principal.IsInRole("Reader"));
        Assert.False(principal.IsInRole("Administrator"));
        _claims.Verify(c => c.CreateAsync(_owner), Times.Once);
    }

    [Fact]
    public async Task Removed_roles_are_not_resurrected_from_owners_old_token()
    {
        var token = await ArrangeToken(DateTime.UtcNow.AddDays(1));
        var result = await _controller.RefreshAsync(new()
        {
            RefreshToken = token.Token,
            OldAccessToken = SignedOldToken(_owner.Id.ToString(), "Administrator")
        });
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(result.Value!.AccessToken);
        Assert.DoesNotContain(jwt.Claims, c => c.Value == "Administrator");
        Assert.Contains(jwt.Claims, c => c.Value == "Reader");
    }

    [Fact]
    public async Task Expired_refresh_is_rejected_without_replacement_or_cookie()
    {
        var token = await ArrangeToken(DateTime.UtcNow.AddMinutes(-1));
        _repository.Invocations.Clear();
        var result = await _controller.RefreshAsync(new() { RefreshToken = token.Token });
        AssertRejected(result);
        _repository.Verify(r => r.AddAsync(It.IsAny<RamshaRefreshToken>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
        _users.Verify(u => u.FindByIdAsync(It.IsAny<string>()), Times.Never);
        _cookies.Verify(c => c.SetCookieValue(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CookieOptions>()), Times.Never);
    }

    [Fact]
    public async Task Revoked_refresh_is_rejected()
    {
        var token = await ArrangeToken(DateTime.UtcNow.AddDays(1));
        await _tokens.RevokeAsync(token);
        AssertRejected(await _controller.RefreshAsync(new() { RefreshToken = token.Token }));
        _claims.Verify(c => c.CreateAsync(It.IsAny<RamshaIdentityUser>()), Times.Never);
    }

    [Fact]
    public async Task Missing_or_unknown_refresh_is_rejected()
    {
        AssertRejected(await _controller.RefreshAsync(new()));
        AssertRejected(await _controller.RefreshAsync(new() { RefreshToken = "unknown" }));
    }

    [Fact]
    public async Task Valid_refresh_can_be_read_from_cookie()
    {
        var token = await ArrangeToken(DateTime.UtcNow.AddDays(1));
        _cookies.Setup(c => c.GetCookieValue(RamshaJwtAuthCookiesNames.RefreshToken)).Returns(token.Token);
        var result = await _controller.RefreshAsync(new());
        Assert.NotNull(result.Value);
        _cookies.Verify(c => c.SetCookieValue(RamshaJwtAuthCookiesNames.RefreshToken, token.Token,
            It.Is<CookieOptions>(o => o.HttpOnly && o.Secure)), Times.Once);
    }

    private async Task<RamshaRefreshToken> ArrangeToken(DateTime expires)
    {
        // Use the public domain API instead of mutating internal entity properties in tests.
        var token = await _tokens.CreateAsync(_owner.Id.ToString(), "test-refresh-token", expires);
        _repository.Setup(r => r.FindAsync(It.IsAny<Expression<Func<RamshaRefreshToken, bool>>>(),
            It.IsAny<IEnumerable<Expression<Func<RamshaRefreshToken, object>>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(token);
        return token;
    }

    private static string SignedOldToken(string userId, string role)
    {
        var token = new JwtSecurityToken("tests", "tests", new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId), new Claim(ClaimTypes.Role, role)
        }, expires: DateTime.UtcNow.AddDays(-1), signingCredentials: new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key)), SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static void AssertRejected(ActionResult<RamshaJwtAuthResponse> result)
    {
        Assert.Null(result.Value);
        var error = Assert.IsAssignableFrom<ObjectResult>(result.Result);
        Assert.InRange(error.StatusCode!.Value, 400, 499);
    }

    public void Dispose() => _users.Object.Dispose();
}
