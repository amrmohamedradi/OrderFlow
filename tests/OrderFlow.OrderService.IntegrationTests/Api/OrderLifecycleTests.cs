using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderFlow.OrderService.Application.Features.Orders.Commands.ConfirmOrder;
using OrderFlow.OrderService.Infrastructure.Persistence;
using OrderFlow.OrderService.IntegrationTests.Infrastructure;
using Xunit;

namespace OrderFlow.OrderService.IntegrationTests.Api;

[Collection("OrderService Integration")]
public class OrderLifecycleTests
{
    private readonly HttpClient _client;
    private readonly OrderServiceWebAppFactory _factory;

    public OrderLifecycleTests(OrderServiceWebAppFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task CreatedOrder_ShouldBeReadableAtItsLocation_WithMaskedEmailAndUtcDate()
    {
        var created = await CreateOrderAsync();

        var response = await _client.GetAsync(created.Headers.Location);
        var order = await response.Content.ReadFromJsonAsync<JsonElement>();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        order.GetProperty("status").GetString().Should().Be("Pending");
        order.GetProperty("email").GetString().Should().Be("a***@example.com");
        order.GetProperty("createdAt").GetString().Should().EndWith("Z");
    }

    [Fact]
    public async Task GetOrder_WhenItDoesNotExist_ShouldReturn404()
    {
        var response = await _client.GetAsync($"/api/orders/{Guid.NewGuid()}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetOrders_ShouldReturnNewestFirstAndRespectPageSize()
    {
        await CreateOrderAsync();
        var newest = await IdOf(await CreateOrderAsync());

        var page = await _client.GetFromJsonAsync<JsonElement>("/api/orders?page=1&pageSize=1");

        page.GetProperty("items").GetArrayLength().Should().Be(1);
        page.GetProperty("items")[0].GetProperty("id").GetGuid().Should().Be(newest);
        page.GetProperty("totalCount").GetInt32().Should().BeGreaterThanOrEqualTo(2);
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    [InlineData("page=2147483647")]
    public async Task GetOrders_WithInvalidPaging_ShouldReturn400(string query)
    {
        var response = await _client.GetAsync($"/api/orders?{query}");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CancelOrder_WhenPending_ShouldCancelOnceThenConflict()
    {
        var id = await IdOf(await CreateOrderAsync());

        var first = await _client.PostAsync($"/api/orders/{id}/cancel", null);
        var second = await _client.PostAsync($"/api/orders/{id}/cancel", null);

        first.StatusCode.Should().Be(HttpStatusCode.OK);
        second.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await StatusOf(id)).Should().Be("Cancelled");
    }

    [Fact]
    public async Task ConfirmOrder_WhenDeliveredTwice_ShouldConfirmAndStayConfirmed()
    {
        var id = await IdOf(await CreateOrderAsync());

        await ConfirmAsync(id);
        await ConfirmAsync(id);

        (await StatusOf(id)).Should().Be("Confirmed");
    }

    [Fact]
    public async Task ConfirmOrder_WhenAlreadyCancelled_ShouldLeaveItCancelled()
    {
        var id = await IdOf(await CreateOrderAsync());
        await _client.PostAsync($"/api/orders/{id}/cancel", null);

        await ConfirmAsync(id);

        (await StatusOf(id)).Should().Be("Cancelled");
    }

    [Fact]
    public async Task ConfirmAndCancel_RacingOnTheSameOrder_ShouldLetOnlyOneWin()
    {
        var id = await IdOf(await CreateOrderAsync());
        using var scopeA = _factory.Services.CreateScope();
        using var scopeB = _factory.Services.CreateScope();
        var dbA = scopeA.ServiceProvider.GetRequiredService<OrderDbContext>();
        var dbB = scopeB.ServiceProvider.GetRequiredService<OrderDbContext>();
        var orderA = await dbA.Orders.SingleAsync(x => x.Id == id);
        var orderB = await dbB.Orders.SingleAsync(x => x.Id == id);

        orderA.Cancel("test");
        orderB.Confirm();
        await dbA.SaveChangesAsync();
        var act = () => dbB.SaveChangesAsync();

        await act.Should().ThrowAsync<DbUpdateConcurrencyException>();
        (await StatusOf(id)).Should().Be("Cancelled");
    }

    [Fact]
    public async Task PostOrder_WithEmailLongerThanTheColumn_ShouldReturn400()
    {
        var response = await _client.PostAsJsonAsync("/api/orders", new
        {
            customerName = "Alice",
            email = new string('a', 250) + "@example.com",
            totalPrice = 10m,
            sku = "TEST-PENDING",
            quantity = 1
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    private async Task<HttpResponseMessage> CreateOrderAsync()
    {
        var response = await _client.PostAsJsonAsync("/api/orders", new
        {
            customerName = "Alice",
            email = "alice@example.com",
            totalPrice = 10m,
            sku = "TEST-PENDING",
            quantity = 1
        });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return response;
    }

    private static async Task<Guid> IdOf(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

    private async Task<string?> StatusOf(Guid id) =>
        (await _client.GetFromJsonAsync<JsonElement>($"/api/orders/{id}")).GetProperty("status").GetString();

    private async Task ConfirmAsync(Guid id)
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ISender>().Send(new ConfirmOrderCommand(id));
    }
}
