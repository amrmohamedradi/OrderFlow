using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderFlow.OrderService.Infrastructure.Persistence;
using OrderFlow.OrderService.IntegrationTests.Infrastructure;
using Xunit;

namespace OrderFlow.OrderService.IntegrationTests.Api;

/// <summary>HTTP in, through the outbox, RabbitMQ and the saga, and back into the order.</summary>
[Collection("OrderService Integration")]
public class OrderSagaFlowTests
{
    private readonly OrderServiceWebAppFactory _factory;
    private readonly HttpClient _client;

    public OrderSagaFlowTests(OrderServiceWebAppFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Order_WhenEveryStepSucceeds_ShouldBeConfirmed()
    {
        var order = await WaitForDecisionAsync(await PlaceAsync("TEST-OK"));

        order.GetProperty("status").GetString().Should().Be("Confirmed");
        order.GetProperty("step").GetString().Should().Be("Completed");
    }

    [Fact]
    public async Task Order_WhenStockIsRejected_ShouldBeCancelledWithTheReason()
    {
        var order = await WaitForDecisionAsync(await PlaceAsync("TEST-NO-STOCK"));

        order.GetProperty("status").GetString().Should().Be("Cancelled");
        order.GetProperty("cancellationReason").GetString().Should().Be("Out of stock.");
    }

    [Fact]
    public async Task Order_WhenEmailFails_ShouldBeCancelledAndItsStockReleased()
    {
        var id = await PlaceAsync("TEST-NO-EMAIL");
        var order = await WaitForDecisionAsync(id);

        order.GetProperty("status").GetString().Should().Be("Cancelled");
        for (var i = 0; i < 50 && !_factory.ReleasedOrders.Contains(id); i++)
            await Task.Delay(200);
        _factory.ReleasedOrders.Should().Contain(id);
    }

    [Fact]
    public async Task SameIdempotencyKey_SentTenTimesAtOnce_ShouldCreateOneOrder()
    {
        var key = Guid.NewGuid().ToString();

        var responses = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => PostAsync("TEST-PENDING", key)));

        responses.Should().OnlyContain(x => x.StatusCode == HttpStatusCode.Created);
        var ids = await Task.WhenAll(responses.Select(IdOf));
        ids.Distinct().Should().ContainSingle();
        responses.Count(x => x.Headers.Contains("Idempotency-Replayed")).Should().Be(9);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OrderDbContext>();
        (await db.Orders.CountAsync(x => x.IdempotencyKey == key)).Should().Be(1);
    }

    [Fact]
    public async Task SameIdempotencyKey_WithADifferentOrder_ShouldReturn422()
    {
        var key = Guid.NewGuid().ToString();
        await PostAsync("TEST-PENDING", key);

        var response = await PostAsync("TEST-PENDING", key, quantity: 2);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    private async Task<Guid> PlaceAsync(string sku) => await IdOf(await PostAsync(sku));

    private Task<HttpResponseMessage> PostAsync(string sku, string? idempotencyKey = null, int quantity = 1)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/orders")
        {
            Content = JsonContent.Create(new
            {
                customerName = "Alice", email = "alice@example.com", totalPrice = 10m, sku, quantity
            })
        };
        if (idempotencyKey is not null)
            request.Headers.Add("Idempotency-Key", idempotencyKey);
        return _client.SendAsync(request);
    }

    private static async Task<Guid> IdOf(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

    private async Task<JsonElement> WaitForDecisionAsync(Guid id)
    {
        JsonElement order = default;
        for (var i = 0; i < 100; i++)
        {
            order = await _client.GetFromJsonAsync<JsonElement>($"/api/orders/{id}");
            if (order.GetProperty("status").GetString() != "Pending")
                break;
            await Task.Delay(200);
        }
        return order;
    }
}
