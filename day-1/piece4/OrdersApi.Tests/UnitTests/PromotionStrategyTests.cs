using OrdersApi.Models;
using OrdersApi.Services.Promotions;
using Xunit;

namespace OrdersApi.Tests.UnitTests;

public class PromotionStrategyTests
{
    [Fact]
    public void Percent_ValidValue_ReturnsPercentageOfSubtotal()
    {
        var strategy = new PercentPromotionStrategy();

        var result = strategy.Apply(CreatePromotion("PERCENT", 10), 200m);

        Assert.Null(result.Error);
        Assert.Equal(20m, result.Discount);
        Assert.False(result.FreeShipping);
    }

    [Fact]
    public void Percent_ExactlyOneHundred_IsAllowed()
    {
        var strategy = new PercentPromotionStrategy();

        var result = strategy.Apply(CreatePromotion("PERCENT", 100), 200m);

        Assert.Null(result.Error);
        Assert.Equal(200m, result.Discount);
    }

    [Fact]
    public void Percent_AboveOneHundred_ReturnsError()
    {
        var strategy = new PercentPromotionStrategy();

        var result = strategy.Apply(CreatePromotion("PERCENT", 101), 200m);

        Assert.Equal("The promotion percentage is invalid.", result.Error);
        Assert.Equal(0m, result.Discount);
        Assert.False(result.FreeShipping);
    }

    [Fact]
    public void Amount_ReturnsFixedValueRegardlessOfSubtotal()
    {
        var strategy = new AmountPromotionStrategy();

        // The cap at the subtotal is applied by OrderService, not the strategy.
        var result = strategy.Apply(CreatePromotion("AMOUNT", 500), 200m);

        Assert.Null(result.Error);
        Assert.Equal(500m, result.Discount);
        Assert.False(result.FreeShipping);
    }

    [Fact]
    public void FreeShipping_SetsFlagWithNoDiscount()
    {
        var strategy = new FreeShippingPromotionStrategy();

        var result = strategy.Apply(CreatePromotion("FREESHIPPING", 0), 200m);

        Assert.Null(result.Error);
        Assert.Equal(0m, result.Discount);
        Assert.True(result.FreeShipping);
    }

    private static Promotion CreatePromotion(string type, decimal value)
    {
        return new Promotion
        {
            Id = 1,
            Code = "TEST",
            Type = type,
            Value = value,
            MinimumAmount = 0,
            ExpiryDate = DateTime.UtcNow.AddDays(1),
            IsActive = true
        };
    }
}
