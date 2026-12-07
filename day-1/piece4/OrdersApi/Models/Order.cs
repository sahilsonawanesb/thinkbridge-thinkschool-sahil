namespace OrdersApi.Models;

public class Order
{
    public int Id { get; set; }

    public int CustomerId { get; set; }

    public Customer? Customer { get; set; }

    public string CustomerName { get; set; } = string.Empty;

    public DateTime OrderDate { get; set; }

    public string Status { get; set; } = "Pending";

    public string? Notes { get; set; }

    public string Currency { get; set; } = "USD";

    public ICollection<OrderItem> Items { get; set; } =
        new List<OrderItem>();

    public decimal Subtotal { get; set; }

    public decimal Discount { get; set; }

    public decimal Tax { get; set; }

    public decimal Shipping { get; set; }

    public decimal Total { get; set; }

    public bool IsPriority { get; set; }

    public bool NeedsReview { get; set; }

    public string? PaymentReference { get; set; }

    public string PaymentStatus { get; set; } = string.Empty;

    public string ShippingAddress { get; set; } = string.Empty;

    public string ItemSummary { get; set; } = string.Empty;
}