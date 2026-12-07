using System.ComponentModel.DataAnnotations;

namespace OrdersApi.DTOs;

public class CreateOrderRequest
{
    [Range(1, int.MaxValue)]
    public int CustomerId { get; set; }

    [Required]
    [MinLength(1)]
    [MaxLength(50)]
    public List<CreateOrderItemRequest> Items { get; set; } = new();

    [MaxLength(500)]
    public string? Notes { get; set; }

    [MaxLength(50)]
    public string? PromoCode { get; set; }

    [Required]
    public string PaymentMethod { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? ShippingAddress { get; set; }

    public bool IsPriority { get; set; }

    public bool IsTaxExempt { get; set; }

    public bool SubscribeToOffers { get; set; }
}