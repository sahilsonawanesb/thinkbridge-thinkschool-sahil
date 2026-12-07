namespace OrdersApi.Models;

public class Promotion
{
    public int Id { get; set; }

    public string Code { get; set; } = string.Empty;

    public string Type { get; set; } = string.Empty;

    public decimal Value { get; set; }

    public decimal MinimumAmount { get; set; }

    public DateTime ExpiryDate { get; set; }

    public bool IsActive { get; set; }
}