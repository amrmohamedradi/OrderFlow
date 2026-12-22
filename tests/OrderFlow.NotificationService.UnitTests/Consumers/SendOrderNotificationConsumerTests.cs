using FluentAssertions;
using MassTransit;
using MassTransit.Testing;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using OrderFlow.BuildingBlocks.Contracts.Commands;
using OrderFlow.BuildingBlocks.Contracts.Events;
using OrderFlow.NotificationService.Application.Consumers;
using OrderFlow.NotificationService.Application.Features.Notifications.Commands.CreateNotification;
using Xunit;

namespace OrderFlow.NotificationService.UnitTests.Consumers;

public class SendOrderNotificationConsumerTests : IAsyncLifetime
{
    private ITestHarness _harness = null!;
    private ISender _sender = null!;
    private ServiceProvider _provider = null!;

    public async Task InitializeAsync()
    {
        _sender = Substitute.For<ISender>();
        RespondWith(sentAt: DateTime.UtcNow);

        var services = new ServiceCollection();

        services.AddSingleton(_sender);
        services.AddSingleton(Substitute.For<ILogger<SendOrderNotificationConsumer>>());

        services.AddMassTransitTestHarness(x =>
        {
            x.AddConsumer<SendOrderNotificationConsumer>();
        });

        _provider = services.BuildServiceProvider(true);
        _harness = _provider.GetRequiredService<ITestHarness>();
        await _harness.Start();
    }

    public async Task DisposeAsync()
    {
        await _harness.Stop();
        await _provider.DisposeAsync();
    }

    [Fact]
    public async Task Consume_WhenSendOrderNotificationReceived_ShouldDispatchCreateNotificationCommand()
    {
                var orderId = Guid.NewGuid();
        var email = "alice@example.com";
        var @event = new SendOrderNotification(orderId, email);

                await _harness.Bus.Publish(@event);

                (await _harness.Consumed.Any<SendOrderNotification>()).Should().BeTrue();

                await _sender.Received(1).Send(
            Arg.Any<CreateNotificationCommand>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Consume_WhenSendOrderNotificationReceived_ShouldPassCorrectOrderIdAndEmailToCommand()
    {
                var orderId = Guid.NewGuid();
        const string email = "bob@example.com";
        var @event = new SendOrderNotification(orderId, email);

                await _harness.Bus.Publish(@event);

                (await _harness.Consumed.Any<SendOrderNotification>()).Should().BeTrue();

                await _sender.Received(1).Send(
            Arg.Is<CreateNotificationCommand>(cmd =>
                cmd.OrderId == orderId &&
                cmd.Email == email),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Consume_WhenEmailWasSent_ShouldPublishNotificationSentEvent()
    {
        var orderId = Guid.NewGuid();

        await _harness.Bus.Publish(new SendOrderNotification(orderId, "carol@example.com"));

        (await _harness.Published.Any<NotificationSentEvent>(x => x.Context.Message.OrderId == orderId))
            .Should().BeTrue();
    }

    [Fact]
    public async Task Consume_WhenEmailFailedForGood_ShouldPublishNotificationFailedEvent()
    {
        RespondWith(sentAt: null);

        await _harness.Bus.Publish(new SendOrderNotification(Guid.NewGuid(), "dan@example.com"));

        (await _harness.Consumed.Any<SendOrderNotification>()).Should().BeTrue();
        (await _harness.Published.Any<NotificationFailedEvent>()).Should().BeTrue();
        _harness.Published.Select<NotificationSentEvent>().Should().BeEmpty();
    }

    [Fact]
    public async Task Consume_OnFirstDelivery_ShouldNotBeTheFinalAttempt()
    {
        await _harness.Bus.Publish(new SendOrderNotification(Guid.NewGuid(), "eve@example.com"));

        (await _harness.Consumed.Any<SendOrderNotification>()).Should().BeTrue();
        await _sender.Received(1).Send(
            Arg.Is<CreateNotificationCommand>(cmd => !cmd.IsFinalAttempt),
            Arg.Any<CancellationToken>());
    }

    private void RespondWith(DateTime? sentAt) =>
        _sender.Send(Arg.Any<CreateNotificationCommand>(), Arg.Any<CancellationToken>())
            .Returns(new CreateNotificationResponse(
                Guid.NewGuid(), "x@example.com", sentAt is null ? "Failed" : "Sent", DateTime.UtcNow, sentAt));
}
