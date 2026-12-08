using OrdersApi.Models;

namespace OrdersApi.Services.Promotions;

/// <summary>
/// Calculates the type-specific effect of a promotion.
/// Shared validation (expiry, minimum amount, negative value)
/// is handled by OrderService before a strategy is called.
/// Implementations must be stateless.
/// </summary>
public interface IPromotionStrategy
{
    /// <summary>
    /// The promotion type this strategy handles, e.g. "PERCENT".
    /// Matched case-insensitively against Promotion.Type.
    /// </summary>
    string Type { get; }

    PromotionResult Apply(Promotion promotion, decimal subtotal);
}

public record PromotionResult(
    decimal Discount,
    bool FreeShipping,
    string? Error = null)
{
    public static PromotionResult Fail(string error) =>
        new(0, false, error);
}
