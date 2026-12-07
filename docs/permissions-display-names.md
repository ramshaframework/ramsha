# Permission display names

Permissions and their groups use the same deferred localization abstraction as Settings. Labels are
presentation metadata only: they never rename a permission/group or affect grants, provider restrictions,
parent-child authorization semantics or database rows.

```csharp
using Ramsha.Authorization;
using Ramsha.Localization.Abstractions;

public sealed class PosPermissionDefinitionProvider : IPermissionDefinitionProvider
{
    public void Define(IPermissionDefinitionContext context)
    {
        context.Group("Pos", group =>
        {
            group.DisplayName(LocalizableString.Create<PosResource>("Permissions:Pos"));
            group.Permission("Pos.Orders")
                .DisplayName(LocalizableString.Create<PosResource>("Permissions:Orders"))
                .Children(children =>
                {
                    children.Permission("Pos.Orders.Create")
                        .DisplayName(LocalizableString.Create<PosResource>("Permissions:Orders:Create"));
                });
        });
    }
}
```

Put keys in the owning resource's usual ar/en JSON files and register the resource using the existing
localization system. `ChildPermissionBuilder.Permission(...)` is a new fluent alternative; existing
`Add(...)` still returns `PermissionDefinition` unchanged, and can be wrapped in `new PermissionBuilder(...)`
when fluent configuration is desired. Child and grandchild labels are independent, not inherited.

Plain labels remain supported with `.DisplayName("Orders")` on group/permission builders. Definitions
retain `DisplayName` strings and optional `LocalizableDisplayName` references, matching Settings.
Switching builder overloads clears the previous mode. Existing optional string `description` parameters
remain supported; descriptions can also use deferred localization as shown below.

The existing endpoint:

```http
GET /api/permissions/definitions?culture=ar&ui-culture=ar
```

keeps its list shape and original fields (`name`, `groupName`, `description`, `providers`) and adds:
- `displayName`: the localized/literal permission label, or null if absent.
- `groupDisplayName`: the localized/literal group label, or null if absent.

The frontend should use `displayName ?? name` and `groupDisplayName ?? groupName`, keeping stable names
as keys and request parameters. Use `culture=en&ui-culture=en` to compare languages. Actual request
culture selection follows the host's localization middleware/providers and supported languages.
These are administrative endpoints, not public grants or a demo authentication bypass. All permission
management now requires authentication and the configured management authorizer; see
[permissions-management.md](permissions-management.md) for the default policy and host integration.

Names are resolved per response using the current UI culture and `IStringLocalizerFactory`, not when
the singleton definition store is created. Cached definitions are never mutated with translated text,
and only plain strings are serialized in DTOs. Existing provider expansion still copies allowlists.
Missing translations, or hosts without localization services, return the translation key. A host using
localization must register its resource correctly. Dynamic overrides use the existing resource loader
and invalidation mechanism; no separate permissions-label cache is added.

Authorization references only `Ramsha.Localization.Abstractions`, not the Translations/database/MVC
implementation. No new NuGet packages, endpoints, schema changes or migrations are required.

## SimpleAppDemo

The existing `products` group and permission in `PermissionDef` use AppResource keys:

```json
{
  "Permissions:ProductsGroup": "Product management",
  "Permissions:Products": "Products"
}
```

The Arabic resource contains the corresponding translations. Run the demo using its normal localization
setup and call `/api/permissions/definitions` from Scalar with ar/en culture query parameters. SettingsDemo
credentials are deliberately not accepted on permission endpoints; use the host's normal authorization
with the configured permission-management policy. The localization feature itself does not change grants.


## Localizable descriptions

Groups and individual permissions (including children/grandchildren) accept both string and deferred
descriptions, independently of their display names:

```csharp
context.Group("Pos", group =>
{
    group.Description(LocalizableString.Create<PosResource>("Permissions:Pos:Description"));
    group.Permission("Pos.Orders")
        .Description(LocalizableString.Create<PosResource>("Permissions:Orders:Description"))
        .Children(children => children.Permission("Pos.Orders.Create")
            .Description(LocalizableString.Create<PosResource>("Permissions:Orders:Create:Description")));
});
```

Add the keys to the resource's registered ar/en JSON files, for example `"Allows creating orders."` /
`"يسمح بإنشاء الطلبات."`. `.Description("literal")` remains available. `Permission(name, description)`
and `ChildPermissionBuilder.Add(name, description)` keep their existing signatures and string semantics.
Use the fluent `.Description(...)` method for localized text instead of passing it to those string parameters.

The existing `/api/permissions/definitions` endpoint resolves `description` into a string/null for each
permission, and now additionally returns `groupDescription` as a string/null. Resolve in the request's
current UI culture, with the same key fallback, no-catalog-mutation and string-only serialization
rules as display names. Group descriptions are independent of permission descriptions; nothing is
inherited. Unset descriptions remain null. Switching builder overloads clears the old mode.
`LocalizableDescription` stores deferred text separately from the compatible `Description` string
property; if both are assigned directly, deferred text wins.

SimpleAppDemo products labels and descriptions have AppResource ar/en keys. From Scalar compare:

```http
GET /api/permissions/definitions?culture=ar&ui-culture=ar
GET /api/permissions/definitions?culture=en&ui-culture=en
```

Description localization itself does not change identities, grants or provider restrictions and requires
no database migrations or extra dependency beyond the localization abstraction. For administration
security and the editor APIs, see [permissions-management.md](permissions-management.md).
