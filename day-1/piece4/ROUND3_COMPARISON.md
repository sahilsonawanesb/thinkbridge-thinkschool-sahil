# Round 3: Which tool at 2 AM?

## What each tool caught and missed in this task

| | Claude Code (Round 1) | GitHub Copilot (Round 2) |
|---|---|---|
| **Task** | Refactor `switch (promotion.Type)` into the Strategy pattern | Generate 3 quantity tests from comments |
| **Caught** | Kept case-insensitive matching (`OrdinalIgnoreCase` = old `ToUpperInvariant()`); kept the order of the shared checks so error messages stay the same; kept the `Math.Min` cap in one place; **pointed out its own missing test** for unsupported promotion types | Reused the file's helpers and Arrange/Act/Assert style; set `stock: 200` so the >100 test can't fail on stock instead |
| **Missed** | `ToDictionary` throws if two strategies share a `Type`, failing **every** order request (OrderService is scoped). After the change, the build broke on a wrong namespace (`OrdersApi.Promotions` vs `OrdersApi.Services.Promotions`) | **Dropped `[Fact]`** on the zero-quantity test, so it never ran (12 tests ran, not 13); used `Contains("quantity")`, which can't tell the two quantity rules apart |
| **How its mistakes showed up** | **Loud.** A compile error, or an exception on every request | **Silent.** A green test run with a test that never ran |
| **Working style** | Read 5 files first, proposed a design, waited for approval, showed a full diff | Instant, line by line; no explanation and no review step |

## My answer: at 2 AM I'd reach for Claude Code

At 2 AM I'm tired, and I'll miss quiet problems, as I missed the `xUnit1013` warning on Day 1. So I want the tool whose mistakes are **loud**, and that explains its change before making it:

- Claude reads the surrounding code and tells me what it changes and why, so I review a plan, not just lines.
- When it was wrong, the build or the first request failed straight away.
- Copilot's mistake looked correct and the suite was green. At 2 AM, that's the most dangerous kind.

I'd still use Copilot at 2 AM for **small, repetitive edits** I can verify immediately, such as another test in an existing pattern, but only followed by `dotnet test --list-tests` to check the new test actually runs.
