# Configure existing setting definitions

The original `Group`, `Setting`, `Settings`, `GetGroup`, and `GetRootSetting` APIs
retain their names, signatures and ordinary provider-time behavior. Two additive
operations are available on `ISettingDefinitionContext`:

```csharp
void ConfigureGroup(string name, Action<SettingGroupDefinitionBuilder> configure);
void ConfigureSetting(string name, Action<SettingDefinitionBuilder> configure);
```

These defer their callbacks until all providers have executed `Define`. They do
not create missing targets implicitly or write setting values to any provider.
Existing custom contexts still compile without implementing the new operations;
default interface implementations throw NotSupportedException if they are used.
Custom stores/contexts must implement the deferred lifecycle to support them.

## Example: extend a framework group and customize an existing setting

```csharp
public sealed class AppSettingDefinitionProvider : ISettingDefinitionProvider
{
    public void Define(ISettingDefinitionContext context)
    {
        context.ConfigureGroup("Identity", group =>
        {
            group.Setting<bool>("ERP:Identity:RequireEmployeeLink", false)
                .DisplayName(LocalizableString.Create<AppIdentityUiResource>("RequireEmployeeLink"))
                .Providers(["G"]);
        });

        context.ConfigureSetting("ERP:Identity:RequireEmployeeLink", setting =>
        {
            setting.Description(
                LocalizableString.Create<AppIdentityUiResource>("RequireEmployeeLinkDescription"));
        });
    }
}
```

The names above illustrate application-owned extensions: use the actual group and
setting constants in your host. Activate the module that owns the original group,
register the application resource normally, and register this provider once.
Do not redefine the built-in group with a second `Group` call.

## Lifecycle and nested groups

1. Run all providers' `Define` methods.
2. Apply group callbacks. They can add settings and nested groups using the original
   builders. Newly added nested groups are indexed and available to callbacks even
   when the callback targeting a child was registered before the callback adding it.
3. Index root and grouped settings together and reject duplicate setting names.
4. Apply setting callbacks by exact name, including settings added in step 2.
5. Run the existing complete catalog validation: group hierarchy, default types,
   encrypted-setting constraints, setting options and names. Only then publish the
   catalog through the existing Lazy cache.

Groups implied by the legacy root-setting `GroupName` property remain supported
and can also be configured. `GetRootSetting` still looks only at root settings;
`GetGroup` still performs immediate lookup of groups registered so far. For a
cross-provider customization, prefer the deferred operations instead of depending
on immediate lookup order.

Missing targets fail explicitly with their names. Repeated callbacks for the same
available target apply in registration order; the last setter for a property wins.
Order intentional property overrides accordingly. Target discovery does not depend
on whether the original provider was registered first. Callbacks execute once per
catalog construction and remain inside the provider scope.

Register context operations in `Define`; use the supplied builder inside a deferred
callback. Reentrant registration of new context operations during callbacks is
rejected. Direct mutable definition access remains available for compatibility;
this change does not introduce an immutable-model redesign or a runtime edit API.

## Security and compatibility

- `ConfigureSetting` uses the existing SettingDefinitionBuilder: titles, descriptions,
  provider eligibility, client exposure, self-service eligibility, encryption flag
  and static/dynamic option metadata can be configured through its existing methods.
- `Providers(...)` **replaces** the setting's provider list, as before. The group-level
  `Providers(...)` retains its existing behavior: it fills only currently present
  direct settings whose provider lists are empty. It is not an inherited group policy.
- Settings marked encrypted cannot be client-visible, user-editable or contain a
  plaintext default. These constraints are checked after customizations.
- Adding options still validates through the existing rules; final catalog validation
  is also retained. A callback cannot publish an invalid option/default combination.
- Existing defaults are preserved unless changed through existing mutable APIs; this
  addition does not expose Name, ValueType or a new default setter through the builder.
- Changing the encryption flag is metadata configuration, not a conversion of values
  already stored in a database. Plan any required data conversion separately.
- No stored value is read, overwritten, reset or seeded by these APIs. No new endpoint,
  persistence table, migration or automatic permission grant is introduced.
- LocalizableString metadata remains culture-independent; labels are resolved by the
  existing response boundary. Do not capture request-specific localized values in
  these cached definitions.

Regression coverage: `tests/Ramsha.Tests/SettingDefinitionConfigurationTests.cs`.
