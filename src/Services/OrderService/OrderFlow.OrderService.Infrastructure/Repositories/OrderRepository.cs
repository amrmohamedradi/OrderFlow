using Microsoft.EntityFrameworkCore;
using OrderFlow.OrderService.Domain.Entities;
using OrderFlow.OrderService.Infrastructure.Persistence;
using OrderFlow.OrderService.Application.Interfaces.Repositories;
using OrderFlow.OrderService.Application.Sagas;
namespace OrderFlow.OrderService.Infrastructure.Repositories;

public class OrderRepository : IOrderRepository
{
    private readonly OrderDbContext _context;

    public OrderRepository(OrderDbContext context)
    {
        _context = context;
    }

    public async Task AddAsync(Order order, CancellationToken cancellationToken = default)
    {
        await _context.Orders.AddAsync(order, cancellationToken);
    }

    public Task<Order?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _context.Orders.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    // No tracking: after a failed insert the context still holds the losing order.
    public Task<Order?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default) =>
        _context.Orders.AsNoTracking()
            .FirstOrDefaultAsync(x => x.IdempotencyKey == idempotencyKey, cancellationToken);

    public Task<string?> GetSagaStepAsync(Guid orderId, CancellationToken cancellationToken = default) =>
        _context.Set<OrderSagaState>()
            .Where(x => x.CorrelationId == orderId)
            .Select(x => (string?)x.CurrentState)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<(IReadOnlyList<Order> Items, int TotalCount)> GetPageAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var totalCount = await _context.Orders.CountAsync(cancellationToken);

        var items = await _context.Orders
            .AsNoTracking()
            .OrderByDescending(x => x.CreatedAt)
            .ThenBy(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }
}
