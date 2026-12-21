---
name: ramsha-framework
description: Build, extend, configure, debug, and test .NET 10 applications and modules using the Ramsha Framework (modularity, AddRamsha/UseRamsha, RamshaEFDbContext, HTTP Unit of Work, Specifications, LocalMessaging, Results/Localization, Settings, Security/Dynamic Claims, and built-in Account/Identity/Jwt/Organization/Permissions/SettingsManagement/Translations modules). Use whenever working inside the Ramsha repository or any app built on Ramsha.
---

# Ramsha Framework

Ramsha is a modular **.NET 10** application framework (76 `src/` projects: framework libraries + opt-in business modules) designed for clean, extensible ASP.NET Core APIs and multi-module systems.

## Mental Model

1. **Everything is a `RamshaModule`:** Modules declare dependencies in `Register(RegisterContext)`, pre-configure options in `Prepare(PrepareContext)`, and register DI services in `BuildServices(BuildServicesContext)`.
2. **Two bootstrap styles:**
   - **Standard ASP.NET Core host (most apps, `SimpleAppDemo`, templates):** `builder.Services.AddRamsha(r => ...)` + `app.UseRamsha()` (or `await app.UseRamshaAsync()`).
   - **Startup-module host:** `builder.AddRamshaApp<MyStartupModule>()` + `app.UseRamsha()`.
