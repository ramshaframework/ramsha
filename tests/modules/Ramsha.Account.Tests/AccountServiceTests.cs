using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.Account.Application;
using Ramsha.Account.Contracts;
using Ramsha.Identity.Domain;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Tests;

public sealed class AccountServiceTests : IDisposable
{
    private readonly Mock<RamshaIdentityUserManager<RamshaIdentityUser>> _userManager;
    private readonly Mock<IUnitOfWorkManager> _uowManager = new();
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly ServiceProvider _provider;
    private readonly RamshaAccountService<RamshaIdentityUser, RamshaRegisterDto> _service;

    public AccountServiceTests()
    {
        _userManager = new Mock<RamshaIdentityUserManager<RamshaIdentityUser>>(
            Mock.Of<IUserStore<RamshaIdentityUser>>(),
            Options.Create(new IdentityOptions()),
            Mock.Of<IPasswordHasher<RamshaIdentityUser>>(),
            Array.Empty<IUserValidator<RamshaIdentityUser>>(),
            Array.Empty<IPasswordValidator<RamshaIdentityUser>>(),
            Mock.Of<ILookupNormalizer>(),
            new IdentityErrorDescriber(),
            Mock.Of<IServiceProvider>(),
            NullLogger<RamshaIdentityUserManager<RamshaIdentityUser>>.Instance,
            Mock.Of<IIdentityRoleRepository<RamshaIdentityRole<Guid>, Guid>>());

        _uowManager
            .Setup(m => m.TryBeginReserved(It.IsAny<string>(), It.IsAny<UnitOfWorkOptions>()))
            .Returns(false);
        _uowManager
            .Setup(m => m.Begin(It.IsAny<UnitOfWorkOptions>(), It.IsAny<bool>()))
            .Returns(_uow.Object);

        var services = new ServiceCollection();
        services.AddSingleton(_uowManager.Object);
        _provider = services.BuildServiceProvider();

        _service = new RamshaAccountService<RamshaIdentityUser, RamshaRegisterDto>(_userManager.Object)
        {
            ServiceProvider = _provider
        };
    }

    [Fact]
    public async Task RegisterAsync_creates_user_assigns_default_roles_and_returns_id()
    {
        // Arrange
        RamshaIdentityUser? captured = null;
        _userManager
            .Setup(m => m.CreateAsync(It.IsAny<RamshaIdentityUser>(), "P@ssw0rd!"))
            .Callback<RamshaIdentityUser, string>((u, _) => captured = u)
            .ReturnsAsync(IdentityResult.Success);
        _userManager
            .Setup(m => m.AddToDefaultRoles(It.IsAny<RamshaIdentityUser>()))
            .Returns(Task.CompletedTask);

        // Act
        var result = await _service.RegisterAsync(new RamshaRegisterDto
        {
            Username = "alice",
            Email = "alice@example.com",
            Password = "P@ssw0rd!"
        });

        // Assert
        var success = Assert.IsType<SuccessResult<string>>(result);
        Assert.NotNull(captured);
        Assert.Equal("alice", captured.UserName);
        Assert.Equal("alice@example.com", captured.Email);
        Assert.NotEqual(Guid.Empty, captured.Id);
        Assert.Equal(captured.Id.ToString(), success.Value);
        _userManager.Verify(m => m.AddToDefaultRoles(captured), Times.Once);
    }

    [Fact]
    public async Task RegisterAsync_returns_invalid_error_and_skips_default_roles_on_failure()
    {
        // Arrange
        _userManager
            .Setup(m => m.CreateAsync(It.IsAny<RamshaIdentityUser>(), It.IsAny<string>()))
            .ReturnsAsync(IdentityResult.Failed(new IdentityError
            {
                Code = "DuplicateUserName",
                Description = "User already exists."
            }));

        // Act
        var result = await _service.RegisterAsync(new RamshaRegisterDto
        {
            Username = "alice",
            Email = "alice@example.com",
            Password = "weak"
        });

        // Assert
        var error = Assert.IsType<RamshaErrorResult>(result);
        Assert.Equal(RamshaResultStatus.Invalid, error.Status);
        var named = Assert.Single(error.Errors!);
        Assert.Equal("DuplicateUserName", named.Code);
        _userManager.Verify(m => m.AddToDefaultRoles(It.IsAny<RamshaIdentityUser>()), Times.Never);
    }

