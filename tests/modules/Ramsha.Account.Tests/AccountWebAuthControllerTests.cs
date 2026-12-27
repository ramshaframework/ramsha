using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.Account.Auth.WebAuth;
using Ramsha.Identity.Domain;
using SignInResult = Microsoft.AspNetCore.Identity.SignInResult;
using WebAuthController = Ramsha.Account.Auth.WebAuth.AccountController<
    Ramsha.Identity.Domain.RamshaIdentityUser, System.Guid,
    Ramsha.Account.Auth.WebAuth.RamshaLoginViewModel>;

namespace Ramsha.Tests;

public sealed class AccountWebAuthControllerTests : IAsyncDisposable
{
    private readonly Mock<UserManager<RamshaIdentityUser>> _users;
    private readonly Mock<SignInManager<RamshaIdentityUser>> _signIn;
    private readonly ServiceProvider _provider;
    private readonly WebAuthController _controller;

    public AccountWebAuthControllerTests()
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

        _signIn = new Mock<SignInManager<RamshaIdentityUser>>(
            _users.Object,
            Mock.Of<IHttpContextAccessor>(),
            Mock.Of<IUserClaimsPrincipalFactory<RamshaIdentityUser>>(),
            Options.Create(new IdentityOptions()),
            NullLogger<SignInManager<RamshaIdentityUser>>.Instance,
            Mock.Of<IAuthenticationSchemeProvider>(),
            Mock.Of<IUserConfirmation<RamshaIdentityUser>>());

        _signIn
            .Setup(s => s.GetExternalAuthenticationSchemesAsync())
            .ReturnsAsync([new AuthenticationScheme("External", "External", typeof(IAuthenticationHandler))]);

        var authService = new Mock<IAuthenticationService>();
        authService
            .Setup(a => a.SignOutAsync(
                It.IsAny<HttpContext>(),
                IdentityConstants.ExternalScheme,
                It.IsAny<AuthenticationProperties?>()))
            .Returns(Task.CompletedTask);

        var services = new ServiceCollection();
        services.AddSingleton(authService.Object);
        _provider = services.BuildServiceProvider();

        var urlHelper = new Mock<IUrlHelper>();
        urlHelper.Setup(u => u.Content("~/")).Returns("/");

        var httpContext = new DefaultHttpContext { RequestServices = _provider };
        _controller = new WebAuthController(_signIn.Object, NullLogger<WebAuthController>.Instance)
        {
            Url = urlHelper.Object,
            TempData = new TempDataDictionary(httpContext, Mock.Of<ITempDataProvider>()),
            ControllerContext = new ControllerContext { HttpContext = httpContext }
        };
    }

    [Fact]
    public async Task Login_GET_populates_default_return_url_and_external_logins()
    {
        // Act
        var view = Assert.IsType<ViewResult>(await _controller.Login());

        // Assert
        var model = Assert.IsType<RamshaLoginViewModel>(view.Model);
        Assert.Equal("/", model.ReturnUrl);
        Assert.Single(model.ExternalLogins!);
    }

    [Fact]
    public async Task Login_POST_returns_view_when_model_state_is_invalid()
    {
        // Arrange
        _controller.ModelState.AddModelError("UserName", "Required");

        // Act
        var view = Assert.IsType<ViewResult>(await _controller.Login(new RamshaLoginViewModel()));

        // Assert
        Assert.IsType<RamshaLoginViewModel>(view.Model);
        _signIn.Verify(
            s => s.PasswordSignInAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<bool>()),
            Times.Never);
    }

    [Fact]
    public async Task Login_POST_redirects_locally_when_credentials_are_valid()
    {
        // Arrange
        _signIn
            .Setup(s => s.PasswordSignInAsync("alice", "pw", false, true))
            .ReturnsAsync(SignInResult.Success);

        // Act
        var result = await _controller.Login(new RamshaLoginViewModel
        {
            UserName = "alice",
            Password = "pw",
            ReturnUrl = "/home"
        });

        // Assert
        var redirect = Assert.IsType<LocalRedirectResult>(result);
        Assert.Equal("/home", redirect.Url);
    }

    [Fact]
    public async Task Login_POST_redirects_to_two_factor_action_when_required()
    {
        // Arrange
        _signIn
            .Setup(s => s.PasswordSignInAsync("alice", "pw", true, true))
            .ReturnsAsync(SignInResult.TwoFactorRequired);

        // Act
        var result = await _controller.Login(new RamshaLoginViewModel
        {
            UserName = "alice",
            Password = "pw",
            RememberMe = true
        });

        // Assert
        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("LoginWith2fa", redirect.ActionName);
    }

    [Fact]
    public async Task Login_POST_redirects_to_lockout_action_when_locked_out()
    {
        // Arrange
        _signIn
            .Setup(s => s.PasswordSignInAsync("locked", "pw", false, true))
            .ReturnsAsync(SignInResult.LockedOut);

        // Act
        var result = await _controller.Login(new RamshaLoginViewModel
        {
            UserName = "locked",
            Password = "pw"
        });

        // Assert
        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Lockout", redirect.ActionName);
    }

    [Fact]
    public async Task Login_POST_adds_model_error_and_returns_view_when_sign_in_fails()
    {
        // Arrange
        _signIn
            .Setup(s => s.PasswordSignInAsync("bad", "pw", false, true))
            .ReturnsAsync(SignInResult.Failed);

        // Act
        var view = Assert.IsType<ViewResult>(await _controller.Login(new RamshaLoginViewModel
        {
            UserName = "bad",
            Password = "pw"
        }));

        // Assert
        Assert.False(_controller.ModelState.IsValid);
        Assert.IsType<RamshaLoginViewModel>(view.Model);
        _signIn.Verify(s => s.PasswordSignInAsync("bad", "pw", false, true), Times.Once);
    }

    public async ValueTask DisposeAsync()
    {
        _users.Object.Dispose();
        await _provider.DisposeAsync();
    }
}
