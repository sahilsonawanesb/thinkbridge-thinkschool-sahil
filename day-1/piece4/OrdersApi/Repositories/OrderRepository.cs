using Microsoft.EntityFrameworkCore;
using OrdersApi.Data;
using OrdersApi.Models;

namespace OrdersApi.Repositories;

public class OrderRepository : IOrderRepository
{
    private readonly OrdersDbContext _db;

    public OrderRepository(OrdersDbContext db)
    {
        _db = db;
    }

    public async Task<Customer?> GetCustomerByIdAsync(
        int customerId,
        CancellationToken cancellationToken)
    {
        return await _db.Customers
            .FirstOrDefaultAsync(
                customer => customer.Id == customerId,
                cancellationToken);
    }

    public async Task<List<Product>> GetProductsByIdsAsync(
        List<int> productIds,
        CancellationToken cancellationToken)
    {
        return await _db.Products
            .Where(product => productIds.Contains(product.Id))
            .ToListAsync(cancellationToken);
    }

    public async Task<Promotion?> GetActivePromotionByCodeAsync(
        string code,
        CancellationToken cancellationToken)
    {
        return await _db.Promotions
            .FirstOrDefaultAsync(
                promotion =>
                    promotion.Code.ToLower() == code.ToLower()
                    && promotion.IsActive,
                cancellationToken);
    }

    public async Task AddOrderAsync(
        Order order,
        CancellationToken cancellationToken)
    {
        await _db.Orders.AddAsync(order, cancellationToken);
    }

    public async Task SaveChangesAsync(
        CancellationToken cancellationToken)
    {
        await _db.SaveChangesAsync(cancellationToken);
    }
}