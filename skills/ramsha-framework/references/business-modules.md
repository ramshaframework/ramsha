# Ramsha Built-in Business Modules Reference

All module names, builder extensions, `ModelBuilder` helpers, type replacements, and routes come directly from `src/modules/`.

---

## 1. Module Matrix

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

## 2. Account & Authentication (`src/modules/account/`)

### Generic Controllers (`IMvcBuilder`)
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

### Customization
- Replace account service via `PrepareOptions<RamshaTypeReplacementOptions>(o => o.ReplaceAccountService<MyAccountService>())`.
- Configure `RamshaJwTValidationOptions` (`Issuer`, `Audience`, `SecurityKey`, `AccessTokenExpiration`).
- Configure `RamshaRefreshTokenOptions` (`Expiration`, `CookieOptions.SameSite`, `CookieOptions.Secure`).

---

## 3. Identity (`src/modules/identity/`)

### Entity, Key & Service Replacement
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

### API Routes & Authorization
- Users (`UsersController`, `[Authorize(Policy = IdentityPermissions.Users.*)]`):
  - `GET query` / `GET ~/api/identity/users/query`, `GET {id}`, `GET`, `POST`, `PUT {id}`, `DELETE {id}`
  - Roles: `POST/DELETE {id}/roles/{roleName}`, `PUT/GET {id}/roles`
  - Account actions: `POST {id}/password/change`, `POST {id}/password/set`, `POST {id}/email/set`, `POST {id}/username/set`, `POST {id}/lockout`, `POST {id}/unlock`
- Roles (`RolesController`, `[Authorize(Policy = IdentityPermissions.Roles.*)]`):
  - `GET`, `GET {id}`, `POST`, `PUT {id}`, `DELETE {id}`

### Dynamic Claims Options (`Ramsha.Identity.Shared`)
- `RamshaIdentityDynamicClaimsOptions.AuthenticationTypes` (exact `ClaimsIdentity.AuthenticationType` values; empty = all authenticated identities).
- `RamshaIdentityDynamicClaimsOptions.AdditionalRoleClaimTypes` (e.g. `"legacy-role"`).
- Soft-deleted users never retain roles even if global soft-delete filters are disabled.

---

## 4. Jwt (`src/modules/jwt/`)

- Entity: `RamshaRefreshToken : Entity<long>` — `UserId`, `Token`, `ExpiresOn`, `CreatedOn`, `RevokedOn` all have **`internal set`**.
  - Always create/revoke via `RefreshTokenManager.CreateAsync(userId, token, expiresOn)` and `RefreshTokenManager.RevokeAsync(token)`.
  - Computed flags: `IsExpired`, `IsRevoked`, `IsActive` (`!IsRevoked && !IsExpired`).
- Repository: `IRefreshTokenRepository.GetAllActiveForUser(userId)` returns only `RevokedOn == null && ExpiresOn > DateTime.UtcNow`.
- Connection string constant: `JwtDbContextConstants.ConnectionStringName`.
- EF mapping: `modelBuilder.ConfigureJwt()`.

---

## 5. Organization (`src/modules/organization/`)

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

## 6. Permissions (`src/modules/permissions/`)

- Enable with `.AddPermissions()`.
- Contract replacement: `options.ReplaceDbContext<IPermissionsDbContext>()` (both `IPermissionRepository` and `IPermissionAuditRepository` route to the same context and transaction).
- EF mapping: `modelBuilder.ConfigurePermissions()` (`Permissions` and `PermissionAuditLogs` tables).
- API route: `/api/permissions`.

---

## 7. SettingsManagement (`src/modules/settings-management/`)

- Enable with `.AddSettingsManagement()`.
- Contract replacement: `options.ReplaceDbContext<ISettingsManagementDbContext>()` (requires `DbSet<Setting> Settings => Set<Setting>();`).
- EF mapping: `modelBuilder.ConfigureSettingsManagement()`.
- Controller: `SettingsController` (`[Authorize]`, `[SettingsApiExceptionFilter]`, `NoStore` cache) — `GET`, `DELETE {settingName}`, etc.

---

## 8. Translations (`src/modules/translations/`)

- Enable with `.AddTranslations()`.
- EF mapping: `modelBuilder.ConfigureTranslations()`.
- Controllers (both `NoStore`, protected by `TranslationsPermissions.*`):
  - `LanguagesController`: `GET` (paged), `POST`, `GET by-culture/{culture}`, `DELETE by-culture/{culture}`, etc.
  - `TranslationsController`: `GET resources`, `GET` (paged), `GET editor`, etc.
- DB overrides layer on top of embedded/JSON resource files while respecting `RamshaLocalizationOptions` precedence.
