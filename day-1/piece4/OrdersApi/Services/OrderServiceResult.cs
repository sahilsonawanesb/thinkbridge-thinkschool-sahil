using OrdersApi.Models;

namespace OrdersApi.Services;

public enum OrderFailureType
{
    None,
    Validation,
    NotFound,
    Conflict
}

public class OrderServiceResult
{
    public bool Success { get; private set; }

    public Order? Order { get; private set; }

    public string? ErrorMessage { get; private set; }

    public OrderFailureType FailureType { get; private set; }

    public static OrderServiceResult Successful(Order order)
    {
        return new OrderServiceResult
        {
            Success = true,
            Order = order,
            FailureType = OrderFailureType.None
        };
    }

    public static OrderServiceResult Failed(
        string message,
        OrderFailureType failureType)
    {
        return new OrderServiceResult
        {
            Success = false,
            ErrorMessage = message,
            FailureType = failureType
        };
    }
}