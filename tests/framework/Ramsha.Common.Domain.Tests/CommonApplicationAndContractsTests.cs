using Microsoft.Extensions.DependencyInjection;
using Moq;
using Ramsha.Common.Application;
using Ramsha.Common.Contracts;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Tests;

public class CommonApplicationAndContractsTests
{
    private class BaseDto;
    private sealed class CustomDto : BaseDto;

    private sealed class SampleService : RamshaService
    {
        public Task<T> RunInUow<T>(Func<Task<T>> action, bool transactional = false)
            => transactional ? TransactionalUnitOfWork(action) : UnitOfWork(action);

        public Task RunVoidInUow(Func<Task> action, bool transactional = false)
            => transactional ? TransactionalUnitOfWork(action) : UnitOfWork(action);

        public IRamshaResult[] AllResults() =>
        [
            NoContent,
            Success(),
            Success(42),
            NotFound(message: "missing"),
            Invalid(message: "bad"),
            Unauthenticated(message: "unauth"),
            Forbidden(message: "forbidden"),
            InternalError(message: "boom")
        ];
    }

    [Fact]
    public void ContractsOptionsBase_replaces_and_falls_back_to_base_dto()
    {
        var options = new ContractsOptionsBase();
        Assert.Equal(typeof(BaseDto), options.GetReplacedDtoOrBase<BaseDto>());

        options.ReplaceDto<BaseDto, CustomDto>();
        Assert.Equal(typeof(CustomDto), options.GetReplacedDtoOrBase<BaseDto>());

        options.ReplaceDto(typeof(BaseDto), null!);
        Assert.Equal(typeof(BaseDto), options.GetReplacedDtoOrBase(typeof(BaseDto)));
    }

    [Fact]
    public void RamshaService_result_helpers_produce_expected_statuses()
    {
        var service = new SampleService();
        var results = service.AllResults();

        Assert.Equal(RamshaResultStatus.NoContent, results[0].Status);
        Assert.True(results[1].Succeeded);
        Assert.Equal(42, Assert.IsType<SuccessResult<int>>(results[2]).Value);
        Assert.Equal(RamshaResultStatus.NotFound, results[3].Status);
        Assert.Equal(RamshaResultStatus.Invalid, results[4].Status);
        Assert.Equal(RamshaResultStatus.Unauthenticated, results[5].Status);
        Assert.Equal(RamshaResultStatus.Forbidden, results[6].Status);
        Assert.Equal(RamshaResultStatus.InternalError, results[7].Status);
    }

    [Fact]
    public async Task RamshaService_UnitOfWork_uses_reserved_uow_and_saves_changes()
    {
        var currentUow = new Mock<IUnitOfWork>();
        var manager = new Mock<IUnitOfWorkManager>();
        manager.Setup(m => m.TryBeginReserved(
                RamshaUnitOfWorkReservationNames.ActionUnitOfWorkReservationName,
                It.Is<UnitOfWorkOptions>(o => o.IsTransactional)))
            .Returns(true);
        manager.SetupGet(m => m.Current).Returns(currentUow.Object);

        var services = new ServiceCollection();
        services.AddSingleton(manager.Object);
        await using var provider = services.BuildServiceProvider();

        var service = new SampleService { ServiceProvider = provider };
        var value = await service.RunInUow(() => Task.FromResult("ok"), transactional: true);

        Assert.Equal("ok", value);
        currentUow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        manager.Verify(m => m.Begin(It.IsAny<UnitOfWorkOptions>(), It.IsAny<bool>()), Times.Never);
    }

    [Fact]
    public async Task RamshaService_UnitOfWork_begins_and_completes_when_no_reserved_uow_exists()
    {
        var startedUow = new Mock<IUnitOfWork>();
        var manager = new Mock<IUnitOfWorkManager>();
        manager.Setup(m => m.TryBeginReserved(It.IsAny<string>(), It.IsAny<UnitOfWorkOptions>()))
            .Returns(false);
        manager.Setup(m => m.Begin(It.IsAny<UnitOfWorkOptions>(), It.IsAny<bool>()))
            .Returns(startedUow.Object);

        var services = new ServiceCollection();
        services.AddSingleton(manager.Object);
        await using var provider = services.BuildServiceProvider();

        var service = new SampleService { ServiceProvider = provider };
        var executed = false;
        await service.RunVoidInUow(() =>
        {
            executed = true;
            return Task.CompletedTask;
        });

        Assert.True(executed);
        startedUow.Verify(u => u.CompleteAsync(It.IsAny<CancellationToken>()), Times.Once);
    }
}
