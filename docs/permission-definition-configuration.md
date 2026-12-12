# Configure existing permission definitions without redefining them

The existing APIs are unchanged: `context.Group(...)`,
`PermissionGroupBuilder.Permission(...)`, `PermissionBuilder.Children(...)`, and
both `ChildPermissionBuilder.Add(...)` / `.Permission(...)` retain their signatures
and behavior. There is no required rename to AddGroup/AddPermission.

Two optional operations are added to `IPermissionDefinitionContext`:

```csharp
void ConfigureGroup(string name, Action<PermissionGroupBuilder> configure);
void ConfigurePermission(string name, Action<PermissionBuilder> configure);
```

The normal definition store supports both. Default interface implementations throw
`NotSupportedException`, allowing existing custom contexts to continue implementing
only `Group` without silently ignoring requested customizations. A custom definition
store/context must implement the deferred lifecycle itself to support these operations.

## ERP: add Departments to Ramsha's Organization group

```csharp
using Ramsha.Authorization;
using Ramsha.Localization.Abstractions;
using Ramsha.Organization.Shared;

public sealed class AppOrganizationPermissionDefinitionProvider
    : IPermissionDefinitionProvider
{
    public void Define(IPermissionDefinitionContext context)
    {
        context.ConfigureGroup(OrganizationPermissions.GroupName, group =>
        {
            group.Permission("organization:departments")
                .DisplayName(LocalizableString.Create<AppOrganizationUiResource>("Departments"))
                .WithProviders(["U", "R", "UC", "UCB", "RC", "RCB"])
                .Children(children =>
                {
                    children.Permission("organization:departments:create")
                        .WithProviders(["U", "R", "UC", "UCB", "RC", "RCB"]);
                    children.Permission("organization:departments:update")
                        .WithProviders(["U", "R", "UC", "UCB", "RC", "RCB"]);
                });
        });

        context.ConfigurePermission(OrganizationPermissions.Companies.Default, permission =>
        {
            permission.DisplayName(
                LocalizableString.Create<AppOrganizationUiResource>("Companies"));
        });
    }
}
```

`AppOrganizationUiResource` is an application-owned resource, registered by ERP.
Prefer the application's permission constants over literals. The explicit provider
list above is an example business choice, not a required policy; select eligibility
for each ERP operation deliberately. Scoped providers require the corresponding
optional runtime integration. Register this application provider once and activate
Organization.Contracts so the original Organization group exists. Do not copy its
built-in permissions or call `Group("organization", ...)` a second time.

This produces one `organization` group containing both framework and ERP permissions.
It does not change permission names, migrate grants, or grant access to anyone.

## Deferred build lifecycle

1. All registered providers execute `Define` using the existing definition context.
2. Group configurations run in registration order against the completed groups.
3. Permission configurations run against roots or arbitrarily nested children,
   including permissions added during group configuration.
4. A permission callback may add children using the existing `Children` builder.
   Configurations targeting those children can be registered earlier: unresolved
   callbacks are retried after other callbacks have introduced their targets.
5. The complete graph is checked for duplicate permission names and cycles before
   even group-only reads publish it. The store's existing lazy caches are retained;
   configurations run once during definition construction, not on every request.

Missing targets fail explicitly and do not create implicit groups/permissions.
Reentrant registration of further Group/Configure operations from a deferred callback
is rejected; register those operations in `Define`, and use the supplied builders
inside callbacks. Deferred callbacks execute within the definition provider scope.
Do not capture request-specific state in definitions.

For the same resolvable target, callback registration order is preserved; repeated
DisplayName/Description setters use the last applied value. If multiple providers
intentionally customize the same property, register them in the intended order.
Target discovery is independent of whether the defining provider was registered
before or after its customizer; conflicting property customizations are not order-free.

`ConfigurePermission` uses the existing PermissionBuilder rather than a separate
eligibility API. Its existing `WithProviders` method **adds** provider names; it does
not replace or clear the original list. No implicit eligibility replacement, rename,
move, delete, or immutable-model redesign is introduced by this additive change.
Group/permission names are not exposed for renaming through these builders.
The legacy mutable definition properties remain available for compatibility.

DisplayName/Description support either strings or LocalizableString, exactly as on
new definitions. LocalizableString is resolved at response time; do not store a
request-culture-specific translation in the cached definition.

Permissions remain independent: parent grants do not grant children; children do
not inherit provider restrictions. Group/permission identity comparisons are exact
and case-sensitive. Duplicate definitions still fail, with the offending name and
an instruction to use ConfigureGroup/ConfigurePermission instead. No database
migration, new permission source, seeding change, or HTTP endpoint is required.
