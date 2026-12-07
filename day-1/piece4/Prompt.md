Act as a senior C# developer creating a realistic example of poorly maintained legacy code for a refactoring training exercise.

Generate a deliberately badly designed `OrderController.cs` file for an ASP.NET Core 10 controller-based Web API using Entity Framework Core.

Requirements:

1. Generate approximately 300 lines of C# code.
2. Include one giant `POST /api/orders` action that handles almost everything.
3. Mix HTTP request handling, business logic, validation, database access, calculations, and HTTP response construction inside that action.
4. Include exactly four empty exception handlers: `catch { }`.
5. Use synchronous Entity Framework Core operations such as `ToList()`, `FirstOrDefault()`, and `SaveChanges()` inside an `async` action.
6. Return `object` instead of strongly typed action results.
7. Do not use a service or repository layer.
8. Include no automated tests.
9. Include realistic code smells: duplicated code, magic numbers, long conditional blocks, poor naming, tight coupling, and mixed responsibilities.
10. Introduce at least two subtle functional bugs:
    - One off-by-one error in order item or quantity calculation.
    - One possible null-reference exception caused by missing null checks.
11. Use realistic order-management entities and logic: customer, products, quantities, prices, discounts, stock availability, order totals, and order persistence.
12. Make the code look like something a developer might realistically have written and left in production two years ago.
13. Add enough supporting code or assumptions to make the intended behavior understandable.

Important restrictions:

- Do not refactor or improve the code.
- Do not add comments explaining the code smells.
- Do not fix the intentional bugs.
- Do not use empty catch blocks with logging; they must be exactly empty.
- Do not create service, repository, or test files.
- Output only the complete C# source code for `OrderController.cs`.

This code is intentionally bad and will be refactored later as part of a learning exercise.