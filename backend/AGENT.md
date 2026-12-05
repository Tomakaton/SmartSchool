# SmartSchool Backend — Agent & Engineering Guidelines

This document defines the architecture, coding standards, and testing conventions for the ASP.NET Core backend under `backend/SmartSchool/`. See also the root [AGENT.md](../AGENT.md) for repository-wide Git and code quality rules.

---

## 1. Tech Stack & Project Layout

- **Runtime:** ASP.NET Core (.NET 10, `Nullable` enabled, `ImplicitUsings` enabled)
- **Data:** Entity Framework Core 10 + PostgreSQL (`Npgsql.EntityFrameworkCore.PostgreSQL`)
- **Auth & Docs:** JWT Bearer authentication, OpenAPI + Scalar
- **Tests:** NUnit 4 + `NUnit.Analyzers` + EF Core InMemory (`backend/SmartSchool/SmartSchool.slnx`)

### API Project Structure (`backend/SmartSchool/SmartSchool.API`)
- `Controllers/` — Thin HTTP adapters inheriting from `ApiControllerBase`.
- `Services/<Domain>/` — Business logic grouped by domain (`Auth/`, `Users/`, `Institutions/`, `Admin/`, `AcademicCalendar/`, `Facilities/`, `Courses/`).
- `Contracts/<Domain>/` — Request and response DTOs grouped by domain; shared primitives (`Result`, `PagedResponse<T>`, `PaginationDefaults`, `JsonSerializationDefaults`) live in `Contracts/Common/`.
- `Models/` — EF Core entity classes.
- `Models/Enums/` — All domain enums (never define enums inside entity files).
- `Configurations/` & `Configurations/Converters/` — Fluent `IEntityTypeConfiguration<T>` mappings and value converters.
- `Authorization/` — `PolicyNames`, authorization requirements/handlers, and `JwtSecurityStampValidator`.
- `Middleware/` — Cross-cutting HTTP middleware (e.g., `GlobalExceptionHandler`).
- `ModelBinding/` — Custom model binders (e.g., `ScreamingSnakeEnumModelBinderProvider`).
- `Extensions/` — DI registration (`ServiceCollectionExtensions`) and reusable query helpers (`UserQueryExtensions`).
- `Options/` — Strongly typed configuration classes.
- `Migrations/` — EF Core PostgreSQL migrations.

---

## 2. Coding Style & Structure

### Controllers
- Keep controllers thin: no `DbContext` access or business logic.
- Delegate to a domain service interface, map failures through `FailureProblem(result.Error, result.ErrorKind)`, and return `Ok(...)`, `StatusCode(StatusCodes.Status201Created, ...)`, or `NoContent()`.
- Always declare explicit `[Authorize(Policy = PolicyNames.<Policy>)]` (or `[AllowAnonymous]` where intentionally public).

### Services & Readability
- Use `sealed` classes with primary constructors for services.
- Keep methods concise, flat, and easy to read. Extract **private helper methods** whenever validation, mapping, or `SaveChangesAsync` error handling is repeated or a method grows long.
- Prefer clear, self-explanatory variable, method, and class names over terse abbreviations.
- Return `Result` / `Result<T>` with `ResultErrorKind` (`Validation`, `NotFound`, `Conflict`, `Forbidden`, `Unauthorized`) for expected domain errors; reserve exceptions for broken invariants or unexpected failures.
- Always pass `CancellationToken` through async methods and use `.AsNoTracking()` for read-only queries.
- Register new services in `Extensions/ServiceCollectionExtensions.cs`.

### Contracts (`Contracts/<Domain>/`)
- **Pairing rule:**
  - If a Request and Response are directly connected to the same endpoint/operation, place them in the **same file** named `*Contracts.cs` (e.g., `LoginContracts.cs`, `CreateCourseContracts.cs`, `CreateBuildingContracts.cs`).
  - If a Request or Response is standalone (e.g., a `PUT` returning `204 No Content`, or a `GET`-only DTO), place it in its **own file** (e.g., `UpdateCourseRequest.cs`, `InstitutionProfileResponse.cs`).
- Use `public sealed record` for all request and response DTOs.
- Apply DataAnnotations on positional record parameters (`[param: Required, MaxLength(...)]`, `[param: Range(...)]`) and use `[property: JsonRequired]` when a JSON property must be explicitly present.
- **PUT optional flags:** Never let an omitted `bool` silently default to `false` and deactivate an existing entity. Use nullable `bool? = null` (preserve existing value when omitted) or `[property: JsonRequired]` when the caller must send it explicitly.
- **Enums:** All enums serialize/deserialize as `SCREAMING_SNAKE_CASE` via `JsonSerializationDefaults` (`allowIntegerValues: false`) and bind from query strings via `ScreamingSnakeEnumModelBinderProvider`.
- **Pagination:** Use `PagedResponse<T>` and `PaginationDefaults.TryGetOffset(...)`.
- **Error messages:** When sharing validation helpers across entity types, pass an entity label so error messages stay specific (e.g., `"Term name is required."`, not `"Academic year name is required."`).

---

## 3. Database, EF Core & PostgreSQL Patterns

- **Tenant isolation:** Always filter by `InstitutionId` on institution-scoped reads and writes, and verify parent/child ownership (e.g., term belongs to academic year and institution; room belongs to building and institution).
- **Safe search queries:** Escape `%`, `_`, and `\` before calling `EF.Functions.ILike` (see `AdminUserService.EscapeLikePattern`), with a case-insensitive `Contains` fallback when running against EF InMemory.
- **Unique-constraint handling:** Catch `DbUpdateException` when `InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation }`, call `dbContext.ChangeTracker.Clear()`, and return a mapped `Result` (`Conflict` or `Validation`). Extract a shared private helper when multiple methods in a service share the same constraint mapping.
- **Unique-index swaps:** When a single `PUT` can swap or reuse unique values (e.g., swapping room numbers on `IX_Rooms_BuildingId_RoomNumber`), stage colliding updates with temporary placeholders inside a transaction when `dbContext.Database.IsRelational()`.
- **Migrations:** Keep migrations clean and focused per feature; verify they apply cleanly to PostgreSQL.

---

## 4. Security & Authorization

- Protect endpoints with named policies from `PolicyNames` (`PlatformAdmin`, `InstitutionManager`, etc.) and update `RoleMatrixAuthorizationTests` whenever a new controller or policy is added.
- When modifying security-sensitive user state (password changes, platform role grants/revocations), rotate `User.SecurityStamp` and evict cached roles via `IRoleResolutionService.EvictUserRoles(...)`.
- Prevent platform admins from revoking their own platform admin role or revoking the last active platform admin.

---

## 5. Testing Conventions (`SmartSchool.Tests`)

- **Test where it matters:** Focus tests on service business rules, edge cases, tenant isolation, authorization matrices (`Authorization/RoleMatrixAuthorizationTests.cs`), and end-to-end workflows (`Workflows/`). Avoid boilerplate pass-through controller tests.
- **Shared helpers:** Put reusable test builders/factories in `SmartSchool.Tests/TestHelpers/` instead of duplicating setup across test fixtures.
- **Synchronous `Assert.Multiple`:** `NUnit.Analyzers` enforces synchronous `Assert.Multiple(() => ...)`. Always `await` all async calls *before* entering `Assert.Multiple`.
- **Zero-warning standard:** Run `dotnet test backend/SmartSchool/SmartSchool.slnx --nologo` and ensure **all tests pass with 0 warnings** before considering work complete.
