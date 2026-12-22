using Microsoft.EntityFrameworkCore;

namespace OrderFlow.InventoryService.API.Data;

/// <summary>Both methods write twice, so they must run inside a transaction. For consumers the outbox opens it.</summary>
public class StockStore
{
    private readonly InventoryDbContext _db;

    public StockStore(InventoryDbContext db)
    {
        _db = db;
    }

    /// <returns>Null when the stock was reserved, otherwise the reason it was not.</returns>
    public async Task<string?> ReserveAsync(Guid orderId, string sku, int quantity, CancellationToken cancellationToken)
    {
        if (await _db.Reservations.AnyAsync(x => x.OrderId == orderId, cancellationToken))
            return null;

        // Check and decrement in a single UPDATE. Reading the stock first and writing it back
        // would let two orders both see the last item.
        var updated = await _db.Products
            .Where(x => x.Sku == sku && x.Available >= quantity)
            .ExecuteUpdateAsync(x => x.SetProperty(p => p.Available, p => p.Available - quantity), cancellationToken);

        if (updated == 0)
        {
            var available = await _db.Products
                .Where(x => x.Sku == sku)
                .Select(x => (int?)x.Available)
                .FirstOrDefaultAsync(cancellationToken);

            return available switch
            {
                null => "This product does not exist.",
                0 => "Out of stock.",
                _ => $"Not enough stock: {quantity} ordered, {available} left."
            };
        }

        _db.Reservations.Add(new StockReservation { OrderId = orderId, Sku = sku, Quantity = quantity });
        await _db.SaveChangesAsync(cancellationToken);
        return null;
    }

    public async Task ReleaseAsync(Guid orderId, CancellationToken cancellationToken)
    {
        // Flipping the flag first makes a repeated release a no-op.
        var released = await _db.Reservations
            .Where(x => x.OrderId == orderId && !x.Released)
            .ExecuteUpdateAsync(x => x.SetProperty(r => r.Released, true), cancellationToken);
        if (released == 0)
            return;

        var reservation = await _db.Reservations.AsNoTracking()
            .SingleAsync(x => x.OrderId == orderId, cancellationToken);

        await _db.Products
            .Where(x => x.Sku == reservation.Sku)
            .ExecuteUpdateAsync(
                x => x.SetProperty(p => p.Available, p => p.Available + reservation.Quantity), cancellationToken);
    }
}
