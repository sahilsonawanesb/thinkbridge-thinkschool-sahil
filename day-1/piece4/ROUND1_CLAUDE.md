# Round 1: Strategy-pattern refactor with Claude Code

**Date:** 2026-12-08
**Tool:** Claude Code (VS Code extension)
**Commit:** `f3cd636` Refactor promotion handling using Strategy Pattern
**Scope:** promotion handling in `OrdersApi/Services/OrderService.cs`

The prompts below are copied from the saved Claude Code session.

---

## 1. My first prompt: design only, no code

> I want to refactor the promotion handling logic inside `Services/OrderService.cs` using the Strategy Pattern.
> ...
> 4. Preserve all existing business rules, including minimum order amount, expiry date, invalid promotion handling, and discount limits.
> 5. Keep the implementation simple. Avoid unnecessary abstractions, factories, or excessive classes.
> 6. Do not refactor unrelated parts of OrderService.
> 7. Do not modify files yet.
>
> First explain your proposed design, list the files you would create or modify, and explain how OrderService will select the correct strategy. Wait for my approval before making changes.

**Why I asked this way:** I wanted to review the design before any code existed, and to stop Claude from adding a factory or a strategy resolver class that this small `switch` didn't need.

## 2. What Claude proposed

- An `IPromotionStrategy` interface (`Type`, `Apply(promotion, subtotal)`) and a small `PromotionResult` record, so a strategy can report a rule failure without throwing.
- Three stateless classes: `PercentPromotionStrategy`, `AmountPromotionStrategy` and `FreeShippingPromotionStrategy`.
- No factory class. `OrderService` receives `IEnumerable<IPromotionStrategy>` from dependency injection and builds a case-insensitive dictionary.
- The shared checks (missing or expired, minimum amount, `Value < 0`) and the `Math.Min` discount cap **stay in `OrderService`**.
- It also offered a shortcut: give the strategies parameter a default value, so the existing tests wouldn't need changing.

## 3. My push-back

| # | What I pushed back on | Result |
|---|---|---|
| 1 | Before approving, I added 7 conditions: keep shared validation in `OrderService`; keep the discount cap and free-shipping behaviour **exactly**; keep strategies stateless; change no error messages; update the test helper for DI; no commit; *"Show me the complete diff."* | The diff touched only the constructor, one field and the `switch` |
| 2 | **Rejected the default-parameter shortcut.** It would hide the dependency, and the strategies would no longer come from DI | Plain constructor injection; the test helper passes the 3 strategies explicitly |
| 3 | Claude's diff left the **unsupported-type path untested** (Claude pointed out the gap itself). I asked for a specific test: type `BOGO`, assert the result is unsuccessful, the exact message `"Unsupported promotion type."` and `OrderFailureType.Validation` | `CreateOrderAsync_UnsupportedPromotionType_ReturnsValidationError` added |
| 4 | After the change, the editor showed `CS0234: The type or namespace name 'Promotions' does not exist in the namespace 'OrdersApi'`. The `using` line read `OrdersApi.Promotions`, but the classes are in `OrdersApi.Services.Promotions` | Fixed to `using OrdersApi.Services.Promotions;`; build and all tests green |

## 4. The refactor (core diff)

```diff
+using OrdersApi.Services.Promotions;
 ...
     private readonly IOrderRepository _repository;
+    private readonly IReadOnlyDictionary<string, IPromotionStrategy> _promotionStrategies;
     private readonly ILogger<OrderService> _logger;

     public OrderService(
         IOrderRepository repository,
+        IEnumerable<IPromotionStrategy> promotionStrategies,
         ILogger<OrderService> logger)
     {
         _repository = repository;
+        _promotionStrategies = promotionStrategies.ToDictionary(
+            strategy => strategy.Type,
+            StringComparer.OrdinalIgnoreCase);
         _logger = logger;
     }
 ...
-            switch (promotion.Type.ToUpperInvariant())
+            if (!_promotionStrategies.TryGetValue(
+                    promotion.Type,
+                    out var promotionStrategy))
             {
-                case "PERCENT":
-                    if (promotion.Value > 100)
-                    {
-                        return OrderServiceResult.Failed(
-                            "The promotion percentage is invalid.",
-                            OrderFailureType.Validation);
-                    }
-
-                    promotionDiscount =
-                        subtotal * promotion.Value / 100;
-                    break;
-
-                case "AMOUNT":
-                    promotionDiscount = promotion.Value;
-                    break;
-
-                case "FREESHIPPING":
-                    freeShipping = true;
-                    break;
-
-                default:
-                    return OrderServiceResult.Failed(
-                        "Unsupported promotion type.",
-                        OrderFailureType.Validation);
+                return OrderServiceResult.Failed(
+                    "Unsupported promotion type.",
+                    OrderFailureType.Validation);
             }
+
+            var promotionResult =
+                promotionStrategy.Apply(promotion, subtotal);
+
+            if (promotionResult.Error is not null)
+            {
+                return OrderServiceResult.Failed(
+                    promotionResult.Error,
+                    OrderFailureType.Validation);
+            }
+
+            promotionDiscount = promotionResult.Discount;
+            freeShipping = promotionResult.FreeShipping;
```

`Program.cs`:
```diff
+builder.Services.AddSingleton<IPromotionStrategy, PercentPromotionStrategy>();
+builder.Services.AddSingleton<IPromotionStrategy, AmountPromotionStrategy>();
+builder.Services.AddSingleton<IPromotionStrategy, FreeShippingPromotionStrategy>();
```

New files in `OrdersApi/Services/Promotions/`: `IPromotionStrategy.cs` (with `PromotionResult`), `PercentPromotionStrategy.cs`, `AmountPromotionStrategy.cs` and `FreeShippingPromotionStrategy.cs`. New tests: `OrdersApi.Tests/UnitTests/PromotionStrategyTests.cs` (5 tests).

## 5. What Claude got right

| Detail | Why it matters |
|---|---|
| `StringComparer.OrdinalIgnoreCase` on the dictionary | Keeps the old `ToUpperInvariant()` behaviour, so `"percent"` still matches `PERCENT` |
| Shared checks left in place, **in the same order** (expired → minimum amount → `Value < 0` → type lookup) | Every bad input still gets the same error message as before |
| `AmountPromotionStrategy` returns the full `Value`, with **no cap** | The `Math.Min(subtotal, ...)` cap stays in one place, in `OrderService`. Test `Amount_ReturnsFixedValueRegardlessOfSubtotal` (500 off a subtotal of 200) documents this on purpose |
| `Percent_ExactlyOneHundred_IsAllowed` | Pins the boundary of the old `> 100` check |
| Pointed out its own coverage gap (the unsupported type) | Honest about what its tests didn't cover |

## 6. What I would watch for in review

`ToDictionary` **throws `ArgumentException` if two strategies share the same `Type`** (for example, someone copies `AmountPromotionStrategy` and forgets to change `"AMOUNT"`). Because `OrderService` is registered as **scoped**, the dictionary is built for every request, so **every** order would fail with a 500, not just promotion orders, and not once at startup. The old `switch` couldn't fail that way. It's acceptable here, but it is the first thing I'd check when a new strategy is added.

## 7. Result

Build green. 10 tests (4 existing + 5 strategy + 1 unsupported type), all passing. The production behaviour is unchanged.
