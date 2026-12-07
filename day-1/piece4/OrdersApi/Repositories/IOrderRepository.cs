using OrdersApi.Models;

namespace OrdersApi.Repositories;

public interface IOrderRepository
{
    Task<Customer?> GetCustomerByIdAsync(
        int customerId,
        CancellationToken cancellationToken);

    Task<List<Product>> GetProductsByIdsAsync(
        List<int> productIds,
        CancellationToken cancellationToken);

    Task<Promotion?> GetActivePromotionByCodeAsync(
        string code,
        CancellationToken cancellationToken);

    Task AddOrderAsync(
        Order order,
        CancellationToken cancellationToken);

    Task SaveChangesAsync(
        CancellationToken cancellationToken);
}