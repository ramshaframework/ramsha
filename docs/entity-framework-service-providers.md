# EF Core internal service-provider reuse

Ramsha's DbContext options factory now registers a context-independent
`RamshaDbContextOptionsExtension`. Previously, the registered extension was closed
over `TDbContext`; EF therefore treated otherwise compatible options for different
context types as distinct internal-service configurations. Applications with many
module DbContexts could exceed EF's service-provider warning threshold during
initialization.

The existing `AddAbpDbContextOptionsExtension<TDbContext>()` registration method
and public `RamshaDbContextOptionsExtension<TDbContext>` type remain available.
The registration method now installs the non-generic marker; the generic type is
a compatibility wrapper. No provider caching is disabled, no warnings are
suppressed, and EF remains responsible for separating genuinely incompatible
service configurations. EF's model cache still distinguishes context types.

## Consumer upgrade

- Rebuild/publish the corrected `Ramsha.EntityFrameworkCore` package and update the
  ERP's package reference to that build (plus compatible Ramsha packages as needed).
- If consuming project references, rebuild the framework and ERP together.
- Restart the ERP so it loads the corrected assembly.
- No database migration, DbContext consolidation, or Settings resolver changes
  are required for this fix.

If `ManyServiceProvidersCreatedWarning` persists after the upgrade, inspect custom
DbContext configuration for newly allocated logger factories, singleton
interceptors, data sources, or other EF singleton-affecting options. This fix
removes the context-generic marker as a cause; it does not mask other causes.
Do not make request-dependent interceptors singleton as a workaround.

## Regression coverage

`EntityFrameworkServiceProviderTests` exercises the real Ramsha options factory
with SQLite and a shared application service provider:

- 25 distinct closed DbContext types reuse EF singleton infrastructure while
  retaining distinct, correctly mapped models.
- 30 creations of the same context across scopes reuse infrastructure and model.
- An explicit replacement of an EF service still receives different infrastructure.
- The existing registration signature and public generic compatibility type remain
  usable; repeated registration installs only one shared marker.

The warning is explicitly configured to throw in the regression tests. The tests
only construct/read models and services; they do not create databases or apply
migrations.
