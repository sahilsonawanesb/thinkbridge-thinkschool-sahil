using OrdersApi.Models;

namespace OrdersApi.Services.Promotions;

public class FreeShippingPromotionStrategy : IPromotionStrategy
{
    public string Type => "FREESHIPPING";

    public PromotionResult Apply(Promotion promotion, decimal subtotal)
    {
        return new PromotionResult(
            Discount: 0,
            FreeShipping: true);
    }
}
