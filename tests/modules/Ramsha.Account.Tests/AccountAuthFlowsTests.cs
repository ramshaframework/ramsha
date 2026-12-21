using System.IdentityModel.Tokens.Jwt;
using System.Linq.Expressions;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.Account.Api;
using Ramsha.Account.Auth.ApiAuth;
using Ramsha.Account.Auth.JwtAuth;
using Ramsha.Account.Auth.WebAuth;
using Ramsha.Account.Contracts;
using Ramsha.AspNetCore;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Auth.Shared;
using Ramsha.Identity.Domain;
using Ramsha.Jwt.Domain;
using Ramsha.UnitOfWork.Abstractions;
using SignInResult = Microsoft.AspNetCore.Identity.SignInResult;
using JwtController = Ramsha.Account.Auth.JwtAuth.AccountController<
    Ramsha.Identity.Domain.RamshaIdentityUser, System.Guid,
    Ramsha.Account.Auth.JwtAuth.RamshaJwtAuthenticateRequest,
    Ramsha.Account.Auth.JwtAuth.RamshaJwtRefreshRequest,
    Ramsha.Account.Auth.JwtAuth.RamshaJwtAuthResponse>;
using ApiAuthController = Ramsha.Account.Auth.ApiAuth.AccountController<
    Ramsha.Identity.Domain.RamshaIdentityUser, System.Guid,
    Ramsha.Account.Auth.ApiAuth.RamshaLoginRequest,
    Ramsha.Account.Auth.ApiAuth.RamshaLoginResponse>;
using WebAuthController = Ramsha.Account.Auth.WebAuth.AccountController<
    Ramsha.Identity.Domain.RamshaIdentityUser, System.Guid,
    Ramsha.Account.Auth.WebAuth.RamshaLoginViewModel>;

namespace Ramsha.Tests;

public sealed class AccountAuthFlowsTests : IDisposable
{
    private const string Key = "ramsha-auth-flow-test-signing-key-not-for-production-1234567890";
    private readonly Mock<UserManager<RamshaIdentityUser>> _users;
    private readonly Mock<IUserClaimsPrincipalFactory<RamshaIdentityUser>> _claims = new();
    private readonly Mock<SignInManager<RamshaIdentityUser>> _signIn;
    private readonly Mock<IRefreshTokenRepository> _repository = new();
    private readonly Mock<IRamshaCookieService> _cookies = new();
    private readonly RefreshTokenManager _tokens;
    private readonly RamshaIdentityUser _user = new(Guid.NewGuid(), "alice")
    {
        Email = "alice@example.com",
        EmailConfirmed = true
    };

