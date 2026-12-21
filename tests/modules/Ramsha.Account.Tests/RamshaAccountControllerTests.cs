using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Ramsha.Account.Api;
using Ramsha.Account.Contracts;
using Ramsha.AspNetCore.Mvc;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Tests;

public sealed class RamshaAccountControllerTests : IAsyncDisposable
{
    private readonly Mock<IRamshaAccountService<RamshaRegisterDto>> _accountService = new();
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly Mock<IUnitOfWorkManager> _uowManager = new();
    private readonly ServiceProvider _provider;
    private readonly RamshaAccountController<RamshaRegisterDto> _controller;

    public RamshaAccountControllerTests()
    {
        _uowManager
            .Setup(m => m.TryBeginReserved(It.IsAny<string>(), It.IsAny<UnitOfWorkOptions>()))
            .Returns(false);
        _uowManager
            .Setup(m => m.Begin(It.IsAny<UnitOfWorkOptions>(), It.IsAny<bool>()))
            .Returns(_uow.Object);

        var services = new ServiceCollection();
        services.AddSingleton(_uowManager.Object);
        _provider = services.BuildServiceProvider();

        _controller = new RamshaAccountController<RamshaRegisterDto>(_accountService.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { RequestServices = _provider }
            }
        };
    }

    [Fact]
    public async Task Register_delegates_to_account_service_within_unit_of_work()
    {
        // Arrange
        var dto = new RamshaRegisterDto { Username = "bob", Email = "bob@example.com", Password = "pw" };
        _accountService.Setup(s => s.RegisterAsync(dto)).ReturnsAsync(RamshaResults.Success("id-1"));

        // Act
        var result = Assert.IsType<RamshaActionResult>(await _controller.Register(dto));

        // Assert
        Assert.Equal(StatusCodes.Status200OK, result.StatusCode);
        Assert.Equal("id-1", result.Value);
        _uow.Verify(u => u.CompleteAsync(It.IsAny<CancellationToken>()), Times.Once);
        _accountService.Verify(s => s.RegisterAsync(dto), Times.Once);
    }

    [Fact]
    public async Task ResetPassword_delegates_to_account_service()
    {
        // Arrange
        _accountService
            .Setup(s => s.ResetPasswordAsync("bob", "t1", "new"))
            .ReturnsAsync(RamshaResults.Success());

        // Act
        var result = Assert.IsType<RamshaActionResult>(await _controller.ResetPassword("bob", "t1", "new"));

        // Assert
        Assert.Equal(StatusCodes.Status200OK, result.StatusCode);
        _accountService.Verify(s => s.ResetPasswordAsync("bob", "t1", "new"), Times.Once);
    }

    [Fact]
    public async Task ConfirmEmail_delegates_to_account_service()
    {
        // Arrange
        _accountService
            .Setup(s => s.ConfirmEmailAsync("bob@example.com", "t2"))
            .ReturnsAsync(RamshaResults.Success());

        // Act
        var result = Assert.IsType<RamshaActionResult>(await _controller.ConfirmEmail("bob@example.com", "t2"));

        // Assert
        Assert.Equal(StatusCodes.Status200OK, result.StatusCode);
        _accountService.Verify(s => s.ConfirmEmailAsync("bob@example.com", "t2"), Times.Once);
    }

    public ValueTask DisposeAsync() => _provider.DisposeAsync();
}
