using OrdersApi.DTOs;

namespace OrdersApi.Services;

public interface IOrderService
{
    Task<OrderServiceResult> CreateOrderAsync(
        CreateOrderRequest request,
        CancellationToken cancellationToken);
}