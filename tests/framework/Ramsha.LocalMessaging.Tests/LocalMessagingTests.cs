using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.LocalMessaging;
using Ramsha.LocalMessaging.Abstractions;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Tests;

public class LocalMessagingTests(LocalMessagingTests.MessagingFixture fixture)
    : IClassFixture<LocalMessagingTests.MessagingFixture>
{
    public sealed class MessagingFixture : IAsyncDisposable
    {
        public ServiceProvider Provider { get; }

        public MessagingFixture()
        {
            var services = new ServiceCollection();
            services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
            services.AddSingleton<EventSink>();
            services.AddRamsha(r => r.AddModule<MessagingTestModule>());
            Provider = services.BuildServiceProvider();
        }

        public ValueTask DisposeAsync() => Provider.DisposeAsync();
    }
    public sealed record AddNumbersCommand(int A, int B) : IRamshaCommand<int>;
    public sealed record PingCommand(string Value) : IRamshaCommand;
    public sealed record DoubleQuery(int Number) : IRamshaQuery<int>;
    public sealed record CheckQuery(bool Succeed) : IRamshaQuery;
    public sealed record SampleEvent(string Text);
    public sealed record UnhandledEvent(string Text);

    public sealed class EventSink
    {
        public List<string> Received { get; } = [];
    }

    public sealed class AddNumbersHandler : RamshaCommandHandler<AddNumbersCommand, int>
    {
        public override Task<int> HandleAsync(AddNumbersCommand message, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(message.A + message.B);
        }
    }

    public sealed class PingHandler : RamshaCommandHandler<PingCommand>
    {
        public override Task<IRamshaResult> HandleAsync(PingCommand message, CancellationToken cancellationToken = default)
            => Task.FromResult<IRamshaResult>(RamshaResults.Success(message.Value));
    }

    public sealed class DoubleQueryHandler : RamshaQueryHandler<DoubleQuery, int>
    {
        public override Task<int> HandleAsync(DoubleQuery message, CancellationToken cancellationToken = default)
            => Task.FromResult(message.Number * 2);
    }

    public sealed class CheckQueryHandler : RamshaQueryHandler<CheckQuery>
    {
        public override Task<IRamshaResult> HandleAsync(CheckQuery message, CancellationToken cancellationToken = default)
            => Task.FromResult<IRamshaResult>(message.Succeed ? NoContent : RamshaResults.NotFound(message: "missing"));
    }

    public sealed class SampleEventHandler(EventSink sink) : LocalEventHandler<SampleEvent>
    {
        public override Task HandleAsync(SampleEvent message, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            sink.Received.Add(message.Text);
            return Task.CompletedTask;
        }
    }

    private sealed class MessagingTestModule : RamshaModule
    {
        public override void Register(RegisterContext context)
            => context.DependsOn<LocalMessagingModule>();

        public override void Prepare(PrepareContext context)
            => context.PrepareOptions<LocalMessagingOptions>(o => o.AddMessagesFromAssembly<MessagingTestModule>());
    }

    [Fact]
    public void LocalMessagingOptions_deduplicates_assemblies_and_records_command_handlers()
    {
        var options = new LocalMessagingOptions();
        options.AddMessagesFromAssembly<LocalMessagingTests>()
            .AddMessagesFromAssembly(typeof(LocalMessagingTests).Assembly);
        options.AddCommandHandler(typeof(AddNumbersHandler));

        Assert.Single(options.Assemblies);
        Assert.Equal([typeof(AddNumbersHandler)], options.CommandHandlers);
    }

    [Fact]
    public async Task Mediator_dispatches_typed_and_result_commands_and_queries()
    {
        using var scope = fixture.Provider.CreateScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IRamshaMediator>();

        Assert.Equal(7, await mediator.Send(new AddNumbersCommand(3, 4)));

        var ping = await mediator.Send((IRamshaCommand)new PingCommand("pong"));
        Assert.True(ping.Succeeded);

        Assert.Equal(10, await mediator.Send(new DoubleQuery(5)));

        var ok = await mediator.Send((IRamshaQuery)new CheckQuery(true));
        Assert.True(ok.Succeeded);

        var missing = await mediator.Send((IRamshaQuery)new CheckQuery(false));
        Assert.False(missing.Succeeded);
        Assert.Equal(RamshaResultStatus.NotFound, missing.Status);
    }

    [Fact]
    public async Task LocalBus_and_UnitOfWorkLocalBus_publish_single_and_multiple_events()
    {
        using var scope = fixture.Provider.CreateScope();
        var sink = scope.ServiceProvider.GetRequiredService<EventSink>();
        sink.Received.Clear();
        var bus = scope.ServiceProvider.GetRequiredService<ILocalBus>();
        var uowBus = scope.ServiceProvider.GetRequiredService<IUnitOfWorkLocalEventBus>();

        await bus.Publish(new SampleEvent("one"));
        await bus.PublishMany([new SampleEvent("two"), new SampleEvent("three")]);
        await uowBus.Publish(new UoWLocalEvent(new SampleEvent("uow-one")));
        await uowBus.PublishMany([new UoWLocalEvent(new SampleEvent("uow-two"))]);

        Assert.Equal(["one", "two", "three", "uow-one", "uow-two"], sink.Received);
    }

    [Fact]
    public async Task LocalBus_honors_ThrowIfNoHandler_option()
    {
        using var scope = fixture.Provider.CreateScope();
        var bus = scope.ServiceProvider.GetRequiredService<ILocalBus>();

        await bus.Publish(new UnhandledEvent("ignored"), new LocalBusPublishOptions { ThrowIfNoHandler = false });
        await Assert.ThrowsAnyAsync<Exception>(() =>
            bus.Publish(new UnhandledEvent("required"), new LocalBusPublishOptions { ThrowIfNoHandler = true }));
    }

    [Fact]
    public async Task Mediator_propagates_cancellation_token_to_handlers()
    {
        using var scope = fixture.Provider.CreateScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IRamshaMediator>();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            mediator.Send(new AddNumbersCommand(1, 2), cts.Token));
    }
}
