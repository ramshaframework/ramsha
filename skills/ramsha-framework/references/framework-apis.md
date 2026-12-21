# Ramsha Framework APIs Reference

All names, namespaces, signatures, and patterns below come directly from `src/framework/`.

---

## 1. `Ramsha.Core`

### Bootstrapping & Modularity
- `services.AddRamsha(Action<RamshaBuilder>)` returns `IExternalRamshaEngine`.
- `RamshaBuilder`:
  - `AddModule<T>() where T : IRamshaModule` (deduplicates automatically).
  - `PrepareOptions<TOptions>(Action<TOptions>) where TOptions : class`.
- Lifecycle order per module (topologically sorted by `DependsOn<T>()`):
  1. `Register(RegisterContext)` — declare dependencies via `context.DependsOn<TModule>()`.
  2. `Prepare(PrepareContext)` / `PrepareAsync` — call `context.PrepareOptions<TOptions>(...)` before `BuildServices`.
  3. `BuildServices(BuildServicesContext)` / `BuildServicesAsync` — register DI services and read prepared options via `context.Services.ExecutePreparedOptions<TOptions>()`.
- Hooks: `IInitHookContributor`, `IShutdownHookContributor`, `IRamshaHooksManager`, `IServiceProviderHook`.

### Dependency Injection & Property Injection
- `[Injectable]` attribute (`ServiceKey` optional) marks properties for property injection when created via Ramsha's DI helpers (`sp.CreateInstanceWithPropInjection(type)`).
- Used on `RamshaEFDbContext<T>`, `RamshaService`, `RamshaCommandHandler`, `RamshaQueryHandler`.
- `IHostBuilder.UseRamshaServiceProvider(...)` installs Ramsha's custom service provider factory when needed.
- Note: `Ramsha.Autofac` was removed from the framework — use standard `Microsoft.Extensions.DependencyInjection` (optionally with `UseRamshaServiceProvider`).

### Type Replacement & `TypeList<T>`
- `RamshaTypeReplacementOptions`:
  - `ReplaceBase<TBase, TImpl>()` / `ReplaceBase(Type, Type)` — enforces assignability.
  - `Replace<TKey, TImpl>()` / `Replace(Type, Type)` — requires `TKey : IRamshaTypedKey`.
  - `GetOrSelf<T>()`, `GetOrNull<T>()`, `TryGet(Type, out Type?)`.
- `TypeList<TBase>`: ordered unique list enforcing `TBase` assignability (`TryAdd<T>()`, `Contains<T>()`, `IndexOf`).

### Organization Scope Contracts (neutral, live in `Ramsha.Core` under namespace `Ramsha.Common.Domain`)
- `ICurrentOrganization`, `ICompanyOwned` (`Guid? CompanyId`), `IBranchOwned` (`Guid? BranchId`)
- `IOrganizationScopeAccessValidator`, `IPermissionRevisionInvalidator`, `IGlobalOrganizationAccessSeeder`, `IUserFinder<Guid>`
- `[OrganizationContext(OrganizationContextRequirement.Branch | ...)]` attribute (`src/framework/Ramsha.Core/Organization/OrganizationContextAttribute.cs`).

---

## 2. `Ramsha.Common.Domain`, `Common.Application`, `Common.Contracts`

### Entities & Audit Interfaces (`Ramsha.Common.Domain`)
- `IEntity` (`object GetId()`), `IEntity<TId>`, `Entity`, `Entity<TId>`.
- `IEntityCreation` (`string? CreatedBy`, `DateTime CreationDate`).
- `IEntityModification` (`string? UpdatedBy`, `DateTime? LastUpdateDate`).
- `IAudit : IEntityCreation, IEntityModification`.
- `ISoftDelete` (`string? DeletedBy`, `DateTime? DeletionDate`).
- `EntityHelper.FindPrimaryKeyType(Type)` / entity type checks.
- Domain managers inherit `RamshaDomainManager` and are auto-registered by `CommonDomainModule`.

### Global Query Filters
- `IGlobalQueryFilterManager` / `IGlobalQueryFilterManager<TFilter>`:
  - `IsEnabled<TFilter>()`, `Disable<TFilter>()`, `Enable<TFilter>()` returning `IDisposable`.
  - Uses `AsyncLocal<GlobalQueryFilterState>` — each `Enable`/`Disable` swaps in a new `GlobalQueryFilterState` instance and restores the previous one on `Dispose()` (safe across `Task.Run` / `Task.WhenAll`).
- Default states configured via `GlobalQueryFilterOptions.DefaultStates[typeof(TFilter)] = new GlobalQueryFilterState(bool)`.
- `EntityFrameworkCoreModule` defaults `ISoftDelete` filter to **enabled (`true`)**.

### Connection Strings
- Decorate a DbContext with `[ConnectionString("MyName")]`.
- Configure `ConnectionStringsOptions` (`SetConnectionString`, `ConfigureAliases(a => a.Map("Identity", "Auth"))`).
- Lookup is case-insensitive with fallback to `"Default"` via `IConnectionStringResolver.ResolveAsync<T>()`.

### Repositories & Specifications
- `IRepository<TEntity, TKey>` / `IReadOnlyRepository`:
  - `AddAsync`, `DeleteAsync`, `FindAsync`, `GetListAsync`, `ReadOnlyListAsync`, `ReadOnlyAsync`, `GetPagedAsync`, `CountAsync`, `AnyAsync`, `AllAsync`, `GetQueryAsync`.
  - Accepts `Expression<Func<TEntity, bool>>`, `ISpecification<TEntity>`, or `Action<ISpecificationBuilder<TEntity>>`.
