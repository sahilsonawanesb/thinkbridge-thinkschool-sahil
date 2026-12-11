using Microsoft.Extensions.Logging.Abstractions;
using OrdersApi.DTOs;
using OrdersApi.Models;
using OrdersApi.Repositories;
using OrdersApi.Services;
using OrdersApi.Services.Promotions;
using Xunit;

namespace OrdersApi.Tests.UnitTests;

public class OrderServiceTests
{
    [Fact]
    public async Task CreateOrderAsync_ValidOrder_CalculatesCorrectTotal()
    {
        // Arrange
        var customer = CreateCustomer();

        var product = CreateProduct(
            id: 1,
            price: 100,
            stock: 10,
            weight: 1);

        var repository = new FakeOrderRepository(
            customer,
            new List<Product> { product });

        var service = CreateService(repository);

        var request = CreateRequest(
            new CreateOrderItemRequest
            {
                ProductId = 1,
                Quantity = 2
            });

        // Act
        var result = await service.CreateOrderAsync(
            request,
            CancellationToken.None);

        // Assert
        Assert.True(result.Success);
        Assert.NotNull(result.Order);

        Assert.Equal(200m, result.Order.Subtotal);
        Assert.Equal(200m, result.Order.Items.First().LineTotal);

        Assert.Equal(8.99m, result.Order.Shipping);
        Assert.Equal(16.5m, result.Order.Tax);
        Assert.Equal(225.49m, result.Order.Total);
    }

    [Fact]
    public async Task CreateOrderAsync_DuplicateProductsExceedStock_ReturnsConflict()
    {
        // Arrange
        var customer = CreateCustomer();

        var product = CreateProduct(
            id: 1,
            price: 100,
            stock: 5,
            weight: 1);

        var repository = new FakeOrderRepository(
            customer,
            new List<Product> { product });

        var service = CreateService(repository);

        var request = CreateRequest(
            new CreateOrderItemRequest
            {
                ProductId = 1,
                Quantity = 3
            },
            new CreateOrderItemRequest
            {
                ProductId = 1,
                Quantity = 3
            });

        // Act
        var result = await service.CreateOrderAsync(
            request,
            CancellationToken.None);

        // Assert
        Assert.False(result.Success);
        Assert.Equal(
            OrderFailureType.Conflict,
            result.FailureType);

        Assert.Equal(5, product.Stock);
        Assert.Null(repository.SavedOrder);
    }

    [Fact]
    public async Task CreateOrderAsync_FreeShippingPromotion_ShippingIsZero()
    {
        // Arrange
        var customer = CreateCustomer();

        var product = CreateProduct(
            id: 1,
            price: 100,
            stock: 10,
            weight: 1);

        var promotion = new Promotion
        {
            Id = 1,
            Code = "FREESHIP",
            Type = "FreeShipping",
            Value = 0,
            MinimumAmount = 0,
            ExpiryDate = DateTime.UtcNow.AddDays(30),
            IsActive = true
        };

        var repository = new FakeOrderRepository(
            customer,
            new List<Product> { product },
            promotion);

        var service = CreateService(repository);

        var request = CreateRequest(
            new CreateOrderItemRequest
            {
                ProductId = 1,
                Quantity = 1
            });

        request.PromoCode = "FREESHIP";

        // Act
        var result = await service.CreateOrderAsync(
            request,
            CancellationToken.None);

        // Assert
        Assert.True(result.Success);
        Assert.NotNull(result.Order);
        Assert.Equal(0m, result.Order.Shipping);
    }

    [Fact]
    public async Task CreateOrderAsync_UnsupportedPromotionType_ReturnsValidationError()
    {
        // Arrange
        var customer = CreateCustomer();

        var product = CreateProduct(
            id: 1,
            price: 100,
            stock: 10,
            weight: 1);

        var promotion = new Promotion
        {
            Id = 1,
            Code = "BOGO",
            Type = "BOGO",
            Value = 0,
            MinimumAmount = 0,
            ExpiryDate = DateTime.UtcNow.AddDays(30),
            IsActive = true
        };

        var repository = new FakeOrderRepository(
            customer,
            new List<Product> { product },
            promotion);

        var service = CreateService(repository);

        var request = CreateRequest(
            new CreateOrderItemRequest
            {
                ProductId = 1,
                Quantity = 1
            });

        request.PromoCode = "BOGO";

        // Act
        var result = await service.CreateOrderAsync(
            request,
            CancellationToken.None);

        // Assert
        Assert.False(result.Success);
        Assert.Equal(
            "Unsupported promotion type.",
            result.ErrorMessage);
        Assert.Equal(
            OrderFailureType.Validation,
            result.FailureType);
    }

    private static OrderService CreateService(
        IOrderRepository repository)
    {
        return new OrderService(
            repository,
            new IPromotionStrategy[]
            {
                new PercentPromotionStrategy(),
                new AmountPromotionStrategy(),
                new FreeShippingPromotionStrategy()
            },
            NullLogger<OrderService>.Instance);
    }

    private static Customer CreateCustomer()
    {
        return new Customer
        {
            Id = 1,
            Name = "Test Customer",
            Email = "customer@example.com",
            State = "CA",
            Address = "123 Main Street, California",
            IsVip = false,
            IsBlocked = false,
            AllowInvoice = true,
            TotalSpent = 0,
            OrderCount = 0
        };
    }

