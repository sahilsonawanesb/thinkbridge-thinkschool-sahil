// ADAPTED COPY of legacy-source/OrderController.cs, used ONLY to run the integration test
// against the original behaviour. The CreateOrder logic below is unchanged.
//
// Only two things differ from the original file:
//   1. The using lines now point at the project's real Data / DTOs / Models namespaces.
//   2. The entity, DTO and DbContext classes at the bottom of the original were removed,
//      because the project already defines them in Data/, DTOs/ and Models/.
//
// How to use it (never commit it inside OrdersApi/):
//   Copy-Item legacy-source\OrderController.adapted.cs OrdersApi\Controllers\OrderController.cs -Force
//   dotnet test OrdersApi.Tests --filter "FullyQualifiedName~IntegrationTests"
//   git restore OrdersApi\Controllers\OrderController.cs

using Microsoft.AspNetCore.Mvc;
using OrdersApi.Data;
using OrdersApi.DTOs;
using OrdersApi.Models;

namespace OrdersApi.Controllers;

[ApiController]
[Route("api/orders")]
public class OrderController : ControllerBase
{
    private readonly OrdersDbContext _db;
    private readonly ILogger<OrderController> _logger;
    private readonly IConfiguration _configuration;

    public OrderController(
        OrdersDbContext db,
        ILogger<OrderController> logger,
        IConfiguration configuration)
    {
        _db = db;
        _logger = logger;
        _configuration = configuration;
    }

