using OrdersApi.DTOs;
using OrdersApi.Models;
using OrdersApi.Repositories;
using OrdersApi.Services.Promotions;

namespace OrdersApi.Services;

public class OrderService : IOrderService
{
    private readonly IOrderRepository _repository;
    private readonly IReadOnlyDictionary<string, IPromotionStrategy> _promotionStrategies;
    private readonly ILogger<OrderService> _logger;

    public OrderService(
        IOrderRepository repository,
        IEnumerable<IPromotionStrategy> promotionStrategies,
        ILogger<OrderService> logger)
    {
        _repository = repository;
        _promotionStrategies = promotionStrategies.ToDictionary(
            strategy => strategy.Type,
            StringComparer.OrdinalIgnoreCase);
        _logger = logger;
    }

    public async Task<OrderServiceResult> CreateOrderAsync(
        CreateOrderRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        // 1. Validate the request.
        if (request.Items is null || request.Items.Count == 0)
        {
            return OrderServiceResult.Failed(
                "An order must contain at least one item.",
                OrderFailureType.Validation);
        }

        if (request.Items.Any(item => item is null))
        {
            return OrderServiceResult.Failed(
                "Order items cannot be null.",
                OrderFailureType.Validation);
        }

        if (request.Items.Any(item =>
                item.ProductId <= 0 ||
                item.Quantity <= 0 ||
                item.Quantity > 100))
        {
            return OrderServiceResult.Failed(
                "Each product quantity must be between 1 and 100.",
                OrderFailureType.Validation);
        }

        // 2. Combine duplicate product IDs before checking stock.
        var requestedQuantities = request.Items
            .GroupBy(item => item.ProductId)
            .ToDictionary(
                group => group.Key,
                group => group.Sum(item => item.Quantity));

        if (requestedQuantities.Values.Any(quantity => quantity > 100))
        {
            return OrderServiceResult.Failed(
                "The total quantity of a product cannot exceed 100.",
                OrderFailureType.Validation);
        }

        // 3. Find the customer.
        var customer = await _repository.GetCustomerByIdAsync(
            request.CustomerId,
            cancellationToken);

        if (customer is null)
        {
            return OrderServiceResult.Failed(
                "Customer not found.",
                OrderFailureType.NotFound);
        }

        if (customer.IsBlocked)
        {
            return OrderServiceResult.Failed(
                "This customer cannot place orders.",
                OrderFailureType.Validation);
        }

        // 4. Fetch all requested products in one database query.
        var productIds = requestedQuantities.Keys.ToList();

        var products = await _repository.GetProductsByIdsAsync(
            productIds,
            cancellationToken);

        var productsById = products.ToDictionary(product => product.Id);

        // 5. Validate products and stock before changing anything.
        foreach (var requestedItem in requestedQuantities)
        {
            if (!productsById.TryGetValue(
                    requestedItem.Key,
                    out var product))
            {
                return OrderServiceResult.Failed(
                    $"Product {requestedItem.Key} was not found.",
                    OrderFailureType.NotFound);
            }

            if (!product.IsActive)
            {
                return OrderServiceResult.Failed(
                    $"{product.Name} is currently unavailable.",
                    OrderFailureType.Validation);
            }

            if (product.Stock < requestedItem.Value)
            {
                return OrderServiceResult.Failed(
                    $"Insufficient stock for {product.Name}.",
                    OrderFailureType.Conflict);
            }
        }

        // 6. Calculate subtotal and create order items.
        decimal subtotal = 0;
        decimal totalWeight = 0;

        var orderItems = new List<OrderItem>();
        var itemNames = new List<string>();

        foreach (var requestedItem in requestedQuantities)
        {
            var product = productsById[requestedItem.Key];
            var quantity = requestedItem.Value;

            var lineTotal = product.Price * quantity;
            var itemWeight = product.Weight * quantity;

            subtotal += lineTotal;
            totalWeight += itemWeight;

            orderItems.Add(new OrderItem
            {
                ProductId = product.Id,
                ProductName = product.Name,
                Sku = product.Sku,
                Quantity = quantity,
                UnitPrice = product.Price,
                LineTotal = lineTotal,
                Weight = itemWeight
            });

            itemNames.Add($"{product.Name} x {quantity}");
        }

        // 7. Calculate customer discount.
        decimal customerDiscountPercentage = 0;

        if (customer.IsVip)
        {
            customerDiscountPercentage += 10;
        }

        if (customer.TotalSpent > 1000)
        {
            customerDiscountPercentage += 5;
        }

        if (customer.TotalSpent > 5000)
        {
            customerDiscountPercentage += 5;
        }

        var customerDiscount =
            subtotal * customerDiscountPercentage / 100;

        // 8. Apply promotion, if provided.
        decimal promotionDiscount = 0;
        bool freeShipping = false;

        if (!string.IsNullOrWhiteSpace(request.PromoCode))
        {
            var promotion =
                await _repository.GetActivePromotionByCodeAsync(
                    request.PromoCode.Trim(),
                    cancellationToken);

            if (promotion is null ||
                promotion.ExpiryDate < DateTime.UtcNow)
            {
                return OrderServiceResult.Failed(
                    "The promotion code is invalid or expired.",
                    OrderFailureType.Validation);
            }

            if (subtotal < promotion.MinimumAmount)
            {
                return OrderServiceResult.Failed(
                    "The minimum order amount for this promotion has not been met.",
                    OrderFailureType.Validation);
            }

            if (promotion.Value < 0)
            {
                return OrderServiceResult.Failed(
                    "The promotion configuration is invalid.",
                    OrderFailureType.Validation);
            }

            if (!_promotionStrategies.TryGetValue(
                    promotion.Type,
                    out var promotionStrategy))
            {
                return OrderServiceResult.Failed(
                    "Unsupported promotion type.",
                    OrderFailureType.Validation);
            }

            var promotionResult =
                promotionStrategy.Apply(promotion, subtotal);

            if (promotionResult.Error is not null)
            {
                return OrderServiceResult.Failed(
                    promotionResult.Error,
                    OrderFailureType.Validation);
            }

            promotionDiscount = promotionResult.Discount;
            freeShipping = promotionResult.FreeShipping;
        }

        // Never allow discounts to exceed the subtotal.
        var totalDiscount = Math.Min(
            subtotal,
            customerDiscount + promotionDiscount);

        // 9. Calculate shipping.
        decimal shipping = 0;

        if (!freeShipping)
        {
            if (totalWeight > 50)
            {
                shipping = 24.99m;
            }
            else if (totalWeight > 20)
            {
                shipping = 14.99m;
            }
            else if (totalWeight > 0)
            {
                shipping = 8.99m;
            }

            if (request.IsPriority)
            {
                shipping += 12;
            }
        }

        // 10. Calculate tax.
        decimal taxRate = customer.State.ToUpperInvariant() switch
        {
            "CA" => 0.0825m,
            "NY" => 0.08m,
            "TX" => 0.0625m,
            _ => 0.05m
        };

        var taxableAmount = Math.Max(0, subtotal - totalDiscount);

        var tax = request.IsTaxExempt
            ? 0
            : taxableAmount * taxRate;

        var total = Math.Max(
            0,
            subtotal - totalDiscount + tax + shipping);

        // 11. Apply business rules.
        if (!customer.IsVip && total > 10000)
        {
            return OrderServiceResult.Failed(
                "Orders above $10,000 require VIP membership.",
                OrderFailureType.Validation);
        }

        // 12. Validate shipping address safely.
        var shippingAddress = !string.IsNullOrWhiteSpace(
            request.ShippingAddress)
                ? request.ShippingAddress.Trim()
                : customer.Address?.Trim();

        if (string.IsNullOrWhiteSpace(shippingAddress) ||
            shippingAddress.Length < 8)
        {
            return OrderServiceResult.Failed(
                "A valid shipping address is required.",
                OrderFailureType.Validation);
        }

        // 13. Validate payment method.
        string paymentStatus;

        if (request.PaymentMethod.Equals(
                "Card",
                StringComparison.OrdinalIgnoreCase))
        {
            // A real payment gateway must authorize the payment.
            paymentStatus = "PendingAuthorization";
        }
        else if (request.PaymentMethod.Equals(
                     "Invoice",
                     StringComparison.OrdinalIgnoreCase))
        {
            if (!customer.AllowInvoice || total > 2000)
            {
                return OrderServiceResult.Failed(
                    "Invoice payment is not available for this order.",
                    OrderFailureType.Validation);
            }

            paymentStatus = "AwaitingInvoice";
        }
        else if (request.PaymentMethod.Equals(
                     "Cash",
                     StringComparison.OrdinalIgnoreCase))
        {
            paymentStatus = "DueOnDelivery";
        }
        else
        {
            return OrderServiceResult.Failed(
                "Unsupported payment method.",
                OrderFailureType.Validation);
        }

        // 14. Create the order.
        var order = new Order
        {
            CustomerId = customer.Id,
            CustomerName = customer.Name,
            OrderDate = DateTime.UtcNow,
            Status = "Pending",
            Notes = request.Notes,
            Currency = "USD",
            Items = orderItems,
            Subtotal = subtotal,
            Discount = totalDiscount,
            Tax = tax,
            Shipping = shipping,
            Total = total,
            IsPriority = request.IsPriority,
            NeedsReview = total > 5000,
            PaymentStatus = paymentStatus,
            ShippingAddress = shippingAddress,
            ItemSummary = string.Join(", ", itemNames)
        };

        // 15. Update product stock.
        foreach (var requestedItem in requestedQuantities)
        {
            var product = productsById[requestedItem.Key];

            product.Stock -= requestedItem.Value;
            product.LowStock = product.Stock < 5;
            product.LastSold = DateTime.UtcNow;

            if (product.Stock == 0)
            {
                product.IsActive = false;
            }
        }

        // 16. Update customer information.
        customer.TotalSpent += total;
        customer.OrderCount = Math.Max(0, customer.OrderCount) + 1;
        customer.LastOrderDate = DateTime.UtcNow;

        if (request.SubscribeToOffers)
        {
            customer.MarketingOptIn = true;
        }

        // 17. Save everything asynchronously.
        await _repository.AddOrderAsync(order, cancellationToken);

        await _repository.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Order {OrderId} created for customer {CustomerId}.",
            order.Id,
            customer.Id);

        return OrderServiceResult.Successful(order);
    }
}