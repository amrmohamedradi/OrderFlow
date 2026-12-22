using FluentAssertions;
using MassTransit;
using MassTransit.Testing;
using Microsoft.Extensions.DependencyInjection;
using OrderFlow.BuildingBlocks.Contracts.Commands;
using OrderFlow.BuildingBlocks.Contracts.Events;
using OrderFlow.OrderService.Application.Sagas;
using Xunit;

namespace OrderFlow.OrderService.UnitTests.Sagas;

public class OrderSagaTests : IAsyncLifetime
{
    private readonly Guid _orderId = Guid.NewGuid();
    private ServiceProvider _provider = null!;
    private ITestHarness _harness = null!;
    private ISagaStateMachineTestHarness<OrderSaga, OrderSagaState> _saga = null!;

    public async Task InitializeAsync()
    {
        _provider = new ServiceCollection()
            .AddMassTransitTestHarness(x => x.AddSagaStateMachine<OrderSaga, OrderSagaState>())
            .BuildServiceProvider(true);
        _harness = _provider.GetRequiredService<ITestHarness>();
        await _harness.Start();
        _saga = _harness.GetSagaStateMachineHarness<OrderSaga, OrderSagaState>();

        await PublishAndReach(
            new OrderCreatedEvent(_orderId, "Alice", "alice@example.com", 10m, DateTime.UtcNow, "MOUSE", 2),
            x => x.ReservingStock);
    }

    public async Task DisposeAsync() => await _provider.DisposeAsync();

    [Fact]
    public async Task HappyPath_ShouldReserveThenNotifyThenConfirm()
    {
        (await _harness.Published.Any<ReserveStock>(x => x.Context.Message == new ReserveStock(_orderId, "MOUSE", 2)))
            .Should().BeTrue();

        await PublishAndReach(new StockReservedEvent(_orderId), x => x.NotifyingCustomer);
        (await _harness.Published.Any<SendOrderNotification>(x => x.Context.Message.Email == "alice@example.com"))
            .Should().BeTrue();

        await PublishAndReach(new NotificationSentEvent(_orderId, Guid.NewGuid(), DateTime.UtcNow), x => x.Completed);
        (await _harness.Published.Any<ConfirmOrder>()).Should().BeTrue();
        Published<ReleaseStock>().Should().Be(0);
    }

    [Fact]
    public async Task StockRejected_ShouldRejectTheOrder_AndNeverEmail()
    {
        await PublishAndReach(new StockRejectedEvent(_orderId, "Out of stock."), x => x.Cancelled);

        (await _harness.Published.Any<RejectOrder>(x => x.Context.Message.Reason == "Out of stock.")).Should().BeTrue();
        Published<SendOrderNotification>().Should().Be(0);
        Published<ReleaseStock>().Should().Be(0);
    }

    [Fact]
    public async Task NotificationFailed_ShouldReleaseTheStockAndRejectTheOrder()
    {
        await PublishAndReach(new StockReservedEvent(_orderId), x => x.NotifyingCustomer);
        await PublishAndReach(new NotificationFailedEvent(_orderId), x => x.Cancelled);

        (await _harness.Published.Any<ReleaseStock>()).Should().BeTrue();
        (await _harness.Published.Any<RejectOrder>()).Should().BeTrue();
    }

    [Fact]
    public async Task CancelledByCustomer_AfterReservation_ShouldReleaseTheStock()
    {
        await PublishAndReach(new StockReservedEvent(_orderId), x => x.NotifyingCustomer);
        await PublishAndReach(new OrderCancelledEvent(_orderId), x => x.Cancelled);

        (await _harness.Published.Any<ReleaseStock>()).Should().BeTrue();
    }

    [Fact]
    public async Task CancelledWhileReserving_ShouldReleaseTheLateReservationExactlyOnce()
    {
        await PublishAndReach(new OrderCancelledEvent(_orderId), x => x.Cancelled);
        await _harness.Bus.Publish(new StockReservedEvent(_orderId));

        (await _harness.Published.Any<ReleaseStock>()).Should().BeTrue();
        Published<ReleaseStock>().Should().Be(1);
        Published<SendOrderNotification>().Should().Be(0);
    }

    private async Task PublishAndReach<T>(T message, Func<OrderSaga, State> state) where T : class
    {
        await _harness.Bus.Publish(message);
        (await _saga.Exists(_orderId, state)).Should().NotBeNull();
    }

    // Waits until the harness goes quiet, after which it observes nothing new. Keep it last in a test.
    private int Published<T>() where T : class => _harness.Published.Select<T>().Count();
}
