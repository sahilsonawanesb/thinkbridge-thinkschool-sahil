using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrdersApi.Data;
using OrdersApi.DTOs;
using Xunit;

namespace OrdersApi.Tests.IntegrationTests;

public class OrderControllerIntegrationTests
{
    [Fact]
    public async Task PostOrder_FreeShippingPromo_SavesOrderWithZeroShipping()
    {
        // Arrange
        using var factory = new OrdersApiFactory();
        using var client = factory.CreateClient();

        var request = new
        {
            customerId = 1,
            items = new[]
            {
                new { productId = 1, quantity = 2 },   // Laptop: 2 x 1000, weight 10
                new { productId = 2, quantity = 1 }    // Keyboard: 1 x 50, weight 1
            },
            notes = "Integration test order",
            promoCode = "FREESHIP",
            paymentMethod = "Card",
            shippingAddress = "123 Main Street, California",
            isPriority = false,
            isTaxExempt = false,
            subscribeToOffers = false
        };

        // Act: the exact route existing clients call.
        var response = await client.PostAsJsonAsync("/api/orders", request);

        // Assert 1: the route still exists and creates the order.
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        // Assert 2: check what was really SAVED, not just what the response says.
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OrdersDbContext>();
            var savedOrder = await db.Orders.SingleAsync();

            Assert.Equal(2050m, savedOrder.Subtotal);
            Assert.Equal(0m, savedOrder.Shipping);   // FREESHIP must not be overwritten
        }

        // Assert 3: the typed response of the refactor.
        var result = await response.Content.ReadFromJsonAsync<CreateOrderResponse>();

        Assert.NotNull(result);
        Assert.True(result.OrderId > 0);
        Assert.Equal("Test Customer", result.CustomerName);
        Assert.Equal(0m, result.Shipping);
        Assert.Equal("PendingAuthorization", result.PaymentStatus);
    }
}