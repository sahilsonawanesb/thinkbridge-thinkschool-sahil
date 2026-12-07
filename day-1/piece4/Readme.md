# Thinkbridge Thinkschool — Day 1

## Task 4: Order API Refactoring

A deliberately poor legacy Order API refactored into a maintainable
Controller-Service-Repository architecture using ASP.NET Core 10 and EF Core.

### Architecture

- Controllers: Handle HTTP requests and responses.
- Services: Contain business rules and order calculations.
- Repositories: Handle database operations.
- DTOs: Define API request and response contracts.
- Tests: Unit tests and integration tests using xUnit and WebApplicationFactory.

### Technologies

- C#
- ASP.NET Core 10
- Entity Framework Core
- SQLite
- xUnit
- WebApplicationFactory
- GitHub Actions

### Task 4 Deliverables

- `piece4/PROMPT.md` — Original AI generation prompt.
- `piece4/legacy-source/OrderController.cs` — Original generated code.
- `piece4/REFACTOR_NOTES.md` — Refactoring analysis.
- `piece4/OrdersApi/` — Refactored API.
- `piece4/OrdersApi.Tests/` — Automated tests.

### CI Status

[![Orders API CI](https://github.com/sahilsonawanesb/thinkbridge-thinkschool-sahil/actions/workflows/dotnet.yml/badge.svg)](https://github.com/sahilsonawanesb/thinkbridge-thinkschool-sahil/actions/workflows/dotnet.yml)