3. **One `Ramsha.slnx` solution:** Root uses `.slnx` (do **not** add a `Ramsha.sln` alongside it — causes `MSB1011`).
4. **Opt-in business modules:** `Account`, `Identity`, `Jwt`, `Organization`, `Permissions`, `SettingsManagement`, `Translations` are added explicitly via `RamshaBuilder` extensions (or `context.DependsOn<...>()`).
5. **Explicit interface-based replacement:**
   - Replace module `DbContext`s via `options.ReplaceDbContext<I...DbContext>()` (never inherit from the module's concrete DbContext).
   - Replace entities/services via `PrepareOptions<RamshaTypeReplacementOptions>(...)`.
6. **HTTP Unit of Work owns request transactions:** Non-read HTTP methods (`POST`/`PUT`/`PATCH`/`DELETE`) automatically open a transactional UoW and buffer responses until commit succeeds. Read methods (`GET`/`HEAD`/`OPTIONS`/`TRACE`) do not open a transaction.
7. **Results over exceptions for domain outcomes:** Application/controller layers return `IRamshaResult` / `RamshaResults.*` localized via `RamshaActionResult`.

## Quick Start (Minimal App)

```csharp
using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.EntityFrameworkCore;
using Ramsha.Identity.Domain;
using Ramsha.Localization;
using Ramsha.SettingsManagement.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRamsha(ramsha =>
{
    ramsha
        .AddCaching()
        .AddIdentity()
        .AddAccount()
        .AddAccountJwtAuth()        // or .AddAccountApiAuth() / .AddAccountWebAuth()
        .AddSettingsManagement()
        .AddPermissions()
        .AddTranslations()
        .AddEFPostgreSql();         // or .AddEFSqlServer() / .AddEFSqliteModule()

    // Optional: replace Identity entity/key/service types BEFORE BuildServices runs.
    ramsha.PrepareOptions<RamshaTypeReplacementOptions>(options =>
    {
        options.ReplaceIdentityEntities<AppUser, RamshaIdentityRole<int>, int>();
        options.ReplaceIdentityUserService<AppUserService>();
    });
});

// Register your DbContext (optionally replacing module DbContext contracts).
builder.Services.AddRamshaDbContext<AppDbContext>(options =>
{
    options.AddDefaultRepositories(includeAllEntities: true);
    options.ReplaceDbContext<ISettingsManagementDbContext>();
});

var app = builder.Build();
app.UseRamsha();
app.Run();
```

### Scaffolding Templates

The repository includes two templates under `dotnet-templates/`:
- `SimpleWebApiTemplate` — single-project API (`Program.cs`, `SimpleWebApiTemplateModule`, `Data/SimpleWebApiTemplateDbContext`).
- `CleanWebApiTemplate` — layered modular solution (`Shared`, `Contracts`, `Domain`, `Application`, `Persistence`, `Api`, `Startup`).

CLI quick start (from README):
```bash
ramsha new api MyApp -d
```

## Module Lifecycle

Every module subclasses `RamshaModule` (`src/framework/Ramsha.Core/Modularity/IRamshaModule.cs`):

```csharp
public class OrdersModule : RamshaModule
{
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context.DependsOn<CommonDomainModule>()
               .DependsOn<EntityFrameworkCoreModule>();
    }

    public override void Prepare(PrepareContext context)
    {
        base.Prepare(context);
        // Runs BEFORE BuildServices. Use PrepareOptions<T> so dependent modules see changes.
        context.PrepareOptions<LocalMessagingOptions>(o =>
            o.AddMessagesFromAssembly<OrdersModule>());
    }

    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);
        context.Services.AddRamshaDbContext<OrdersDbContext>();
    }
}
```

Async variants `PrepareAsync` and `BuildServicesAsync` are supported. Modules are deduplicated automatically and topologically sorted so dependencies always execute before dependents. Calling `ConfigureAsync()` twice on the same engine throws `RamshaException`.

## Key Architectural Rules

- **Do not** call `Current.CompleteAsync()` inside HTTP controllers/services — Request Unit of Work middleware owns completion, save, local events, commit, and callbacks.
- **Do not** perform business writes inside `GET` endpoints (they are non-transactional and unbuffered).
- **Do not** trust `OldAccessToken` during JWT refresh — `Account.Auth.JwtAuth` loads fresh claims from the refresh token owner.
- **Do not** treat `Organization` RC/RCB memberships as global Identity roles — dynamic claims refresh only global Identity roles.
- **Always** call `modelBuilder.Configure*()` for every built-in module whose entities you map in a custom DbContext, and keep it **before** `base.OnModelCreating(modelBuilder)` when adding new model types so global filters apply consistently.
- **Always** use `options.ReplaceDbContext<I...DbContext>()` when consolidating or overriding a module DbContext.
- **Always** use `PrepareOptions<T>(...)` (not `services.Configure<T>(...)`) for options consumed during `BuildServices` (such as `RamshaTypeReplacementOptions`, `RamshaCachingOptions`, `LocalMessagingOptions`, `IMvcBuilder`).
- **Always** register `IConfiguration` in standalone `ServiceCollection` unit tests before calling `services.AddRamsha(...)`.

## Contents

- [Mental Model](#mental-model)
- [Quick Start (Minimal App)](#quick-start-minimal-app)
- [Module Lifecycle](#module-lifecycle)
- [Key Architectural Rules](#key-architectural-rules)
- [Framework APIs Reference](#ramsha-framework-apis-reference)
- [Built-in Business Modules Reference](#ramsha-built-in-business-modules-reference)
- [Testing Conventions & Gotchas](#ramsha-testing-conventions--gotchas)

---

## Ramsha Framework APIs Reference

All names, namespaces, signatures, and patterns below come directly from `src/framework/`.

---

### 1. `Ramsha.Core`

#### Bootstrapping & Modularity
- `services.AddRamsha(Action<RamshaBuilder>)` returns `IExternalRamshaEngine`.
- `RamshaBuilder`:
  - `AddModule<T>() where T : IRamshaModule` (deduplicates automatically).
  - `PrepareOptions<TOptions>(Action<TOptions>) where TOptions : class`.
- Lifecycle order per module (topologically sorted by `DependsOn<T>()`):
  1. `Register(RegisterContext)` — declare dependencies via `context.DependsOn<TModule>()`.
  2. `Prepare(PrepareContext)` / `PrepareAsync` — call `context.PrepareOptions<TOptions>(...)` before `BuildServices`.
  3. `BuildServices(BuildServicesContext)` / `BuildServicesAsync` — register DI services and read prepared options via `context.Services.ExecutePreparedOptions<TOptions>()`.
- Hooks: `IInitHookContributor`, `IShutdownHookContributor`, `IRamshaHooksManager`, `IServiceProviderHook`.

#### Dependency Injection & Property Injection
- `[Injectable]` attribute (`ServiceKey` optional) marks properties for property injection when created via Ramsha's DI helpers (`sp.CreateInstanceWithPropInjection(type)`).
- Used on `RamshaEFDbContext<T>`, `RamshaService`, `RamshaCommandHandler`, `RamshaQueryHandler`.
- `IHostBuilder.UseRamshaServiceProvider(...)` installs Ramsha's custom service provider factory when needed.
- Note: `Ramsha.Autofac` was removed from the framework — use standard `Microsoft.Extensions.DependencyInjection` (optionally with `UseRamshaServiceProvider`).

#### Type Replacement & `TypeList<T>`
- `RamshaTypeReplacementOptions`:
  - `ReplaceBase<TBase, TImpl>()` / `ReplaceBase(Type, Type)` — enforces assignability.
  - `Replace<TKey, TImpl>()` / `Replace(Type, Type)` — requires `TKey : IRamshaTypedKey`.
  - `GetOrSelf<T>()`, `GetOrNull<T>()`, `TryGet(Type, out Type?)`.
- `TypeList<TBase>`: ordered unique list enforcing `TBase` assignability (`TryAdd<T>()`, `Contains<T>()`, `IndexOf`).

#### Organization Scope Contracts (neutral, live in `Ramsha.Core` under namespace `Ramsha.Common.Domain`)
- `ICurrentOrganization`, `ICompanyOwned` (`Guid? CompanyId`), `IBranchOwned` (`Guid? BranchId`)
- `IOrganizationScopeAccessValidator`, `IPermissionRevisionInvalidator`, `IGlobalOrganizationAccessSeeder`, `IUserFinder<Guid>`
- `[OrganizationContext(OrganizationContextRequirement.Branch | ...)]` attribute (`src/framework/Ramsha.Core/Organization/OrganizationContextAttribute.cs`).

---

### 2. `Ramsha.Common.Domain`, `Common.Application`, `Common.Contracts`

#### Entities & Audit Interfaces (`Ramsha.Common.Domain`)
- `IEntity` (`object GetId()`), `IEntity<TId>`, `Entity`, `Entity<TId>`.
- `IEntityCreation` (`string? CreatedBy`, `DateTime CreationDate`).
- `IEntityModification` (`string? UpdatedBy`, `DateTime? LastUpdateDate`).
- `IAudit : IEntityCreation, IEntityModification`.
- `ISoftDelete` (`string? DeletedBy`, `DateTime? DeletionDate`).
- `EntityHelper.FindPrimaryKeyType(Type)` / entity type checks.
- Domain managers inherit `RamshaDomainManager` and are auto-registered by `CommonDomainModule`.

#### Global Query Filters
- `IGlobalQueryFilterManager` / `IGlobalQueryFilterManager<TFilter>`:
  - `IsEnabled<TFilter>()`, `Disable<TFilter>()`, `Enable<TFilter>()` returning `IDisposable`.
  - Uses `AsyncLocal<GlobalQueryFilterState>` — each `Enable`/`Disable` swaps in a new `GlobalQueryFilterState` instance and restores the previous one on `Dispose()` (safe across `Task.Run` / `Task.WhenAll`).
- Default states configured via `GlobalQueryFilterOptions.DefaultStates[typeof(TFilter)] = new GlobalQueryFilterState(bool)`.
- `EntityFrameworkCoreModule` defaults `ISoftDelete` filter to **enabled (`true`)**.

#### Connection Strings
- Decorate a DbContext with `[ConnectionString("MyName")]`.
- Configure `ConnectionStringsOptions` (`SetConnectionString`, `ConfigureAliases(a => a.Map("Identity", "Auth"))`).
- Lookup is case-insensitive with fallback to `"Default"` via `IConnectionStringResolver.ResolveAsync<T>()`.

#### Repositories & Specifications
- `IRepository<TEntity, TKey>` / `IReadOnlyRepository`:
  - `AddAsync`, `DeleteAsync`, `FindAsync`, `GetListAsync`, `ReadOnlyListAsync`, `ReadOnlyAsync`, `GetPagedAsync`, `CountAsync`, `AnyAsync`, `AllAsync`, `GetQueryAsync`.
  - Accepts `Expression<Func<TEntity, bool>>`, `ISpecification<TEntity>`, or `Action<ISpecificationBuilder<TEntity>>`.
- Specification rules (from `docs/specifications.md`):
  - Conditional `OrderBy`/`Include` chains discard subsequent `ThenBy`/`ThenInclude` when the condition is `false`. Always continue with the returned builder.
  - `AllAsync(spec)` compares source vs matching cardinality in **one** SQL query (empty source returns `true`).
  - `PostProcessingAction` runs **once in memory** after DB materialization/pagination/projection; ignored by `Count`/`Any`/`All`.
  - `PageSpecification` requires positive `PageSize` and `PageNumber` and pages **source/parent entities** (be aware with `SelectMany`).

#### `RamshaService` (`Ramsha.Common.Application`)
Base class for application services:
- Lazy injected properties: `ServiceProvider`, `UnitOfWorkManager`, `Mediator` (`IRamshaMediator`), `CurrentUser` (`ICurrentUser`).
- UoW helpers: `UnitOfWork(action, isTransactional)`, `TransactionalUnitOfWork(action)`. Uses `TryBeginReserved(ActionUnitOfWorkReservationName, options)` when inside a reserved scope, otherwise `Begin(options)` + `CompleteAsync()`.
- Result helpers: `NoContent`, `Success()`, `Success(value)`, `Accepted(job)`, `NotFound(...)`, `Invalid(...)`, `Unauthenticated(...)`, `Forbidden(...)`, `InternalError(...)`.

#### `ContractsOptionsBase` (`Ramsha.Common.Contracts`)
- `ReplaceDto<TBaseDto, TTargetDto>()` / `GetReplacedDtoOrBase<TBaseDto>()` (falls back to base if unmapped or `null`).

---

### 3. `Ramsha.EntityFrameworkCore` & Providers

#### Builder Extensions
- `AddEntityFrameworkCore()`
- `AddEFPostgreSql()` (`Ramsha.EntityFrameworkCore.PostgreSql`) -> `options.UsePostgreSql(...)`
- `AddEFSqlServer()` (`Ramsha.EntityFrameworkCore.SqlServer`) -> `options.UseSqlServer(...)`
- `AddEFSqliteModule()` (`Ramsha.EntityFrameworkCore.Sqlite`) -> `options.UseSqlite(...)`

#### DbContext Base & Registration
```csharp
public class AppDbContext(DbContextOptions<AppDbContext> options)
    : RamshaEFDbContext<AppDbContext>(options), ISettingsManagementDbContext
{
    public DbSet<Setting> Settings => Set<Setting>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Configure module models BEFORE base.OnModelCreating when adding model types.
        modelBuilder
            .ConfigureIdentity<AppUser, RamshaIdentityRole<int>, int>()
            .ConfigurePermissions()
            .ConfigureSettingsManagement()
            .ConfigureTranslations();

        base.OnModelCreating(modelBuilder);
    }
}

services.AddRamshaDbContext<AppDbContext>(options =>
{
    options.AddDefaultRepositories(includeAllEntities: true);
    options.ReplaceDbContext<ISettingsManagementDbContext>();
});
```

#### Built-in SaveChanges Interceptors (auto-added by `EntityFrameworkCoreModule`)
- `EntityCreationInterceptor` — sets `CreationDate` (UTC) & `CreatedBy = currentUser.Id` on `Added` `IEntityCreation`.
- `EntityModificationInterceptor` — sets `LastUpdateDate` (UTC) & `UpdatedBy = currentUser.Id` on `Modified` `IEntityModification`.
- `SoftDeleteInterceptor` — intercepts `Deleted` `ISoftDelete`, sets `DeletionDate` (UTC) & `DeletedBy = currentUser.Id`, changes state to `Modified`.
- `CompanyOwnedInterceptor` & `BranchOwnedInterceptor` — enforce/populate org ownership when `OrganizationDataOptions.Enabled` is `true`.
- `DomainEventToUnitOfWorkInterceptor` — dispatches entity domain events to the current Unit of Work.

---

### 4. `Ramsha.UnitOfWork` & HTTP Request Unit of Work

- `IUnitOfWorkManager`: `Begin(UnitOfWorkOptions?, requiresNew)`, `TryBeginReserved(name, options)`, `Current`.
- `UnitOfWorkOptions`: `IsTransactional` (bool).
- **HTTP Request UoW Pipeline** (auto-wired by `Ramsha.AspNetCore`):
  ```text
  Exception handler -> Routing -> Request Unit of Work -> Authentication ->
  Organization context -> Authorization -> Endpoint (buffered for writes) ->
  Save -> Local events -> Save event changes -> Commit -> UoW callbacks ->
  Publish response -> Dispose & restore scope
  ```
- **Defaults by HTTP method:**
  - `GET`/`HEAD`/`OPTIONS`/`TRACE`: no transaction, unbuffered.
  - `POST`/`PUT`/`PATCH`/`DELETE` (non-read): transactional, single physical transaction, buffered response (default 8 MiB in-memory limit).
- Status `>= 400`, unhandled exception, or cancellation triggers **rollback** and discards buffered response headers/body.
- `OnCompleted` callback failure after commit does **not** roll back committed data.
- `DisableBuffering` is rejected on buffered write endpoints; use explicit streaming policy instead.

---

### 5. `Ramsha.LocalMessaging` (LiteBus Wrapper)

- Abstractions (`Ramsha.LocalMessaging.Abstractions`):
  - Commands: `IRamshaCommand`, `IRamshaCommand<TResult>`, `RamshaCommandHandler<TCommand[, TResult]>`.
  - Queries: `IRamshaQuery`, `IRamshaQuery<TResult>`, `RamshaQueryHandler<TQuery[, TResult]>`.
  - Events: `ILocalEventHandler<TEvent>`, `ILocalBus` (`Publish`, `PublishMany`, `LocalBusPublishOptions { ThrowIfNoHandler, Tags }`), `IUnitOfWorkLocalEventBus` (`UoWLocalEvent`).
  - Mediator: `IRamshaMediator.Send(...)` (propagates `CancellationToken`).
- Registration in module `Prepare`:
  ```csharp
  context.PrepareOptions<LocalMessagingOptions>(o =>
      o.AddMessagesFromAssembly<OrdersModule>());
  ```
- **Caveat:** LiteBus uses a static process-wide `MessageRegistryAccessor.Instance` — see **Testing Conventions & Gotchas** below.

---

### 6. `Ramsha.Caching` & `Ramsha.Caching.Redis`

- Builder: `ramsha.AddCaching()` (in-memory/L1+L2 `HybridCache`), `ramsha.AddRedisCaching()`.
- Interface: `IRamshaCache` (`RamshaCache` wraps `HybridCache`):
  - `SetAsync<T>(key, value, RamshaCacheEntryOptions?, tags?, ct)`
  - `GetOrCreateAsync<T>(key, factory, RamshaCacheEntryOptions?, tags?, ct)`
  - `RemoveAsync(key, ct)`
  - `RemoveByTagAsync(string tag, ct)` / `RemoveByTagAsync(IEnumerable<string> tags, ct)`
- Options (via `PrepareOptions<RamshaCachingOptions>`): `MaximumPayloadBytes` (default 10 MB), `MaximumKeyLength` (default 1024), `DefaultEntryOptions` (`Expiration` = 10s, `LocalCacheExpiration` = 5s).

---

### 7. `Ramsha.Files`

- Interfaces: `IFileStorage`, `IFileHandler` (`LocalFileStorage` default).
- Options (`RamshaFilesOptions`): `RootFilesPath` (default `"Files"`), `PublicRootFilesPath`, `BufferSize` (default `81920`).
- Rejects lexical path traversal, absolute paths, and directory symlinks escaping root; writes atomically via staging files.

---

### 8. `Ramsha.Localization` & Results

- Resource marker: `[ResourceName("App")] public class AppResource { }`.
- Registration:
  ```csharp
  services.Configure<RamshaLocalizationOptions>(options =>
  {
      options.Resources.Add<AppResource>()
          .Extend<RamshaResource>()   // Inherit built-in AR/EN error translations
          .SetPath("App");            // Relative to ResourcesPath ("Resources")
      options.SupportedLanguages = [new("ar", "ar"), new("en", "en")];
  });
  services.Configure<RamshaErrorLocalizationOptions>(options =>
  {
      options.ResourceType = typeof(AppResource);
  });
  ```
- Middleware: `app.UseRamshaRequestLocalization(...)` (before endpoints).
- Results (`RamshaResults.*`): `Success()`, `Success(value)`, `NoContent`, `Paged(list, pagedInfo)`, `Accepted(job)`, `NotFound(...)`, `Invalid(...)`, `Unauthenticated(...)`, `Forbidden(...)`, `InternalError(...)`, `Error(status, ...)`.
- `RamshaResultStatus` values map to HTTP codes (`OK`=200, `NoContent`=204, `Invalid`=400, `NotFound`=404, etc.).
- Localization rule: `null`/blank `Message` uses `Code` as the translation key; nonblank `Message` is preserved verbatim; missing translations fall back to `Code`.

---

### 9. `Ramsha.Settings`

- Define settings with `ISettingDefinitionProvider` & `ISettingDefinitionContext`:
  ```csharp
  public class AppSettingDef : ISettingDefinitionProvider
  {
      public void Define(ISettingDefinitionContext context)
      {
          context.Group("App", g =>
          {
              g.DisplayName(LocalizableString.Create<AppResource>("Settings:App"));
              g.Setting("App.PageSize", 25).ExposeToClient().UserEditable();
              g.Setting<string>("App.ApiKey").Encrypt().Providers(["G"]);
              g.Group("App.Nested", sub => { /* nested groups supported */ });
          });
      }
  }
  ```
- Register provider in `RamshaSettingsOptions.DefinitionProviders.Add<AppSettingDef>()`.
- Key interfaces: `ISettingResolver`, `ISettingDetailedResolver`, `IBatchSettingValueResolver`, `IClientSettingsReader`, `ISettingGroupReader`, `ISettingValueValidator`, `ISettingMutationGuard`, `ISettingChangeObserver`, `ISettingOptionsProvider`, `ISettingOptionsService`.

---

### 10. `Ramsha.Security` & `Ramsha.Authorization`

- `ICurrentUser`: `Id`, `Username`, `Email`, `FindClaim`, `GetClaims`, `GetAllClaims`, `GetRoles`, `IsAuthenticated()`, `IsInRole(role)`.
- `IPrincipalAccessor`: `Change(ClaimsPrincipal? | Claim | IEnumerable<Claim> | ClaimsIdentity)` returns `IDisposable` for scoped impersonation/testing.
- Permissions:
  - Define via `IPermissionDefinitionProvider` (`RamshaPermissionOptions.DefinitionProviders.Add<T>()`).
  - Protect endpoints via `[Authorize(Policy = MyPermissions.Group.Action)]`.
  - Check programmatically via `IPermissionChecker`.
- **Dynamic Claims** (live global role refresh on every authenticated request):
  - `IRamshaDynamicClaimsContributor` (`Order` ascending; Identity role replacement runs at `int.MaxValue`).
  - If you register a custom `IClaimsTransformation` **after** Ramsha modules, call `services.AddRamshaDynamicClaimsAuthentication()` again before `Build()`.
  - Configure `RamshaIdentityDynamicClaimsOptions` (`AuthenticationTypes`, `AdditionalRoleClaimTypes`).

---

### 11. `Ramsha.AspNetCore`, `Ramsha.AspNetCore.Mvc`, `Ramsha.AspNetCore.Authentication.Jwt`

- Host startup: `app.UseRamsha(useRamshaPipeline: true)` / `await app.UseRamshaAsync()`, `app.UseRamshaEndpoints(...)`, `app.UseRamshaRequestLocalization(...)`.
- Controllers: inherit `RamshaApiController` (or `RamshaControllerBase` / `RamshaController`):
  - Uses `HttpContext.RequestServices` (no `ServiceProvider` property).
  - Helpers: `RamshaResult(IRamshaResult)` -> `RamshaActionResult : ObjectResult`, `Query(IRamshaQuery)`, `Command(IRamshaCommand)`, `UnitOfWork(...)`, `TransactionalUnitOfWork(...)`.
  - Route attributes: `[CamelCaseControllerName]`, `[ControllerName("name")]`, `[ControllerRoutePrefix("prefix")]`.
  - Generic controllers: `mvcBuilder.AddGenericControllers(typeof(...))`.
- JWT Bearer helper:
  ```csharp
  services.AddAuthentication().AddRamshaJwt(options => { ... });
  // Or AddRamshaJwt(scheme, displayName, configureOptions)
  ```
  Chains any custom `options.Events.OnChallenge` handler.

---

## Ramsha Built-in Business Modules Reference

All module names, builder extensions, `ModelBuilder` helpers, type replacements, and routes come directly from `src/modules/`.

---

### 1. Module Matrix

| Module | `RamshaBuilder` Extension | `ModelBuilder` Helper | Notes |
| --- | --- | --- | --- |
| Account | `.AddAccount()` | — | Registration, reset password, confirm email (`RamshaAccountService`) |
| Account API Auth | `.AddAccountApiAuth()` | — | Cookie/session API login & logout (`RamshaAccountAuthErrorsCodes`) |
| Account JWT Auth | `.AddAccountJwtAuth()` | — | JWT authenticate, refresh, revoke + `ref_token` HttpOnly cookie |
| Account Web Auth | `.AddAccountWebAuth()` | — | MVC login view + external logins + anti-forgery |
| Identity | `.AddIdentity()` / `.AddIdentity(opts => ...)` | `.ConfigureIdentity<...>()` | Users, roles, dynamic global role claims, directory queries |
| Jwt | (pulled by `AccountJwtAuth`) | `.ConfigureJwt()` | `RamshaRefreshToken`, `RefreshTokenManager`, `IRefreshTokenRepository` |
| Organization | `.AddOrganization()` | `.ConfigureOrganization()` | Opt-in companies, company groups, branches, memberships |
| Organization.Identity | `.AddOrganizationIdentity()` | — | Bridges Identity users/roles with Organization |
| Organization.Permissions | `.AddOrganizationPermissions()` | — | Scoped company/branch permission resolution |
| Organization.Settings | `.AddOrganizationSettings()` | — | Company/branch-scoped effective settings |
| Permissions | `.AddPermissions()` | `.ConfigurePermissions()` | Permission grants, audit logs, bulk updates (`IPermissionsDbContext`) |
| SettingsManagement | `.AddSettingsManagement()` | `.ConfigureSettingsManagement()` | Persistent settings store & API (`ISettingsManagementDbContext`) |
| Translations | `.AddTranslations()` | `.ConfigureTranslations()` | Languages, DB translation overrides, editor & cache |

---

### 2. Account & Authentication (`src/modules/account/`)

#### Generic Controllers (`IMvcBuilder`)
- `AddAccountGenericControllers()` — exposes `RamshaAccountController<TRegisterDto>` (`[Area("account")]`):
  - `POST register` (runs inside `UnitOfWork`)
  - `POST reset-password`
  - `POST confirm-email`
- `AddAccountApiAuthGenericControllers()` — cookie/session login & logout:
  - `POST login` — maps `SignInResult` to `RamshaAccountAuthErrorsCodes` (`RequiresTwoFactor`, `IsLockedOut`, `IsNotAllowed`, `Default`).
  - `POST logout` — signs out and returns `204 NoContent`.
- `AddJwtAuthGenericControllers()` — JWT auth controller:
  - `POST authenticate` — verifies password, generates JWT, reuses active refresh token or creates a new one, sets HttpOnly/Secure `ref_token` cookie (`RamshaJwtAuthCookiesNames.RefreshToken`).
  - `POST refresh-token` — reads body or `ref_token` cookie; rejects missing/unknown/revoked/expired tokens; **always** loads current claims from the token owner (ignores `OldAccessToken` identity/roles).
  - `DELETE revoke-token` — revokes token (from param or cookie), optionally calls `SignOutAsync` (`autoSignout`), removes cookie.
- `AddWebAuthGenericControllers()` — MVC `Login` GET/POST with `RamshaLoginViewModel`, external logins, `LoginWith2fa` / `Lockout` redirects.

#### Customization
- Replace account service via `PrepareOptions<RamshaTypeReplacementOptions>(o => o.ReplaceAccountService<MyAccountService>())`.
- Configure `RamshaJwTValidationOptions` (`Issuer`, `Audience`, `SecurityKey`, `AccessTokenExpiration`).
- Configure `RamshaRefreshTokenOptions` (`Expiration`, `CookieOptions.SameSite`, `CookieOptions.Secure`).

---

### 3. Identity (`src/modules/identity/`)

#### Entity, Key & Service Replacement
Configure in `PrepareOptions<RamshaTypeReplacementOptions>` **before** `BuildServices`:
```csharp
ramsha.PrepareOptions<RamshaTypeReplacementOptions>(options =>
{
    options.ReplaceIdentityEntities<AppUser, RamshaIdentityRole<int>, int>();
    // Full overload: <TUser, TRole, TId, TUserRole, TRoleClaim, TUserClaim, TUserLogin, TUserToken>
    options.ReplaceIdentityUserService<AppUserService>();
    options.ReplaceIdentityRoleService<AppRoleService>();
});
```
In your DbContext `OnModelCreating`:
```csharp
modelBuilder.ConfigureIdentity<AppUser, RamshaIdentityRole<int>, int>();
```

#### API Routes & Authorization
- Users (`UsersController`, `[Authorize(Policy = IdentityPermissions.Users.*)]`):
  - `GET query` / `GET ~/api/identity/users/query`, `GET {id}`, `GET`, `POST`, `PUT {id}`, `DELETE {id}`
  - Roles: `POST/DELETE {id}/roles/{roleName}`, `PUT/GET {id}/roles`
  - Account actions: `POST {id}/password/change`, `POST {id}/password/set`, `POST {id}/email/set`, `POST {id}/username/set`, `POST {id}/lockout`, `POST {id}/unlock`
- Roles (`RolesController`, `[Authorize(Policy = IdentityPermissions.Roles.*)]`):
  - `GET`, `GET {id}`, `POST`, `PUT {id}`, `DELETE {id}`

#### Dynamic Claims Options (`Ramsha.Identity.Shared`)
- `RamshaIdentityDynamicClaimsOptions.AuthenticationTypes` (exact `ClaimsIdentity.AuthenticationType` values; empty = all authenticated identities).
- `RamshaIdentityDynamicClaimsOptions.AdditionalRoleClaimTypes` (e.g. `"legacy-role"`).
- Soft-deleted users never retain roles even if global soft-delete filters are disabled.

---

### 4. Jwt (`src/modules/jwt/`)

- Entity: `RamshaRefreshToken : Entity<long>` — `UserId`, `Token`, `ExpiresOn`, `CreatedOn`, `RevokedOn` all have **`internal set`**.
  - Always create/revoke via `RefreshTokenManager.CreateAsync(userId, token, expiresOn)` and `RefreshTokenManager.RevokeAsync(token)`.
  - Computed flags: `IsExpired`, `IsRevoked`, `IsActive` (`!IsRevoked && !IsExpired`).
- Repository: `IRefreshTokenRepository.GetAllActiveForUser(userId)` returns only `RevokedOn == null && ExpiresOn > DateTime.UtcNow`.
- Connection string constant: `JwtDbContextConstants.ConnectionStringName`.
- EF mapping: `modelBuilder.ConfigureJwt()`.

---

### 5. Organization (`src/modules/organization/`)

- **Opt-in:** Add `.AddOrganization()` (plus optionally `.AddOrganizationIdentity()`, `.AddOrganizationPermissions()`, `.AddOrganizationSettings()`).
- **Preferred replacement pattern:** Separate `AppOrganizationDbContext : RamshaEFDbContext<AppOrganizationDbContext>, IOrganizationDbContext` with `modelBuilder.ConfigureOrganization()` before `base.OnModelCreating`, registered via `options.ReplaceDbContext<IOrganizationDbContext>()`.
- **Scoped business entities:** Implement `ICompanyOwned` and/or `IBranchOwned`.
- **Endpoint requirement:** `[Authorize]` + `[OrganizationContext(OrganizationContextRequirement.Branch)]` (or `Company` / etc.).
- **Built-in routes:**
  - `/api/organization/companies` (CRUD, branches, main-branch, group, status)
  - `/api/organization/companies/{companyId:guid}/members` (candidates, branches, CRUD, access/preview, access)
  - `/api/organization/companies/{companyId:guid}/roles` (roles & members)
  - `/api/organization/companyGroups`
  - `/api/organization/organizationAccess`
  - `/api/organization/myOrganizationAccess`
  - `/api/organization/role-assignments`
- **Important:** RC/RCB organization memberships are **separate** from global Identity roles.

---

### 6. Permissions (`src/modules/permissions/`)

- Enable with `.AddPermissions()`.
- Contract replacement: `options.ReplaceDbContext<IPermissionsDbContext>()` (both `IPermissionRepository` and `IPermissionAuditRepository` route to the same context and transaction).
- EF mapping: `modelBuilder.ConfigurePermissions()` (`Permissions` and `PermissionAuditLogs` tables).
- API route: `/api/permissions`.

---

### 7. SettingsManagement (`src/modules/settings-management/`)

- Enable with `.AddSettingsManagement()`.
- Contract replacement: `options.ReplaceDbContext<ISettingsManagementDbContext>()` (requires `DbSet<Setting> Settings => Set<Setting>();`).
- EF mapping: `modelBuilder.ConfigureSettingsManagement()`.
- Controller: `SettingsController` (`[Authorize]`, `[SettingsApiExceptionFilter]`, `NoStore` cache) — `GET`, `DELETE {settingName}`, etc.

---

### 8. Translations (`src/modules/translations/`)

- Enable with `.AddTranslations()`.
- EF mapping: `modelBuilder.ConfigureTranslations()`.
- Controllers (both `NoStore`, protected by `TranslationsPermissions.*`):
  - `LanguagesController`: `GET` (paged), `POST`, `GET by-culture/{culture}`, `DELETE by-culture/{culture}`, etc.
  - `TranslationsController`: `GET resources`, `GET` (paged), `GET editor`, etc.
- DB overrides layer on top of embedded/JSON resource files while respecting `RamshaLocalizationOptions` precedence.

---

## Ramsha Testing Conventions & Gotchas

### 1. Test Solution Layout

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

### 2. Proven Test Patterns

#### A. Real SQLite persistence test (EF Core + Ramsha UoW)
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

#### B. Standalone `ServiceCollection` test calling `AddRamsha`
Always register `IConfiguration` first:
```csharp
var services = new ServiceCollection();
services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
services.AddRamsha(r => r.AddModule<MyModule>());
```

#### C. LocalMessaging (LiteBus) test
Share one `ServiceProvider` across the test class using `IClassFixture<MessagingFixture>` (see gotcha #2 below).

#### D. Controller unit tests (`RamshaApiController` vs MVC `Controller`)
- `RamshaApiController` / `RamshaControllerBase` reads `Mediator`, `UnitOfWorkManager`, and `GlobalQueryFilterManager` from **`HttpContext.RequestServices`** — it has **no** `ServiceProvider` property.
- MVC `Controller.View(...)` (e.g. `Account.Auth.WebAuth`) requires `TempData = new TempDataDictionary(httpContext, Mock.Of<ITempDataProvider>())` and `Url = urlHelperMock` when not running through `WebApplicationFactory`.
- `RamshaActionResult` inherits `ObjectResult`; on error, `Value` is `RamshaActionResultError` (with `.Code`, `.Message`, `.Errors`). Assert exact `StatusCodes.Status*` and `RamshaResultStatus.*`.

#### E. Clean async isolation tests
Never use `await Task.Delay(...)` to coordinate tasks — use paired `TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)` signals for deterministic execution.

---

### 3. Common Ramsha Gotchas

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

For deep design notes on specific features, also check `docs/` in the repo root (e.g. `docs/http-unit-of-work.md`, `docs/results.md`, `docs/specifications.md`, `docs/organization.md`, `docs/settings.md`, `docs/translations.md`, `docs/identity-dynamic-claims.md`, `docs/permissions-api.md`).
