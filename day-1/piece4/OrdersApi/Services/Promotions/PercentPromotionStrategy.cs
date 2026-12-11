using OrdersApi.Models;

namespace OrdersApi.Services.Promotions;

public class PercentPromotionStrategy : IPromotionStrategy
{
    public string Type => "PERCENT";

    public PromotionResult Apply(Promotion promotion, decimal subtotal)
    {
        if (promotion.Value > 100)
        {
            return PromotionResult.Fail(
                "The promotion percentage is invalid.");
        }

        return new PromotionResult(
            Discount: subtotal * promotion.Value / 100,
            FreeShipping: false);
    }
}
