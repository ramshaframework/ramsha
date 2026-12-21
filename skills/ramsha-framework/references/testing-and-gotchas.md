# Ramsha Testing Conventions & Gotchas

## 1. Test Solution Layout

```text
tests/
├── Directory.Build.props          # Shared target/xUnit/Moq props (guarded to exclude Ramsha.TestKit)
├── Ramsha.TestKit/                # Shared helpers (IsTestProject=false, namespace Ramsha.Tests)
├── run-tests.ps1 / run-tests.sh   # Local runner scripts
├── framework/                     # 11 projects (one per src/framework area)
│   ├── Ramsha.Core.Tests/
│   ├── Ramsha.Caching.Tests/
│   ├── Ramsha.Common.Domain.Tests/
│   ├── Ramsha.LocalMessaging.Tests/
│   ├── Ramsha.Localization.Tests/
│   ├── Ramsha.UnitOfWork.Tests/
│   ├── Ramsha.EntityFrameworkCore.Tests/
│   ├── Ramsha.Files.Tests/
│   ├── Ramsha.Security.Tests/
│   ├── Ramsha.Settings.Tests/
│   └── Ramsha.AspNetCore.Tests/
├── modules/                       # 7 projects (one per src/modules area)
│   ├── Ramsha.Account.Tests/
│   ├── Ramsha.Identity.Tests/
│   ├── Ramsha.Jwt.Tests/
│   ├── Ramsha.Organization.Tests/
│   ├── Ramsha.Permissions.Tests/
│   ├── Ramsha.SettingsManagement.Tests/
│   └── Ramsha.Translations.Tests/
└── integration/                   # 3 projects
    ├── Ramsha.Architecture.Tests/
    ├── Ramsha.CrossModule.Tests/
    └── Ramsha.Samples.Tests/
```

Rules:
- **Never** reference one test project from another (VSTest re-executes the referenced project's tests). Put shared helpers in `Ramsha.TestKit`.
- Keep `Ramsha.slnx` updated when adding a test project (`tests/framework/`, `tests/modules/`, `tests/integration/`).
- Run full suite with:
  ```bash
  dotnet test Ramsha.slnx --configuration Release
  # or: ./tests/run-tests.sh
  ```

---

## 2. Proven Test Patterns

### A. Real SQLite persistence test (EF Core + Ramsha UoW)
```csharp
await using var connection = new SqliteConnection("Data Source=:memory:");
await connection.OpenAsync();

var builder = WebApplication.CreateBuilder();
builder.Configuration[$"ConnectionStrings:{JwtDbContextConstants.ConnectionStringName}"] = "Data Source=:memory:";
builder.Services.AddRamsha(r => r.AddModule<JwtPersistenceModule>());
builder.Services.AddScoped(_ => new DbContextOptionsBuilder<JwtDbContext>().UseSqlite(connection).Options);
await using var app = builder.Build();

using (var initScope = app.Services.CreateScope())
    await initScope.ServiceProvider.GetRequiredService<JwtDbContext>().Database.EnsureCreatedAsync();

// Use separate CreateScope() instances for write and read verification so assertions
// prove database persistence instead of hitting EF's change tracker.
```

### B. Standalone `ServiceCollection` test calling `AddRamsha`
Always register `IConfiguration` first:
```csharp
var services = new ServiceCollection();
services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
services.AddRamsha(r => r.AddModule<MyModule>());
```

### C. LocalMessaging (LiteBus) test
Share one `ServiceProvider` across the test class using `IClassFixture<MessagingFixture>` (see gotcha #2 below).

### D. Controller unit tests (`RamshaApiController` vs MVC `Controller`)
- `RamshaApiController` / `RamshaControllerBase` reads `Mediator`, `UnitOfWorkManager`, and `GlobalQueryFilterManager` from **`HttpContext.RequestServices`** — it has **no** `ServiceProvider` property.
- MVC `Controller.View(...)` (e.g. `Account.Auth.WebAuth`) requires `TempData = new TempDataDictionary(httpContext, Mock.Of<ITempDataProvider>())` and `Url = urlHelperMock` when not running through `WebApplicationFactory`.
- `RamshaActionResult` inherits `ObjectResult`; on error, `Value` is `RamshaActionResultError` (with `.Code`, `.Message`, `.Errors`). Assert exact `StatusCodes.Status*` and `RamshaResultStatus.*`.

### E. Clean async isolation tests
Never use `await Task.Delay(...)` to coordinate tasks — use paired `TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)` signals for deterministic execution.

---

## 3. Common Ramsha Gotchas

1. **Missing `IConfiguration` in unit tests:** `services.AddRamsha(...)` calls `GetConfiguration()` during `RegisterContext` creation and throws if `IConfiguration` is not registered. Either use `WebApplication.CreateBuilder()` or add `services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build())`.
2. **LiteBus static `MessageRegistryAccessor.Instance`:** Building two separate `ServiceProvider`s for the same message assembly inside one process causes LiteBus to skip re-registering handlers in the second DI container (`The required service of type '...Handler' is not registered`). In tests, share one `ServiceProvider` via `IClassFixture`.
3. **Mutating `AsyncLocal` state objects:** When writing custom ambient scopes, never mutate an object stored in `AsyncLocal<T>` in place — `ExecutionContext` copies the reference into child `Task.Run` calls. Replace the slot with a new instance and restore `previous` on dispose (fixed in `GlobalQueryFilterManager<TFilter>`).
4. **Module DbContext replacement:** Implement `I...DbContext`, call `modelBuilder.Configure*()`, and use `options.ReplaceDbContext<I...DbContext>()` — do **not** inherit from the module's concrete DbContext.
5. **Options timing (`PrepareOptions` vs `Configure`):** Options read inside `BuildServices` via `ExecutePreparedOptions<T>()` (e.g., `RamshaTypeReplacementOptions`, `RamshaCachingOptions`, `LocalMessagingOptions`, `IMvcBuilder`) **must** be modified via `PrepareOptions<T>(...)`, not `services.Configure<T>(...)`.
6. **Dual solution files:** Do not keep `Ramsha.sln` and `Ramsha.slnx` together in the repo root (breaks `dotnet` CLI with `MSB1011`).
7. **`RamshaRefreshToken` encapsulation:** Its properties have `internal set` — always create/revoke through `RefreshTokenManager.CreateAsync` / `RevokeAsync`.
8. **Soft-delete & dynamic claims:** `EntityFrameworkCoreModule` enables the `ISoftDelete` global filter by default, and Identity's dynamic claims contributor treats soft-deleted users as having zero roles even when that filter is disabled.
9. **HTTP UoW write buffering:** `POST`/`PUT`/`PATCH`/`DELETE` buffer responses in memory (default 8 MiB limit) until commit succeeds. Do not call `DisableBuffering` or `Current.CompleteAsync()` inside these handlers.
10. **Custom `IClaimsTransformation` ordering:** If registered **after** Ramsha modules, call `services.AddRamshaDynamicClaimsAuthentication()` again before building the provider so Ramsha's dynamic claims wrapper isn't bypassed.