- Specification rules (from `docs/specifications.md`):
  - Conditional `OrderBy`/`Include` chains discard subsequent `ThenBy`/`ThenInclude` when the condition is `false`. Always continue with the returned builder.
  - `AllAsync(spec)` compares source vs matching cardinality in **one** SQL query (empty source returns `true`).
  - `PostProcessingAction` runs **once in memory** after DB materialization/pagination/projection; ignored by `Count`/`Any`/`All`.
  - `PageSpecification` requires positive `PageSize` and `PageNumber` and pages **source/parent entities** (be aware with `SelectMany`).

### `RamshaService` (`Ramsha.Common.Application`)
Base class for application services:
- Lazy injected properties: `ServiceProvider`, `UnitOfWorkManager`, `Mediator` (`IRamshaMediator`), `CurrentUser` (`ICurrentUser`).
- UoW helpers: `UnitOfWork(action, isTransactional)`, `TransactionalUnitOfWork(action)`. Uses `TryBeginReserved(ActionUnitOfWorkReservationName, options)` when inside a reserved scope, otherwise `Begin(options)` + `CompleteAsync()`.
- Result helpers: `NoContent`, `Success()`, `Success(value)`, `Accepted(job)`, `NotFound(...)`, `Invalid(...)`, `Unauthenticated(...)`, `Forbidden(...)`, `InternalError(...)`.

### `ContractsOptionsBase` (`Ramsha.Common.Contracts`)
- `ReplaceDto<TBaseDto, TTargetDto>()` / `GetReplacedDtoOrBase<TBaseDto>()` (falls back to base if unmapped or `null`).

---

## 3. `Ramsha.EntityFrameworkCore` & Providers

### Builder Extensions
- `AddEntityFrameworkCore()`
- `AddEFPostgreSql()` (`Ramsha.EntityFrameworkCore.PostgreSql`) -> `options.UsePostgreSql(...)`
- `AddEFSqlServer()` (`Ramsha.EntityFrameworkCore.SqlServer`) -> `options.UseSqlServer(...)`
- `AddEFSqliteModule()` (`Ramsha.EntityFrameworkCore.Sqlite`) -> `options.UseSqlite(...)`

### DbContext Base & Registration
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

### Built-in SaveChanges Interceptors (auto-added by `EntityFrameworkCoreModule`)
- `EntityCreationInterceptor` — sets `CreationDate` (UTC) & `CreatedBy = currentUser.Id` on `Added` `IEntityCreation`.
- `EntityModificationInterceptor` — sets `LastUpdateDate` (UTC) & `UpdatedBy = currentUser.Id` on `Modified` `IEntityModification`.
- `SoftDeleteInterceptor` — intercepts `Deleted` `ISoftDelete`, sets `DeletionDate` (UTC) & `DeletedBy = currentUser.Id`, changes state to `Modified`.
- `CompanyOwnedInterceptor` & `BranchOwnedInterceptor` — enforce/populate org ownership when `OrganizationDataOptions.Enabled` is `true`.
- `DomainEventToUnitOfWorkInterceptor` — dispatches entity domain events to the current Unit of Work.

---

## 4. `Ramsha.UnitOfWork` & HTTP Request Unit of Work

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

## 5. `Ramsha.LocalMessaging` (LiteBus Wrapper)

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
- **Caveat:** LiteBus uses a static process-wide `MessageRegistryAccessor.Instance` — see `references/testing-and-gotchas.md`.

---

## 6. `Ramsha.Caching` & `Ramsha.Caching.Redis`

- Builder: `ramsha.AddCaching()` (in-memory/L1+L2 `HybridCache`), `ramsha.AddRedisCaching()`.
- Interface: `IRamshaCache` (`RamshaCache` wraps `HybridCache`):
  - `SetAsync<T>(key, value, RamshaCacheEntryOptions?, tags?, ct)`
  - `GetOrCreateAsync<T>(key, factory, RamshaCacheEntryOptions?, tags?, ct)`
  - `RemoveAsync(key, ct)`
  - `RemoveByTagAsync(string tag, ct)` / `RemoveByTagAsync(IEnumerable<string> tags, ct)`
- Options (via `PrepareOptions<RamshaCachingOptions>`): `MaximumPayloadBytes` (default 10 MB), `MaximumKeyLength` (default 1024), `DefaultEntryOptions` (`Expiration` = 10s, `LocalCacheExpiration` = 5s).

---

## 7. `Ramsha.Files`

- Interfaces: `IFileStorage`, `IFileHandler` (`LocalFileStorage` default).
- Options (`RamshaFilesOptions`): `RootFilesPath` (default `"Files"`), `PublicRootFilesPath`, `BufferSize` (default `81920`).
- Rejects lexical path traversal, absolute paths, and directory symlinks escaping root; writes atomically via staging files.

---

## 8. `Ramsha.Localization` & Results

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

## 9. `Ramsha.Settings`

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

## 10. `Ramsha.Security` & `Ramsha.Authorization`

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

## 11. `Ramsha.AspNetCore`, `Ramsha.AspNetCore.Mvc`, `Ramsha.AspNetCore.Authentication.Jwt`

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
