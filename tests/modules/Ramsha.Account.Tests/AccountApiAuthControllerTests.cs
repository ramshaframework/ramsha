using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.Account.Auth.ApiAuth;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Auth.Shared;
using Ramsha.Identity.Domain;
using SignInResult = Microsoft.AspNetCore.Identity.SignInResult;
using ApiAuthController = Ramsha.Account.Auth.ApiAuth.AccountController<
    Ramsha.Identity.Domain.RamshaIdentityUser, System.Guid,
    Ramsha.Account.Auth.ApiAuth.RamshaLoginRequest,
    Ramsha.Account.Auth.ApiAuth.RamshaLoginResponse>;

namespace Ramsha.Tests;

public sealed class AccountApiAuthControllerTests : IDisposable
{
    private readonly Mock<UserManager<RamshaIdentityUser>> _users;
    private readonly Mock<SignInManager<RamshaIdentityUser>> _signIn;
    private readonly ApiAuthController _controller;

    public AccountApiAuthControllerTests()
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

        _controller = new ApiAuthController(_signIn.Object)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
    }

    [Theory]
    [InlineData("2fa", RamshaAccountAuthErrorsCodes.RequiresTwoFactor)]
    [InlineData("locked", RamshaAccountAuthErrorsCodes.IsLockedOut)]
    [InlineData("notallowed", RamshaAccountAuthErrorsCodes.IsNotAllowed)]
    [InlineData("failed", RamshaAccountAuthErrorsCodes.Default)]
    public async Task Login_maps_failed_signIn_results_to_shared_error_codes(string kind, string expectedCode)
    {
        // Arrange
        var signInResult = kind switch
        {
            "2fa" => SignInResult.TwoFactorRequired,
            "locked" => SignInResult.LockedOut,
            "notallowed" => SignInResult.NotAllowed,
            _ => SignInResult.Failed
        };
        _signIn
            .Setup(s => s.PasswordSignInAsync("alice", "pw", true, true))
            .ReturnsAsync(signInResult);

        // Act
        var response = await _controller.Login(new() { UserName = "alice", Password = "pw", RememberMe = true });

        // Assert
        var actionResult = Assert.IsType<RamshaActionResult>(response.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, actionResult.StatusCode);
        var error = Assert.IsType<RamshaActionResultError>(actionResult.Value);
        Assert.Equal(expectedCode, error.Code);
    }

    [Fact]
    public async Task Login_returns_username_when_credentials_are_valid()
    {
        // Arrange
        _signIn
            .Setup(s => s.PasswordSignInAsync("alice", "pw", false, true))
            .ReturnsAsync(SignInResult.Success);

        // Act
        var response = await _controller.Login(new() { UserName = "alice", Password = "pw" });

        // Assert
        var actionResult = Assert.IsType<RamshaActionResult>(response.Result);
        Assert.Equal(StatusCodes.Status200OK, actionResult.StatusCode);
        var payload = Assert.IsType<RamshaLoginResponse>(actionResult.Value);
        Assert.Equal("alice", payload.Username);
    }

    [Fact]
    public async Task Logout_signs_out_and_returns_no_content()
    {
        // Act
        var actionResult = Assert.IsType<RamshaActionResult>(await _controller.Logout());

        // Assert
        Assert.Equal(StatusCodes.Status204NoContent, actionResult.StatusCode);
        _signIn.Verify(s => s.SignOutAsync(), Times.Once);
    }

    public void Dispose() => _users.Object.Dispose();
}