    private static Product CreateProduct(
        int id,
        decimal price,
        int stock,
        decimal weight)
    {
        return new Product
        {
            Id = id,
            Name = "Test Product",
            Sku = "TEST-001",
            Price = price,
            Stock = stock,
            Weight = weight,
            IsActive = true
        };
    }

    private static CreateOrderRequest CreateRequest(
        params CreateOrderItemRequest[] items)
    {
        return new CreateOrderRequest
        {
            CustomerId = 1,
            Items = items.ToList(),
            PaymentMethod = "Card",
            ShippingAddress = "123 Main Street, California"
        };
    }

    // Fake repository: keeps tests independent of a real database.
    private class FakeOrderRepository : IOrderRepository
    {
        private readonly Customer _customer;
        private readonly List<Product> _products;
        private readonly Promotion? _promotion;

        public Order? SavedOrder { get; private set; }

        public FakeOrderRepository(
            Customer customer,
            List<Product> products,
            Promotion? promotion = null)
        {
            _customer = customer;
            _products = products;
            _promotion = promotion;
        }

        public Task<Customer?> GetCustomerByIdAsync(
            int customerId,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(
                _customer.Id == customerId ? _customer : null);
        }

        public Task<List<Product>> GetProductsByIdsAsync(
            List<int> productIds,
            CancellationToken cancellationToken)
        {
            var products = _products
                .Where(product => productIds.Contains(product.Id))
                .ToList();

            return Task.FromResult(products);
        }

        public Task<Promotion?> GetActivePromotionByCodeAsync(
            string code,
            CancellationToken cancellationToken)
        {
            var promotion = _promotion is not null &&
                _promotion.Code.Equals(
                    code,
                    StringComparison.OrdinalIgnoreCase)
                    ? _promotion
                    : null;

            return Task.FromResult(promotion);
        }

        public Task AddOrderAsync(
            Order order,
            CancellationToken cancellationToken)
        {
            SavedOrder = order;
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(
            CancellationToken cancellationToken)
        {
            if (SavedOrder is not null)
            {
                SavedOrder.Id = 1;
            }

            return Task.CompletedTask;
        }
    }

    // Round 2 (Copilot): the three quantity tests below were generated by
    // GitHub Copilot from comments. Day 1 review fixes, made by hand:
    //  - ZeroQuantity had no [Fact], so xUnit never ran it (warning xUnit1013;
    //    11 + 1 integration = 12 tests ran instead of 13).
    //  - Assert.Contains("quantity") was replaced with the exact message,
    //    because "The total quantity of a product cannot exceed 100." would
    //    also have matched, so the tests could not tell the two rules apart.

    private const string QuantityRangeError =
        "Each product quantity must be between 1 and 100.";

    [Fact]
    public async Task CreateOrderAsync_NegativeQuantity_ReturnsValidationError()
    {
        // Arrange
        var customer = CreateCustomer();

        var product = CreateProduct(
            id: 1,
            price: 100,
            stock: 10,
            weight: 1);

        var repository = new FakeOrderRepository(
            customer,
            new List<Product> { product });

        var service = CreateService(repository);

        var request = CreateRequest(
            new CreateOrderItemRequest
            {
                ProductId = 1,
                Quantity = -2
            });

        // Act
        var result = await service.CreateOrderAsync(
            request,
            CancellationToken.None);

        // Assert
        Assert.False(result.Success);
        Assert.Equal(OrderFailureType.Validation, result.FailureType);
        Assert.Equal(QuantityRangeError, result.ErrorMessage);
        Assert.Null(repository.SavedOrder);
    }

    [Fact]
    public async Task CreateOrderAsync_ZeroQuantity_ReturnsValidationError()
    {
        // Arrange
        var customer = CreateCustomer();

        var product = CreateProduct(
            id: 1,
            price: 100,
            stock: 10,
            weight: 1);

        var repository = new FakeOrderRepository(
            customer,
            new List<Product> { product });

        var service = CreateService(repository);

        var request = CreateRequest(
            new CreateOrderItemRequest
            {
                ProductId = 1,
                Quantity = 0
            });

        // Act
        var result = await service.CreateOrderAsync(
            request,
            CancellationToken.None);

        // Assert
        Assert.False(result.Success);
        Assert.Equal(OrderFailureType.Validation, result.FailureType);
        Assert.Equal(QuantityRangeError, result.ErrorMessage);
        Assert.Null(repository.SavedOrder);
    }

    [Fact]
    public async Task CreateOrderAsync_QuantityGreaterThan100_ReturnsValidationError()
    {
        // Arrange
        var customer = CreateCustomer();

        // Stock 200 so the order cannot fail on stock instead of quantity.
        var product = CreateProduct(
            id: 1,
            price: 100,
            stock: 200,
            weight: 1);

        var repository = new FakeOrderRepository(
            customer,
            new List<Product> { product });

        var service = CreateService(repository);

        var request = CreateRequest(
            new CreateOrderItemRequest
            {
                ProductId = 1,
                Quantity = 101
            });

        // Act
        var result = await service.CreateOrderAsync(
            request,
            CancellationToken.None);

        // Assert
        Assert.False(result.Success);
        Assert.Equal(OrderFailureType.Validation, result.FailureType);
        Assert.Equal(QuantityRangeError, result.ErrorMessage);
        Assert.Null(repository.SavedOrder);
    }
}
