using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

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

public sealed class OrdersDbContext : DbContext
{
    public OrdersDbContext(DbContextOptions<OrdersDbContext> options) : base(options) { }
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<Promotion> Promotions => Set<Promotion>();
}

public sealed class CreateOrderRequest
{
    public int CustomerId { get; set; }
    public List<CreateOrderItemRequest> Items { get; set; } = new();
    public string? Notes { get; set; } public string? PromoCode { get; set; } public string? PaymentMethod { get; set; }
    public string? ShippingAddress { get; set; } public bool IsPriority { get; set; } public bool IsTaxExempt { get; set; }
    public bool SubscribeToOffers { get; set; }
}

public sealed class CreateOrderItemRequest { public int ProductId { get; set; } public int Quantity { get; set; } }

public sealed class Customer
{
    public int Id { get; set; } [MaxLength(200)] public string Name { get; set; } = "";
    [MaxLength(200)] public string Email { get; set; } = ""; public string State { get; set; } = "";
    public string Address { get; set; } = ""; public bool IsVip { get; set; } public bool IsBlocked { get; set; }
    public bool AllowInvoice { get; set; } public bool MarketingOptIn { get; set; }
    public decimal TotalSpent { get; set; } public int OrderCount { get; set; } public DateTime? LastOrderDate { get; set; }
}

public sealed class Product
{
    public int Id { get; set; } public string Name { get; set; } = ""; public string Sku { get; set; } = "";
    public decimal Price { get; set; } public int Stock { get; set; } public decimal Weight { get; set; }
    public bool IsActive { get; set; } = true; public bool LowStock { get; set; } public DateTime? LastSold { get; set; }
}

public sealed class Order
{
    public int Id { get; set; } public int CustomerId { get; set; } public string CustomerName { get; set; } = "";
    public DateTime OrderDate { get; set; } public string Status { get; set; } = ""; public string? Notes { get; set; }
    public string Currency { get; set; } = ""; public List<OrderItem> Items { get; set; } = new();
    public decimal Subtotal { get; set; } public decimal Discount { get; set; } public decimal Tax { get; set; }
    public decimal Shipping { get; set; } public decimal Total { get; set; } public bool IsPriority { get; set; }
    public bool NeedsReview { get; set; } public string PaymentReference { get; set; } = "";
    public string PaymentStatus { get; set; } = ""; public string ShippingAddress { get; set; } = "";
    public string ItemSummary { get; set; } = "";
}

public sealed class OrderItem
{
    public int Id { get; set; } public int OrderId { get; set; } public int ProductId { get; set; }
    public string ProductName { get; set; } = ""; public string Sku { get; set; } = ""; public int Quantity { get; set; }
    public decimal UnitPrice { get; set; } public decimal LineTotal { get; set; }
    public decimal Discount { get; set; } public decimal Weight { get; set; }
}

public sealed class Promotion
{
    public int Id { get; set; } public string Code { get; set; } = ""; public string Type { get; set; } = "";
    public decimal Value { get; set; } public decimal MinimumAmount { get; set; }
    public DateTime ExpiryDate { get; set; } public bool IsActive { get; set; }
}