    public AccountAuthFlowsTests()
    {
        _users = new Mock<UserManager<RamshaIdentityUser>>(
            Mock.Of<IUserStore<RamshaIdentityUser>>(), Options.Create(new IdentityOptions()),
            Mock.Of<IPasswordHasher<RamshaIdentityUser>>(), Array.Empty<IUserValidator<RamshaIdentityUser>>(),
            Array.Empty<IPasswordValidator<RamshaIdentityUser>>(), Mock.Of<ILookupNormalizer>(),
            new IdentityErrorDescriber(), Mock.Of<IServiceProvider>(),
            NullLogger<UserManager<RamshaIdentityUser>>.Instance);

        _claims.Setup(c => c.CreateAsync(_user)).ReturnsAsync(new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, _user.Id.ToString()),
            new Claim(ClaimTypes.Name, _user.UserName!),
            new Claim(ClaimTypes.Role, "Member")
        ], "test")));

        _signIn = new Mock<SignInManager<RamshaIdentityUser>>(
            _users.Object, Mock.Of<IHttpContextAccessor>(), _claims.Object, Options.Create(new IdentityOptions()),
            NullLogger<SignInManager<RamshaIdentityUser>>.Instance, Mock.Of<IAuthenticationSchemeProvider>(),
            Mock.Of<IUserConfirmation<RamshaIdentityUser>>());

        _tokens = new RefreshTokenManager(_repository.Object);
    }

    private JwtController CreateJwtController()
    {
        var refreshOptions = Mock.Of<IOptionsSnapshot<RamshaRefreshTokenOptions>>(o => o.Value == new RamshaRefreshTokenOptions());
        var jwtOptions = Mock.Of<IOptionsSnapshot<RamshaJwTValidationOptions>>(o => o.Value == new RamshaJwTValidationOptions
        {
            Issuer = "tests",
            Audience = "tests",
            SecurityKey = Key,
            AccessTokenExpiration = TimeSpan.FromMinutes(15)
        });
        return new JwtController(_users.Object, _signIn.Object, _tokens, _repository.Object,
            jwtOptions, refreshOptions, _cookies.Object, new RefreshTokenGenerator(refreshOptions))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
    }

    [Fact]
    public async Task JwtAuth_Authenticate_rejects_unknown_user_and_bad_password()
    {
        var controller = CreateJwtController();
        _users.Setup(u => u.FindByNameAsync("ghost")).ReturnsAsync((RamshaIdentityUser?)null);

        var unknown = await controller.AuthenticateAsync(new() { UserName = "ghost", Password = "pw" });
        var unknownObj = Assert.IsAssignableFrom<ObjectResult>(unknown.Result);
        Assert.InRange(unknownObj.StatusCode!.Value, 400, 499);

        _users.Setup(u => u.FindByNameAsync("alice")).ReturnsAsync(_user);
        _signIn.Setup(s => s.PasswordSignInAsync("alice", "wrong", false, false))
            .ReturnsAsync(SignInResult.Failed);

        var badPassword = await controller.AuthenticateAsync(new() { UserName = "alice", Password = "wrong" });
        var badObj = Assert.IsAssignableFrom<ObjectResult>(badPassword.Result);
        Assert.InRange(badObj.StatusCode!.Value, 400, 499);
    }

    [Fact]
    public async Task JwtAuth_Authenticate_creates_refresh_token_when_none_active_and_sets_cookie()
    {
        var controller = CreateJwtController();
        _users.Setup(u => u.FindByNameAsync("alice")).ReturnsAsync(_user);
        _users.Setup(u => u.GetRolesAsync(_user)).ReturnsAsync(["Member"]);
        _users.Setup(u => u.UpdateSecurityStampAsync(_user)).ReturnsAsync(IdentityResult.Success);
        _users.Setup(u => u.UpdateAsync(_user)).ReturnsAsync(IdentityResult.Success);
        _signIn.Setup(s => s.PasswordSignInAsync("alice", "correct", false, false))
            .ReturnsAsync(SignInResult.Success);
        _repository.Setup(r => r.GetAllActiveForUser(_user.Id.ToString())).ReturnsAsync([]);

        var result = await controller.AuthenticateAsync(new() { UserName = "alice", Password = "correct" });

        Assert.Null(result.Result);
        var response = Assert.IsType<RamshaJwtAuthResponse>(result.Value);
        Assert.Equal(_user.Id.ToString(), response.UserId);
        Assert.Equal("alice", response.Username);
        Assert.True(response.IsVerified);
        Assert.Equal(["Member"], response.Role);

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(response.AccessToken);
        Assert.Contains(jwt.Claims, c => c.Type == ClaimTypes.NameIdentifier && c.Value == _user.Id.ToString());

        _repository.Verify(r => r.AddAsync(It.IsAny<RamshaRefreshToken>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Once);
        _cookies.Verify(c => c.SetCookieValue(RamshaJwtAuthCookiesNames.RefreshToken, It.IsAny<string>(),
            It.Is<CookieOptions>(o => o.HttpOnly && o.Secure)), Times.Once);
    }

    [Fact]
    public async Task JwtAuth_Authenticate_reuses_existing_active_refresh_token()
    {
        var controller = CreateJwtController();
        var existing = await _tokens.CreateAsync(_user.Id.ToString(), "existing-active", DateTime.UtcNow.AddDays(5));
        _repository.Invocations.Clear();

        _users.Setup(u => u.FindByNameAsync("alice")).ReturnsAsync(_user);
        _users.Setup(u => u.GetRolesAsync(_user)).ReturnsAsync(["Member"]);
        _users.Setup(u => u.UpdateSecurityStampAsync(_user)).ReturnsAsync(IdentityResult.Success);
        _signIn.Setup(s => s.PasswordSignInAsync("alice", "correct", false, false))
            .ReturnsAsync(SignInResult.Success);
        _repository.Setup(r => r.GetAllActiveForUser(_user.Id.ToString())).ReturnsAsync([existing]);

        var result = await controller.AuthenticateAsync(new() { UserName = "alice", Password = "correct" });

        Assert.NotNull(result.Value);
        _repository.Verify(r => r.AddAsync(It.IsAny<RamshaRefreshToken>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
        _cookies.Verify(c => c.SetCookieValue(RamshaJwtAuthCookiesNames.RefreshToken, "existing-active", It.IsAny<CookieOptions>()), Times.Once);
    }

    [Fact]
    public async Task JwtAuth_Revoke_validates_token_and_respects_autoSignout()
    {
        var controller = CreateJwtController();

        var missing = Assert.IsAssignableFrom<ObjectResult>(await controller.RevokeAsync());
        Assert.Equal(404, missing.StatusCode);

        _repository.Setup(r => r.FindAsync(It.IsAny<Expression<Func<RamshaRefreshToken, bool>>>(),
                It.IsAny<IEnumerable<Expression<Func<RamshaRefreshToken, object>>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((RamshaRefreshToken?)null);
        var unknown = Assert.IsAssignableFrom<ObjectResult>(await controller.RevokeAsync("unknown"));
        Assert.Equal(404, unknown.StatusCode);

        var token1 = await _tokens.CreateAsync(_user.Id.ToString(), "cookie-tok", DateTime.UtcNow.AddDays(1));
        _cookies.Setup(c => c.GetCookieValue(RamshaJwtAuthCookiesNames.RefreshToken)).Returns(token1.Token);
        _repository.Setup(r => r.FindAsync(It.IsAny<Expression<Func<RamshaRefreshToken, bool>>>(),
                It.IsAny<IEnumerable<Expression<Func<RamshaRefreshToken, object>>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(token1);

        var ok = Assert.IsAssignableFrom<ObjectResult>(await controller.RevokeAsync(autoSignout: true));
        Assert.Equal(200, ok.StatusCode);
        Assert.True(token1.IsRevoked);
        _signIn.Verify(s => s.SignOutAsync(), Times.Once);
        _cookies.Verify(c => c.RemoveCookie(RamshaJwtAuthCookiesNames.RefreshToken), Times.Once);

        var token2 = await _tokens.CreateAsync(_user.Id.ToString(), "no-signout-tok", DateTime.UtcNow.AddDays(1));
        _repository.Setup(r => r.FindAsync(It.IsAny<Expression<Func<RamshaRefreshToken, bool>>>(),
                It.IsAny<IEnumerable<Expression<Func<RamshaRefreshToken, object>>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(token2);

        var okNoSignOut = Assert.IsAssignableFrom<ObjectResult>(await controller.RevokeAsync("no-signout-tok", autoSignout: false));
        Assert.Equal(200, okNoSignOut.StatusCode);
        Assert.True(token2.IsRevoked);
        _signIn.Verify(s => s.SignOutAsync(), Times.Once);
    }

    [Theory]
    [InlineData("2fa", RamshaAccountAuthErrorsCodes.RequiresTwoFactor)]
    [InlineData("locked", RamshaAccountAuthErrorsCodes.IsLockedOut)]
    [InlineData("notallowed", RamshaAccountAuthErrorsCodes.IsNotAllowed)]
    [InlineData("failed", RamshaAccountAuthErrorsCodes.Default)]
    public async Task ApiAuth_Login_maps_failure_signIn_results_to_shared_error_codes(string kind, string expectedCode)
    {
        var signInResult = kind switch
        {
            "2fa" => SignInResult.TwoFactorRequired,
            "locked" => SignInResult.LockedOut,
            "notallowed" => SignInResult.NotAllowed,
            _ => SignInResult.Failed
        };
        _signIn.Setup(s => s.PasswordSignInAsync("alice", "pw", true, true)).ReturnsAsync(signInResult);

        var controller = new ApiAuthController(_signIn.Object)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var response = await controller.Login(new() { UserName = "alice", Password = "pw", RememberMe = true });
        var errorResult = Assert.IsType<RamshaActionResult>(response.Result);
        var error = Assert.IsType<RamshaActionResultError>(errorResult.Value);
        Assert.Equal(expectedCode, error.Code);
    }

    [Fact]
    public async Task ApiAuth_Login_success_and_Logout_work_as_expected()
    {
        _signIn.Setup(s => s.PasswordSignInAsync("alice", "pw", false, true)).ReturnsAsync(SignInResult.Success);
        var controller = new ApiAuthController(_signIn.Object)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var login = await controller.Login(new() { UserName = "alice", Password = "pw" });
        var loginOk = Assert.IsType<RamshaActionResult>(login.Result);
        var payload = Assert.IsType<RamshaLoginResponse>(loginOk.Value);
        Assert.Equal("alice", payload.Username);

        var logout = Assert.IsType<RamshaActionResult>(await controller.Logout());
        Assert.Equal(204, logout.StatusCode);
        _signIn.Verify(s => s.SignOutAsync(), Times.Once);
    }

    [Fact]
    public async Task AccountApiController_delegates_register_reset_password_and_confirm_email()
    {
        var accountService = new Mock<IRamshaAccountService<RamshaRegisterDto>>();
        var dto = new RamshaRegisterDto { Username = "bob", Email = "bob@example.com", Password = "pw" };
        accountService.Setup(s => s.RegisterAsync(dto)).ReturnsAsync(RamshaResults.Success("id-1"));
        accountService.Setup(s => s.ResetPasswordAsync("bob", "t1", "new")).ReturnsAsync(RamshaResults.Success());
        accountService.Setup(s => s.ConfirmEmailAsync("bob@example.com", "t2")).ReturnsAsync(RamshaResults.Success());

        var uow = new Mock<IUnitOfWork>();
        var uowManager = new Mock<IUnitOfWorkManager>();
        uowManager.Setup(m => m.TryBeginReserved(It.IsAny<string>(), It.IsAny<UnitOfWorkOptions>())).Returns(false);
        uowManager.Setup(m => m.Begin(It.IsAny<UnitOfWorkOptions>(), It.IsAny<bool>())).Returns(uow.Object);
        var services = new ServiceCollection();
        services.AddSingleton(uowManager.Object);
        await using var provider = services.BuildServiceProvider();

        var controller = new RamshaAccountController<RamshaRegisterDto>(accountService.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { RequestServices = provider }
            }
        };

        Assert.IsType<RamshaActionResult>(await controller.Register(dto));
        Assert.IsType<RamshaActionResult>(await controller.ResetPassword("bob", "t1", "new"));
        Assert.IsType<RamshaActionResult>(await controller.ConfirmEmail("bob@example.com", "t2"));

        uow.Verify(u => u.CompleteAsync(It.IsAny<CancellationToken>()), Times.Once);
        accountService.Verify(s => s.RegisterAsync(dto), Times.Once);
        accountService.Verify(s => s.ResetPasswordAsync("bob", "t1", "new"), Times.Once);
        accountService.Verify(s => s.ConfirmEmailAsync("bob@example.com", "t2"), Times.Once);
    }

    [Fact]
    public async Task WebAuth_Login_GET_and_POST_handle_all_branches()
    {
        var authService = new Mock<IAuthenticationService>();
        authService.Setup(a => a.SignOutAsync(It.IsAny<HttpContext>(), IdentityConstants.ExternalScheme, It.IsAny<AuthenticationProperties?>()))
            .Returns(Task.CompletedTask);
        var services = new ServiceCollection();
        services.AddSingleton(authService.Object);
        await using var provider = services.BuildServiceProvider();

        var urlHelper = new Mock<IUrlHelper>();
        urlHelper.Setup(u => u.Content("~/")).Returns("/");

        var schemes = new List<AuthenticationScheme>
        {
            new("External", "External", typeof(IAuthenticationHandler))
        };
        _signIn.Setup(s => s.GetExternalAuthenticationSchemesAsync()).ReturnsAsync(schemes);

        var httpContext = new DefaultHttpContext { RequestServices = provider };
        var controller = new WebAuthController(_signIn.Object, NullLogger<WebAuthController>.Instance)
        {
            Url = urlHelper.Object,
            TempData = new TempDataDictionary(httpContext, Mock.Of<ITempDataProvider>()),
            ControllerContext = new ControllerContext
            {
                HttpContext = httpContext
            }
        };

        var getResult = Assert.IsType<ViewResult>(await controller.Login());
        var vm = Assert.IsType<RamshaLoginViewModel>(getResult.Model);
        Assert.Equal("/", vm.ReturnUrl);
        Assert.Single(vm.ExternalLogins);

        _signIn.Setup(s => s.PasswordSignInAsync("alice", "pw", false, false)).ReturnsAsync(SignInResult.Success);
        var success = Assert.IsType<LocalRedirectResult>(await controller.Login(new RamshaLoginViewModel { UserName = "alice", Password = "pw", ReturnUrl = "/home" }));
        Assert.Equal("/home", success.Url);

        _signIn.Setup(s => s.PasswordSignInAsync("alice", "pw", true, false)).ReturnsAsync(SignInResult.TwoFactorRequired);
        var twoFactor = Assert.IsType<RedirectToActionResult>(await controller.Login(new RamshaLoginViewModel { UserName = "alice", Password = "pw", RememberMe = true }));
        Assert.Equal("LoginWith2fa", twoFactor.ActionName);

        _signIn.Setup(s => s.PasswordSignInAsync("locked", "pw", false, false)).ReturnsAsync(SignInResult.LockedOut);
        var locked = Assert.IsType<RedirectToActionResult>(await controller.Login(new RamshaLoginViewModel { UserName = "locked", Password = "pw" }));
        Assert.Equal("Lockout", locked.ActionName);

        _signIn.Setup(s => s.PasswordSignInAsync("bad", "pw", false, false)).ReturnsAsync(SignInResult.Failed);
        var failed = Assert.IsType<ViewResult>(await controller.Login(new RamshaLoginViewModel { UserName = "bad", Password = "pw" }));
        Assert.False(controller.ModelState.IsValid);
        Assert.IsType<RamshaLoginViewModel>(failed.Model);
    }

    public void Dispose() => _users.Object.Dispose();
}
