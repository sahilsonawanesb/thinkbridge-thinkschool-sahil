using Microsoft.AspNetCore.Mvc;
using OrdersApi.DTOs;
using OrdersApi.Services;

namespace OrdersApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class OrderController : ControllerBase
{
    private readonly IOrderService _orderService;

    public OrderController(IOrderService orderService)
    {
        _orderService = orderService;
    }

    [HttpPost]
    public async Task<ActionResult<CreateOrderResponse>> CreateOrder(
        [FromBody] CreateOrderRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _orderService.CreateOrderAsync(
            request,
            cancellationToken);

        if (!result.Success)
        {
            return result.FailureType switch
            {
                OrderFailureType.NotFound =>
                    NotFound(new ProblemDetails
                    {
                        Title = "Resource not found",
                        Detail = result.ErrorMessage,
                        Status = StatusCodes.Status404NotFound
                    }),

                OrderFailureType.Conflict =>
                    Conflict(new ProblemDetails
                    {
                        Title = "Order conflict",
                        Detail = result.ErrorMessage,
                        Status = StatusCodes.Status409Conflict
                    }),

                _ =>
                    BadRequest(new ProblemDetails
                    {
                        Title = "Invalid order",
                        Detail = result.ErrorMessage,
                        Status = StatusCodes.Status400BadRequest
                    })
            };
        }

        var order = result.Order!;

        var response = new CreateOrderResponse
        {
            OrderId = order.Id,
            CustomerName = order.CustomerName,
            Status = order.Status,
            Subtotal = order.Subtotal,
            Discount = order.Discount,
            Tax = order.Tax,
            Shipping = order.Shipping,
            Total = order.Total,
            PaymentStatus = order.PaymentStatus,
            ItemSummary = order.ItemSummary
        };

        return StatusCode(
            StatusCodes.Status201Created,
            response);
    }
}