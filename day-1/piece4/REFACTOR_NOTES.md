# Legacy Order Controller – Refactoring Notes

## Overview

The original `OrderController.cs` contains a large `CreateOrder` action that handles request validation, customer lookup, product lookup, stock management, discount calculations, tax calculations, payment processing, shipping calculations, and database persistence.

The controller has too many responsibilities and is tightly coupled to Entity Framework Core and application configuration.

The goal is to separate responsibilities into Controller, Service, and Repository layers while preserving the intended business behavior and correcting existing defects.

## Identified Code Smells

| # | Code smell | Current problem and consequence | Intended fix |
|---|---|---|---|
| 1 | God method / Long method | `CreateOrder` performs almost every operation. It is difficult to understand, test, and maintain. | Move business logic into an `OrderService` and keep the controller focused on HTTP requests and responses. |
| 2 | Mixed responsibilities | Validation, calculations, database operations, payment handling, and HTTP responses are all mixed together. | Separate responsibilities into controller, service, repository, and appropriate supporting components. |
| 3 | Tight coupling | The controller directly depends on `OrdersDbContext` and `IConfiguration`. | Introduce repository and service interfaces and inject dependencies through DI. |
| 4 | Empty catch blocks | Four `catch { }` blocks silently swallow exceptions. Failures can go unnoticed and leave data inconsistent. | Remove unnecessary try-catch blocks. Where handling is required, catch specific exceptions, log them, and rethrow or handle them explicitly. |
| 5 | Synchronous database calls | `FirstOrDefault`, `ToList`, and `SaveChanges` are synchronous inside an async action. This can block request threads. | Use EF Core asynchronous methods such as `FirstOrDefaultAsync` and `SaveChangesAsync`. |
| 6 | Missing cancellation support | Database operations cannot respond properly to request cancellation. | Pass `CancellationToken` from the controller through service and repository methods into EF Core. |
| 7 | Weak return type | The action returns `Task<object>`, hiding the actual HTTP response contract. | Use `ActionResult<T>` or `IActionResult` with explicit response types. |
| 8 | Off-by-one calculation bug | `LineTotal` uses `input.Quantity + 1`, calculating an incorrect line total. | Calculate line total using `UnitPrice * Quantity` and add tests for quantity calculations. |
| 9 | Missing null checks | `customer.Email.Trim()` and `customer.Address.Trim()` can throw if the values are null. | Validate required customer data and handle missing or invalid values safely. |
| 10 | Incorrect duplicate product handling | Repeated product entries are merged inconsistently. Weight and item summary calculations are not updated correctly. | Aggregate quantities by product before validating stock and calculating totals. |
| 11 | Stock validation bug | Stock is checked for each individual request item rather than the combined quantity of duplicate product entries. | Validate the total requested quantity against available stock. |
| 12 | Free-shipping promotion bug | The shipping calculation can overwrite the zero shipping amount granted by a free-shipping promotion. | Represent shipping eligibility explicitly and calculate shipping only after applying promotion rules. |
| 13 | Magic numbers and hardcoded business rules | Values such as 50 items, 100 quantity, tax percentages, shipping charges, and order limits are embedded in the controller. | Extract business rules into named constants or configuration and centralize calculations. |
| 14 | Duplicated and complex conditional logic | Customer discounts, shipping, taxes, and payment methods use multiple nested conditions. | Extract focused methods or components for discount, tax, shipping, and payment calculations. |
| 15 | Poor separation of data models | Entity classes and request DTOs are declared in the same controller source file. | Move entities and request/response DTOs into separate folders and files. |
| 16 | Hardcoded payment integration | Payment URL and reference generation are handled directly by the controller. | Introduce an `IPaymentService` abstraction to isolate payment-related logic. |
| 17 | Inefficient product lookup | Products are queried individually inside a loop, potentially causing multiple database round trips. | Retrieve the required products in one database query and map them by ID. |
| 18 | Inconsistent error handling | The action returns anonymous objects with different error structures. | Use consistent HTTP response types and standardized problem details. |

## Proposed Architecture

```text
OrdersApi/
│
├── Controllers/
│   └── OrderController.cs
│
├── Services/
│   ├── IOrderService.cs
│   └── OrderService.cs
│
├── Repositories/
│   ├── IOrderRepository.cs
│   └── OrderRepository.cs
│
├── Data/
│   └── OrdersDbContext.cs
│
├── Models/
│   ├── Customer.cs
│   ├── Product.cs
│   ├── Order.cs
│   ├── OrderItem.cs
│   └── Promotion.cs
│
├── DTOs/
│   ├── CreateOrderRequest.cs
│   └── CreateOrderItemRequest.cs
│
├── Program.cs
└── OrdersApi.csproj
```

## Refactoring Strategy