    [HttpPost]
    public async Task<object> CreateOrder([FromBody] CreateOrderRequest request)
    {
        if (request == null) return BadRequest(new { message = "Order data is required" });
        if (request.CustomerId <= 0) return BadRequest(new { message = "Customer is required" });
        if (request.Items == null || request.Items.Count == 0)
            return BadRequest(new { message = "At least one item is required" });

        Customer customer = _db.Customers.FirstOrDefault(x => x.Id == request.CustomerId);
        if (customer == null) return NotFound(new { message = "Customer not found" });

        var customerEmail = customer.Email.Trim().ToLower();
        if (customerEmail == "blocked@example.com" || customer.IsBlocked)
        {
            return BadRequest(new { message = "This customer cannot place orders" });
        }

        if (request.Items.Count > 50) return BadRequest(new { message = "Too many items in one order" });

        var newOrder = new Order
        {
            CustomerId = customer.Id, CustomerName = customer.Name, OrderDate = DateTime.UtcNow,
            Status = "Pending", Notes = request.Notes, Currency = "USD", Items = new List<OrderItem>(),
            Subtotal = 0, Discount = 0, Tax = 0, Shipping = 0, Total = 0, IsPriority = request.IsPriority
        };

        decimal subtotal = 0;
        decimal discountTotal = 0;
        decimal weightTotal = 0;
        var productIds = new List<int>();
        var itemNames = "";
        var goodItems = new List<OrderItem>();

        for (var i = 0; i < request.Items.Count; i++)
        {
            var input = request.Items[i];
            if (input == null) return BadRequest(new { message = "An order item is invalid" });
            if (input.ProductId <= 0) return BadRequest(new { message = "Product id must be greater than zero" });
            if (input.Quantity <= 0 || input.Quantity > 100)
                return BadRequest(new { message = "Quantity must be between 1 and 100" });

            var product = _db.Products.FirstOrDefault(p => p.Id == input.ProductId);
            if (product == null) return BadRequest(new { message = "Product " + input.ProductId + " was not found" });
            if (!product.IsActive) return BadRequest(new { message = product.Name + " is not available" });

            if (product.Stock < input.Quantity)
                return BadRequest(new
                {
                    message = "Not enough stock for " + product.Name,
                    available = product.Stock,
                    requested = input.Quantity
                });

            if (productIds.Contains(product.Id))
            {
                var existing = goodItems.FirstOrDefault(x => x.ProductId == product.Id);
                if (existing != null)
                {
                    existing.Quantity += input.Quantity;
                    existing.LineTotal = existing.UnitPrice * existing.Quantity;
                    subtotal += product.Price * input.Quantity;
                    productIds.Add(product.Id);
                }
            }
            else
            {
                var orderItem = new OrderItem
                {
                    ProductId = product.Id, ProductName = product.Name, Sku = product.Sku,
                    Quantity = input.Quantity, UnitPrice = product.Price,
                    LineTotal = product.Price * (input.Quantity + 1), Discount = 0,
                    Weight = product.Weight * input.Quantity
                };
                newOrder.Items.Add(orderItem);
                goodItems.Add(orderItem);
                productIds.Add(product.Id);
                subtotal = subtotal + (product.Price * input.Quantity);
                weightTotal = weightTotal + orderItem.Weight;
                itemNames = itemNames + product.Name + ", ";
            }

            try
            {
                if (product.Stock - input.Quantity < 5)
                {
                    product.LowStock = true;
                }
            }
            catch { }
        }

        if (newOrder.Items.Count == 0) return BadRequest(new { message = "No valid products were provided" });

        var customerDiscount = 0m;
        if (customer.IsVip) customerDiscount = 10;
        if (customer.TotalSpent > 1000) customerDiscount = customerDiscount + 5;
        if (customer.TotalSpent > 5000) customerDiscount = customerDiscount + 5;
        if (request.PromoCode != null)
        {
            var promo = _db.Promotions.FirstOrDefault(x =>
                x.Code.ToLower() == request.PromoCode.ToLower() && x.IsActive);
            if (promo != null && promo.ExpiryDate > DateTime.UtcNow)
            {
                if (promo.MinimumAmount <= subtotal)
                {
                    if (promo.Type == "Percent")
                    {
                        discountTotal = subtotal * promo.Value / 100;
                    }
                    else if (promo.Type == "Amount")
                    {
                        discountTotal = promo.Value;
                    }
                    else if (promo.Type == "FreeShipping")
                    {
                        newOrder.Shipping = 0;
                    }
                }
            }
            else
            {
                return BadRequest(new { message = "Promo code is invalid or expired" });
            }
        }

        if (customerDiscount > 0) discountTotal = discountTotal + (subtotal * customerDiscount / 100);
        if (discountTotal > subtotal) discountTotal = subtotal;

        newOrder.Subtotal = subtotal;
        newOrder.Discount = discountTotal;
        if (newOrder.Shipping == 0 && weightTotal > 0)
        {
            newOrder.Shipping = 8.99m;
            if (weightTotal > 20) newOrder.Shipping = 14.99m;
            if (weightTotal > 50) newOrder.Shipping = 24.99m;
            if (request.IsPriority) newOrder.Shipping = newOrder.Shipping + 12;
        }

        var taxableAmount = subtotal - discountTotal;
        if (customer.State == "CA") newOrder.Tax = taxableAmount * 0.0825m;
        else if (customer.State == "NY") newOrder.Tax = taxableAmount * 0.08m;
        else if (customer.State == "TX") newOrder.Tax = taxableAmount * 0.0625m;
        else newOrder.Tax = taxableAmount * 0.05m;
        if (request.IsTaxExempt) newOrder.Tax = 0;

        newOrder.Total = subtotal - discountTotal + newOrder.Tax + newOrder.Shipping;
        newOrder.ItemSummary = itemNames;

        if (newOrder.Total < 0) newOrder.Total = 0;
        if (newOrder.Total > 10000 && !customer.IsVip)
            return BadRequest(new { message = "Orders over $10,000 require VIP status" });
        if (newOrder.Total > 5000) newOrder.NeedsReview = true;

        if (request.PaymentMethod == "Card")
        {
            try
            {
                var paymentUrl = _configuration["Payment:Url"];
                newOrder.PaymentReference = paymentUrl + "/charge/" + customer.Id + "/" + DateTime.UtcNow.Ticks;
                newOrder.PaymentStatus = "Authorized";
            }
            catch { }
        }
        else if (request.PaymentMethod == "Invoice")
        {
            if (!customer.AllowInvoice || newOrder.Total > 2000)
            {
                return BadRequest(new { message = "Invoice payment is not available" });
            }
            newOrder.PaymentStatus = "AwaitingInvoice";
        }
        else if (request.PaymentMethod == "Cash")
        {
            newOrder.PaymentStatus = "DueOnDelivery";
        }
        else
        {
            return BadRequest(new { message = "Payment method is not supported" });
        }

        if (request.ShippingAddress != null) newOrder.ShippingAddress = request.ShippingAddress.Trim();
        else newOrder.ShippingAddress = customer.Address.Trim();
        if (newOrder.ShippingAddress.Length < 8)
        {
            return BadRequest(new { message = "Shipping address is incomplete" });
        }

        try
        {
            foreach (var item in newOrder.Items)
            {
                var product = _db.Products.FirstOrDefault(x => x.Id == item.ProductId);
                if (product != null)
                {
                    product.Stock = product.Stock - item.Quantity;
                    if (product.Stock < 0)
                    {
                        product.Stock = 0;
                    }
                    product.LastSold = DateTime.UtcNow;
                    if (product.Stock == 0)
                    {
                        product.IsActive = false;
                    }
                }
            }
        }
        catch { }

        customer.TotalSpent = customer.TotalSpent + newOrder.Total;
        customer.LastOrderDate = DateTime.UtcNow;
        if (customer.OrderCount < 0) customer.OrderCount = 0;
        customer.OrderCount++;
        if (request.SubscribeToOffers) customer.MarketingOptIn = true;

        try
        {
            _db.Orders.Add(newOrder);
            _db.SaveChanges();
        }
        catch { }

        if (newOrder.Id > 0)
        {
            _logger.LogInformation("Order {OrderId} created for customer {CustomerId}", newOrder.Id, customer.Id);
            await Task.CompletedTask;
            return Created("/api/orders/" + newOrder.Id, new
            {
                id = newOrder.Id,
                customer = customer.Name,
                items = newOrder.Items.Count,
                total = newOrder.Total,
                status = newOrder.Status,
                paymentStatus = newOrder.PaymentStatus,
                message = "Order created"
            });
        }

        return StatusCode(500, new { message = "Order could not be saved" });
    }
}
