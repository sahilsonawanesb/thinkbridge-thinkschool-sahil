using OrdersApi.Models;

namespace OrdersApi.Services.Promotions;

public class AmountPromotionStrategy : IPromotionStrategy
{
    public string Type => "AMOUNT";

    public PromotionResult Apply(Promotion promotion, decimal subtotal)
    {
        return new PromotionResult(
            Discount: promotion.Value,
            FreeShipping: false);
    }
}