1. Preserve the original legacy source code unchanged.
2. Identify and understand existing business rules.
3. Create the required entity, DTO, repository, service, and controller files.
4. Move database access into the repository layer.
5. Move order creation and business calculations into the service layer.
6. Keep HTTP request and response handling inside the controller.
7. Register dependencies using ASP.NET Core dependency injection.
8. Replace synchronous database operations with asynchronous EF Core methods.
9. Add cancellation token support throughout the request flow.
10. Remove empty catch blocks and implement meaningful exception handling.
11. Fix calculation, promotion, and stock validation bugs.
12. Add unit and integration tests to verify the behavior.

## Testing Plan

### Unit Tests

1. Verify that an order with valid products calculates the correct subtotal and total.
2. Verify that an order is rejected when requested quantities exceed available stock.
3. Verify that a valid free-shipping promotion results in zero shipping charges.

### Integration Test

Use `WebApplicationFactory` to test the `POST /api/orders` endpoint through the ASP.NET Core application pipeline.

Verify that a valid order request returns the expected HTTP response and persists the order successfully.

## Mentor Feedback Addressed

**Feedback:** the refactor changed the required `POST /api/orders` route to `POST /api/Order`.
CI stayed green because the integration test also called the new route, so it missed the
break for existing clients.

| # | Smell / defect | Consequence | Fix |
|---|---|---|---|
| 19 | Route tied to the class name: `[Route("api/[controller]")]` turns `OrderController` into `/api/Order` | The public URL changed during a refactor. Every existing client calling `POST /api/orders` would get `404 Not Found` | Restored the explicit contract `[Route("api/orders")]` |
| 20 | Integration test called the new route and checked shipping only in the response | The test passed while the contract was broken. A response check can't prove what was saved (the original response has no `shipping` field, so it defaults to 0) | The test now calls `POST /api/orders` and reads the saved order from the database: `Shipping` must be `0` with the `FREESHIP` promotion |

### Changes

- `OrdersApi/Controllers/OrderController.cs`: `[Route("api/[controller]")]` → `[Route("api/orders")]`
- `OrdersApi.Tests/IntegrationTests/OrderControllerIntegrationTests.cs`: the test is renamed
  `PostOrder_FreeShippingPromo_SavesOrderWithZeroShipping`. It posts to `/api/orders`, asserts
  `201 Created`, then loads the order through the API's own `OrdersDbContext` and asserts
  `Subtotal == 2050` and `Shipping == 0`, before checking the typed response.
- `legacy-source/OrderController.adapted.cs`: the original controller with only its `using` lines
  changed (and its duplicate entity/DTO classes removed), so the same test can run against the
  original behaviour. It sits outside the project and is not compiled.

### Same test: original vs refactor

The request: customer 1 (CA), 2 × Laptop + 1 × Keyboard (weight 11), promo `FREESHIP`, card.

| Run | Controller | Result |
|---|---|---|
| 1 | **Original** (`legacy-source/OrderController.adapted.cs` copied in) | ❌ **Fails.** Saved shipping is `8.99`: the `FreeShipping` branch sets `Shipping = 0`, then `if (Shipping == 0 && weightTotal > 0)` overwrites it |
| 2 | **Previous refactor** (`api/[controller]`) | ❌ **Fails.** `404 Not Found`: `/api/orders` no longer existed |
| 3 | **Fixed refactor** (`api/orders`) | ✅ **Passes.** All 13 tests green |

Run 1, original:

```
PostOrder_FreeShippingPromo_SavesOrderWithZeroShipping [FAIL]
  Assert.Equal() Failure: Values differ
  Expected: 0
  Actual:   8.99
  at OrderControllerIntegrationTests.cs:line 50
Test summary: total: 1, failed: 1, succeeded: 0
```

Run 2, previous refactor:

```
PostOrder_FreeShippingPromo_SavesOrderWithZeroShipping [FAIL]
  Assert.Equal() Failure: Values differ
  Expected: Created
  Actual:   NotFound
  at OrderControllerIntegrationTests.cs:line 41
Test summary: total: 1, failed: 1, succeeded: 0
```

Run 3, fixed refactor:

```
Test summary: total: 13, failed: 0, succeeded: 13, skipped: 0
```

How to reproduce Run 1 (from `day-1/piece4`):

```powershell
Copy-Item legacy-source\OrderController.adapted.cs OrdersApi\Controllers\OrderController.cs -Force
dotnet test OrdersApi.Tests --filter "FullyQualifiedName~IntegrationTests"
git restore OrdersApi\Controllers\OrderController.cs
```

**Lesson:** a refactor must not change the public contract. The integration test must call the
exact route clients use, and assert on what was persisted, not only on the response.

## Expected Outcome

The refactored application should have clear separation of concerns, maintainable business logic, asynchronous database operations, consistent error handling, cancellation support, and automated test coverage.

The refactoring should preserve valid existing functionality while fixing identified defects.