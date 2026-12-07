namespace OrdersApi.Models;

public class Product
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Sku { get; set; } = string.Empty;

    public decimal Price { get; set; }

    public int Stock { get; set; }

    public decimal Weight { get; set; }

    public bool IsActive { get; set; } = true;

    public bool LowStock { get; set; }

    public DateTime? LastSold { get; set; }

    public ICollection<OrderItem> OrderItems { get; set; } =
        new List<OrderItem>();
}