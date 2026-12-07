using System.Net;
using System.Net.Http.Json;
using OrdersApi.DTOs;
using Xunit;

namespace OrdersApi.Tests.IntegrationTests;

public class OrderControllerIntegrationTests
{
    [Fact]
    public async Task PostOrder_ValidRequest_ReturnsCreated()
    {
        // Arrange
        using var factory = new OrdersApiFactory();
        using var client = factory.CreateClient();

        var request = new
        {
            customerId = 1,
            items = new[]
            {
                new
                {
                    productId = 1,
                    quantity = 2
                },
                new
                {
                    productId = 2,
                    quantity = 1
                }
            },
            notes = "Integration test order",
            promoCode = "FREESHIP",
            paymentMethod = "Card",
            shippingAddress = "123 Main Street, California",
            isPriority = false,
            isTaxExempt = false,
            subscribeToOffers = false
        };

        // Act
        var response = await client.PostAsJsonAsync(
            "/api/Order",
            request);

        // Assert
        Assert.Equal(
            HttpStatusCode.Created,
            response.StatusCode);

        var result = await response.Content
            .ReadFromJsonAsync<CreateOrderResponse>();

        Assert.NotNull(result);
        Assert.True(result.OrderId > 0);
        Assert.Equal("Test Customer", result.CustomerName);
        Assert.Equal(2050m, result.Subtotal);
        Assert.Equal(0m, result.Shipping);
        Assert.Equal("PendingAuthorization", result.PaymentStatus);
    }
}