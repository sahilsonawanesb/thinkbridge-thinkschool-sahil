using System.ComponentModel.DataAnnotations;

namespace OrdersApi.Models;

public class Customer
{
    public int Id { get; set; }

    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(200)]
    public string? Email { get; set; }

    public string State { get; set; } = string.Empty;

    public string? Address { get; set; }

    public bool IsVip { get; set; }

    public bool IsBlocked { get; set; }

    public bool AllowInvoice { get; set; }

    public bool MarketingOptIn { get; set; }

    public decimal TotalSpent { get; set; }

    public int OrderCount { get; set; }

    public DateTime? LastOrderDate { get; set; }

    public ICollection<Order> Orders { get; set; } = new List<Order>();
}