using System.IdentityModel.Tokens.Jwt;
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
    private readonly List<RamshaRefreshToken> _stored = [];
    private readonly Mock<IRamshaCookieService> _cookies = new();
    private readonly RamshaRefreshTokenOptions _refreshOptions = new();
    private readonly List<string> _cookiesWritten = [];
    private readonly Mock<IUserClaimsPrincipalFactory<RamshaIdentityUser>> _claims = new();
    private readonly Mock<IUserConfirmation<RamshaIdentityUser>> _confirmation = new();
    private readonly IdentityOptions _identityOptions = new();
    private readonly RecordingLogger<Controller> _logger = new();
    private readonly Mock<UserManager<RamshaIdentityUser>> _users;
    private readonly RefreshTokenManager _tokens;
    private readonly Controller _controller;
    private readonly RamshaIdentityUser _owner = new(Guid.NewGuid(), "owner");

    public JwtRefreshTests()
    {
        _users = new Mock<UserManager<RamshaIdentityUser>>(
            Mock.Of<IUserStore<RamshaIdentityUser>>(), Options.Create(_identityOptions),
            Mock.Of<IPasswordHasher<RamshaIdentityUser>>(), Array.Empty<IUserValidator<RamshaIdentityUser>>(),
            Array.Empty<IPasswordValidator<RamshaIdentityUser>>(), Mock.Of<ILookupNormalizer>(),
            new IdentityErrorDescriber(), Mock.Of<IServiceProvider>(),
            NullLogger<UserManager<RamshaIdentityUser>>.Instance);
        _users.Setup(u => u.FindByIdAsync(_owner.Id.ToString())).ReturnsAsync(_owner);
        _users.Setup(u => u.GetRolesAsync(_owner)).ReturnsAsync(new List<string> { "Reader" });
        _users.SetupGet(u => u.SupportsUserLockout).Returns(true);
        _users.Setup(u => u.IsLockedOutAsync(It.IsAny<RamshaIdentityUser>()))
            .ReturnsAsync((RamshaIdentityUser user) => user.LockoutEnabled && user.LockoutEnd > DateTimeOffset.UtcNow);
        _users.Setup(u => u.IsEmailConfirmedAsync(It.IsAny<RamshaIdentityUser>()))
            .ReturnsAsync((RamshaIdentityUser user) => user.EmailConfirmed);
        _users.Setup(u => u.IsPhoneNumberConfirmedAsync(It.IsAny<RamshaIdentityUser>()))
            .ReturnsAsync((RamshaIdentityUser user) => user.PhoneNumberConfirmed);
        _confirmation.Setup(c => c.IsConfirmedAsync(_users.Object, _owner)).ReturnsAsync(true);
        _claims.Setup(c => c.CreateAsync(_owner)).ReturnsAsync(new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, _owner.Id.ToString()),
            new Claim(ClaimTypes.Role, "Reader")
        }, "test")));
        var signIn = new SignInManager<RamshaIdentityUser>(
            _users.Object, Mock.Of<IHttpContextAccessor>(), _claims.Object, Options.Create(_identityOptions),
            NullLogger<SignInManager<RamshaIdentityUser>>.Instance, Mock.Of<IAuthenticationSchemeProvider>(),
            _confirmation.Object);
        _tokens = new RefreshTokenManager(_repository.Object);
        _repository.Setup(r => r.AddAsync(It.IsAny<RamshaRefreshToken>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .Callback<RamshaRefreshToken, bool, CancellationToken>((token, _, _) => _stored.Add(token));
        _repository.Setup(r => r.FindByTokenAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string token, CancellationToken _) => _stored.FirstOrDefault(stored => stored.Matches(token)));
        _repository.Setup(r => r.RotateAsync(It.IsAny<RamshaRefreshToken>(), It.IsAny<RamshaRefreshToken>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((RamshaRefreshToken current, RamshaRefreshToken replacement, CancellationToken cancellationToken) =>
            {
                if (!current.IsActive)
                {
                    return false;
                }

                _stored.Add(replacement);
                return true;
            });
        _cookies.Setup(c => c.SetCookieValue(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CookieOptions>()))
            .Callback<string, string, CookieOptions>((_, value, _) => _cookiesWritten.Add(value));
        var refreshOptions = new Mock<IOptionsSnapshot<RamshaRefreshTokenOptions>>();
        refreshOptions.SetupGet(o => o.Value).Returns(_refreshOptions);
        var jwtOptions = Mock.Of<IOptionsSnapshot<RamshaJwTValidationOptions>>(o => o.Value == new RamshaJwTValidationOptions
        {
            Issuer = "tests", Audience = "tests", SecurityKey = Key, AccessTokenExpiration = TimeSpan.FromMinutes(15)
        });
        _controller = new Controller(_users.Object, signIn, _tokens, _repository.Object, jwtOptions,
            refreshOptions.Object, _cookies.Object, new RefreshTokenGenerator(refreshOptions.Object), _logger)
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
        _repository.Verify(r => r.RotateAsync(It.IsAny<RamshaRefreshToken>(), It.IsAny<RamshaRefreshToken>(), It.IsAny<CancellationToken>()), Times.Never);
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
        _repository.Verify(r => r.RotateAsync(It.IsAny<RamshaRefreshToken>(), It.IsAny<RamshaRefreshToken>(), It.IsAny<CancellationToken>()), Times.Never);
        var entry = Assert.Single(_logger.Entries);
        Assert.Equal(JwtAuthSecurityEvents.RefreshTokenReplay, entry.Event);
        Assert.DoesNotContain(token.Token, entry.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Stored_digest_cannot_be_used_as_a_refresh_bearer_or_logged()
    {
        var digest = RefreshTokenHash.Hash("secret-refresh-value");
        AssertRejected(await _controller.RefreshAsync(new() { RefreshToken = digest }), StatusCodes.Status404NotFound);
        _repository.Verify(r => r.FindByTokenAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        var entry = Assert.Single(_logger.Entries);
        Assert.Equal(JwtAuthSecurityEvents.RefreshRejected, entry.Event);
        Assert.DoesNotContain(digest, entry.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("secret-refresh-value", entry.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Missing_or_unknown_refresh_is_rejected()
    {
        AssertRejected(await _controller.RefreshAsync(new()));
        AssertRejected(await _controller.RefreshAsync(new() { RefreshToken = "unknown" }));
    }

    [Fact]
    public async Task Refresh_is_rejected_when_the_owner_no_longer_exists()
    {
        var token = await ArrangeToken(DateTime.UtcNow.AddDays(1));
        _users.Setup(u => u.FindByIdAsync(_owner.Id.ToString())).ReturnsAsync((RamshaIdentityUser?)null);

        AssertRejected(await _controller.RefreshAsync(new() { RefreshToken = token.Token }), StatusCodes.Status404NotFound);

        Assert.True(token.IsActive);
        AssertNoRefreshSideEffects();
    }

    [Fact]
    public async Task Locked_owner_cannot_refresh_and_can_retry_after_the_lockout_expires()
    {
        var token = await ArrangeToken(DateTime.UtcNow.AddDays(1));
        _owner.LockoutEnabled = true;
        _owner.LockoutEnd = DateTimeOffset.UtcNow.AddMinutes(10);

        AssertRejected(await _controller.RefreshAsync(new() { RefreshToken = token.Token }), StatusCodes.Status400BadRequest);

        _users.Verify(u => u.IsLockedOutAsync(_owner), Times.Once);
        Assert.True(token.IsActive);
        AssertNoRefreshSideEffects();

        _owner.LockoutEnd = DateTimeOffset.UtcNow.AddMinutes(-1);
        var result = await _controller.RefreshAsync(new() { RefreshToken = token.Token });
        Assert.Null(result.Result);
        Assert.NotNull(result.Value?.AccessToken);
        Assert.True(token.IsRevoked);
    }

    [Fact]
    public async Task Manager_reported_lockout_blocks_refresh_even_without_a_persisted_lockout_date()
    {
        var token = await ArrangeToken(DateTime.UtcNow.AddDays(1));
        _users.Setup(u => u.IsLockedOutAsync(_owner)).ReturnsAsync(true);

        AssertRejected(await _controller.RefreshAsync(new() { RefreshToken = token.Token }), StatusCodes.Status400BadRequest);

        _users.Verify(u => u.IsLockedOutAsync(_owner), Times.Once);
        Assert.True(token.IsActive);
        AssertNoRefreshSideEffects();
    }

    [Fact]
    public async Task Persisted_lockout_is_honored_when_the_user_store_does_not_support_lockout()
    {
        var token = await ArrangeToken(DateTime.UtcNow.AddDays(1));
        _users.SetupGet(u => u.SupportsUserLockout).Returns(false);
        _owner.LockoutEnabled = true;
        _owner.LockoutEnd = DateTimeOffset.UtcNow.AddMinutes(10);

        AssertRejected(await _controller.RefreshAsync(new() { RefreshToken = token.Token }), StatusCodes.Status400BadRequest);

        _users.Verify(u => u.IsLockedOutAsync(It.IsAny<RamshaIdentityUser>()), Times.Never);
        Assert.True(token.IsActive);
        AssertNoRefreshSideEffects();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Disabled_or_absent_lockout_does_not_block_refresh(bool setFutureEnd)
    {
        var token = await ArrangeToken(DateTime.UtcNow.AddDays(1));
        _owner.LockoutEnabled = false;
        _owner.LockoutEnd = setFutureEnd ? DateTimeOffset.UtcNow.AddMinutes(10) : null;

        var result = await _controller.RefreshAsync(new() { RefreshToken = token.Token });

        Assert.Null(result.Result);
        Assert.NotNull(result.Value?.AccessToken);
        Assert.True(token.IsRevoked);
    }

    [Theory]
    [InlineData("email")]
    [InlineData("phone")]
    [InlineData("account")]
    public async Task Required_sign_in_confirmation_blocks_refresh_without_consuming_the_token(string requirement)
    {
        var token = await ArrangeToken(DateTime.UtcNow.AddDays(1));
        switch (requirement)
        {
            case "email":
                _identityOptions.SignIn.RequireConfirmedEmail = true;
                break;
            case "phone":
                _identityOptions.SignIn.RequireConfirmedPhoneNumber = true;
                break;
            case "account":
                _identityOptions.SignIn.RequireConfirmedAccount = true;
                _confirmation.Setup(c => c.IsConfirmedAsync(_users.Object, _owner)).ReturnsAsync(false);
                break;
        }

        AssertRejected(await _controller.RefreshAsync(new() { RefreshToken = token.Token }), StatusCodes.Status400BadRequest);

        if (requirement == "account")
        {
            _confirmation.Verify(c => c.IsConfirmedAsync(_users.Object, _owner), Times.Once);
        }
        Assert.True(token.IsActive);
        AssertNoRefreshSideEffects();

        _owner.EmailConfirmed = true;
        _owner.PhoneNumberConfirmed = true;
        _confirmation.Setup(c => c.IsConfirmedAsync(_users.Object, _owner)).ReturnsAsync(true);
        var retry = await _controller.RefreshAsync(new() { RefreshToken = token.Token });
        Assert.Null(retry.Result);
        Assert.NotNull(retry.Value?.AccessToken);
        Assert.True(token.IsRevoked);
    }

    [Fact]
    public async Task Meeting_current_sign_in_requirements_allows_refresh()
    {
        var token = await ArrangeToken(DateTime.UtcNow.AddDays(1));
        _identityOptions.SignIn.RequireConfirmedEmail = true;
        _identityOptions.SignIn.RequireConfirmedPhoneNumber = true;
        _identityOptions.SignIn.RequireConfirmedAccount = true;
        _owner.EmailConfirmed = true;
        _owner.PhoneNumberConfirmed = true;

        var result = await _controller.RefreshAsync(new() { RefreshToken = token.Token });

        Assert.Null(result.Result);
        Assert.NotNull(result.Value?.AccessToken);
        Assert.True(token.IsRevoked);
        _confirmation.Verify(c => c.IsConfirmedAsync(_users.Object, _owner), Times.Once);
    }

    [Fact]
    public async Task Soft_deleted_owner_cannot_refresh_even_if_a_store_returns_it()
    {
        var token = await ArrangeToken(DateTime.UtcNow.AddDays(1));
        _owner.DeletionDate = DateTime.UtcNow;

        AssertRejected(await _controller.RefreshAsync(new() { RefreshToken = token.Token }), StatusCodes.Status400BadRequest);

        Assert.True(token.IsActive);
        AssertNoRefreshSideEffects();
    }

    [Fact]
    public async Task Valid_refresh_can_be_read_from_cookie()
    {
        var token = await ArrangeToken(DateTime.UtcNow.AddDays(1));
        _cookies.Setup(c => c.GetCookieValue(RamshaJwtAuthCookiesNames.RefreshToken)).Returns(token.Token);
        var result = await _controller.RefreshAsync(new());
        var replacement = Assert.Single(_cookiesWritten);
        Assert.Null(result.Value?.RefreshToken);
        Assert.NotEqual(token.Token, replacement);
        Assert.True(token.IsRevoked);
        _cookies.Verify(c => c.SetCookieValue(RamshaJwtAuthCookiesNames.RefreshToken, replacement,
            It.Is<CookieOptions>(o => o.HttpOnly && o.Secure)), Times.Once);
    }

    [Fact]
    public async Task Refresh_returns_the_replacement_token_in_the_response_when_the_option_is_enabled()
    {
        _refreshOptions.ReturnRefreshTokenInResponse = true;
        var token = await ArrangeToken(DateTime.UtcNow.AddDays(1));

        var result = await _controller.RefreshAsync(new() { RefreshToken = token.Token });

        var replacement = Assert.IsType<string>(result.Value?.RefreshToken);
        Assert.Equal(_cookiesWritten.Single(), replacement);
        Assert.NotEqual(token.Token, replacement);
        Assert.True(token.IsRevoked);
    }

    [Fact]
    public async Task Rotated_refresh_rejects_replay_and_can_itself_be_rotated_once()
    {
        _refreshOptions.ReturnRefreshTokenInResponse = true;
        var original = await ArrangeToken(DateTime.UtcNow.AddDays(1));
        var first = await _controller.RefreshAsync(new() { RefreshToken = original.Token });
        var firstToken = Assert.IsType<string>(first.Value?.RefreshToken);
        Assert.NotEqual(original.Token, firstToken);
        Assert.True(original.IsRevoked);

        AssertRejected(await _controller.RefreshAsync(new() { RefreshToken = original.Token }));
        var second = await _controller.RefreshAsync(new() { RefreshToken = firstToken });
        var secondToken = Assert.IsType<string>(second.Value?.RefreshToken);
        Assert.NotEqual(firstToken, secondToken);
        AssertRejected(await _controller.RefreshAsync(new() { RefreshToken = firstToken }));
        Assert.Single(_stored.Where(t => t.IsActive));
        Assert.Equal(secondToken, _stored.Single(t => t.IsActive).Token);
        _repository.Verify(r => r.RotateAsync(It.IsAny<RamshaRefreshToken>(), It.IsAny<RamshaRefreshToken>(),
            It.IsAny<CancellationToken>()), Times.Exactly(2));
        _cookies.Verify(c => c.SetCookieValue(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CookieOptions>()), Times.Exactly(2));
    }

    [Fact]
    public async Task Refresh_rejects_concurrent_consumption_without_setting_cookie_or_returning_a_token()
    {
        var token = await ArrangeToken(DateTime.UtcNow.AddDays(1));
        _repository.Setup(r => r.RotateAsync(token, It.IsAny<RamshaRefreshToken>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await _controller.RefreshAsync(new() { RefreshToken = token.Token });
        AssertRejected(result);
        Assert.Null(result.Value?.RefreshToken);
        _cookies.Verify(c => c.SetCookieValue(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CookieOptions>()), Times.Never);
        Assert.Single(_stored);
    }

    [Fact]
    public async Task Rotation_rejects_reusing_the_current_token_value()
    {
        var token = await ArrangeToken(DateTime.UtcNow.AddDays(1));
        Assert.Null(await _tokens.RotateAsync(token, token.Token, DateTime.UtcNow.AddDays(1)));
        Assert.True(token.IsActive);
        _repository.Verify(r => r.RotateAsync(It.IsAny<RamshaRefreshToken>(), It.IsAny<RamshaRefreshToken>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private Task<RamshaRefreshToken> ArrangeToken(DateTime expires)
    {
        // Use the public domain API instead of mutating internal entity properties in tests.
        return _tokens.CreateAsync(_owner.Id.ToString(), "test-refresh-token", expires);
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

    private static void AssertRejected(ActionResult<RamshaJwtAuthResponse> result, int? status = null)
    {
        Assert.Null(result.Value);
        var error = Assert.IsAssignableFrom<ObjectResult>(result.Result);
        if (status.HasValue)
        {
            Assert.Equal(status.Value, error.StatusCode);
        }
        else
        {
            Assert.InRange(error.StatusCode!.Value, 400, 499);
        }
    }

    private void AssertNoRefreshSideEffects()
    {
        _claims.Verify(c => c.CreateAsync(It.IsAny<RamshaIdentityUser>()), Times.Never);
        _users.Verify(u => u.GetRolesAsync(It.IsAny<RamshaIdentityUser>()), Times.Never);
        _repository.Verify(r => r.RotateAsync(It.IsAny<RamshaRefreshToken>(), It.IsAny<RamshaRefreshToken>(),
            It.IsAny<CancellationToken>()), Times.Never);
        _cookies.Verify(c => c.SetCookieValue(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CookieOptions>()), Times.Never);
        Assert.Single(_stored);
    }

    public void Dispose() => _users.Object.Dispose();
}