    [Fact]
    public async Task ResetPasswordAsync_returns_not_found_when_user_does_not_exist()
    {
        // Arrange
        _userManager.Setup(m => m.FindByNameAsync("missing")).ReturnsAsync((RamshaIdentityUser?)null);

        // Act
        var result = await _service.ResetPasswordAsync("missing", "tok", "NewPass1!");

        // Assert
        Assert.Equal(RamshaResultStatus.NotFound, result.Status);
        _uow.Verify(u => u.CompleteAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ResetPasswordAsync_returns_invalid_error_when_identity_rejects_token()
    {
        // Arrange
        var user = new RamshaIdentityUser(Guid.NewGuid(), "alice");
        _userManager.Setup(m => m.FindByNameAsync("alice")).ReturnsAsync(user);
        _userManager
            .Setup(m => m.ResetPasswordAsync(user, "bad-tok", "NewPass1!"))
            .ReturnsAsync(IdentityResult.Failed(new IdentityError
            {
                Code = "InvalidToken",
                Description = "Invalid token."
            }));

        // Act
        var result = await _service.ResetPasswordAsync("alice", "bad-tok", "NewPass1!");

        // Assert
        var error = Assert.IsType<RamshaErrorResult>(result);
        Assert.Equal(RamshaResultStatus.Invalid, error.Status);
        Assert.Equal("InvalidToken", Assert.Single(error.Errors!).Code);
        _uow.Verify(u => u.CompleteAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ResetPasswordAsync_returns_success_when_identity_succeeds()
    {
        // Arrange
        var user = new RamshaIdentityUser(Guid.NewGuid(), "alice");
        _userManager.Setup(m => m.FindByNameAsync("alice")).ReturnsAsync(user);
        _userManager
            .Setup(m => m.ResetPasswordAsync(user, "good-tok", "NewPass1!"))
            .ReturnsAsync(IdentityResult.Success);

        // Act
        var result = await _service.ResetPasswordAsync("alice", "good-tok", "NewPass1!");

        // Assert
        Assert.Equal(RamshaResultStatus.OK, result.Status);
        _uow.Verify(u => u.CompleteAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ConfirmEmailAsync_returns_not_found_when_user_does_not_exist()
    {
        // Arrange
        _userManager.Setup(m => m.FindByEmailAsync("missing@example.com")).ReturnsAsync((RamshaIdentityUser?)null);

        // Act
        var result = await _service.ConfirmEmailAsync("missing@example.com", "tok");

        // Assert
        Assert.Equal(RamshaResultStatus.NotFound, result.Status);
        _uow.Verify(u => u.CompleteAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ConfirmEmailAsync_returns_invalid_error_when_identity_rejects_token()
    {
        // Arrange
        var user = new RamshaIdentityUser(Guid.NewGuid(), "alice");
        _userManager.Setup(m => m.FindByEmailAsync("alice@example.com")).ReturnsAsync(user);
        _userManager
            .Setup(m => m.ConfirmEmailAsync(user, "bad-tok"))
            .ReturnsAsync(IdentityResult.Failed(new IdentityError
            {
                Code = "InvalidToken",
                Description = "Invalid token."
            }));

        // Act
        var result = await _service.ConfirmEmailAsync("alice@example.com", "bad-tok");

        // Assert
        var error = Assert.IsType<RamshaErrorResult>(result);
        Assert.Equal(RamshaResultStatus.Invalid, error.Status);
        Assert.Equal("InvalidToken", Assert.Single(error.Errors!).Code);
        _uow.Verify(u => u.CompleteAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ConfirmEmailAsync_returns_success_when_identity_succeeds()
    {
        // Arrange
        var user = new RamshaIdentityUser(Guid.NewGuid(), "alice");
        _userManager.Setup(m => m.FindByEmailAsync("alice@example.com")).ReturnsAsync(user);
        _userManager
            .Setup(m => m.ConfirmEmailAsync(user, "good-tok"))
            .ReturnsAsync(IdentityResult.Success);

        // Act
        var result = await _service.ConfirmEmailAsync("alice@example.com", "good-tok");

        // Assert
        Assert.Equal(RamshaResultStatus.OK, result.Status);
        _uow.Verify(u => u.CompleteAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    public void Dispose()
    {
        _userManager.Object.Dispose();
        _provider.Dispose();
    }
}
