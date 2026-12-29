# JWT authentication configuration

Register JWT authentication and configure a secret supplied by the host:

```csharp
builder.Services.AddRamsha(ramsha => ramsha.AddAccountJwtAuth(options =>
{
    options.SecurityKey = builder.Configuration["Jwt:SecurityKey"]!;
    options.Issuer = "my-application";
    options.Audience = "my-api";
}));
```

The signing key must contain at least 32 UTF-8 bytes. Do not hard-code it in source or use a shared development key in production. Issuer and audience default to `RAMSHA_IDENTITY`; override them for each deployment when appropriate. Blank issuer/audience, a missing/short key, non-positive access-token expiration and negative clock skew are rejected. Options are validated when resolved and at host startup.

Access tokens default to one hour, HTTPS metadata is required by default, bearer-token storage is disabled, and clock skew is zero. `RequireHttpsMetadata`, `SaveToken`, and `ClockSkew` can be overridden explicitly. Bearer validation and token issuance use the same effective `RamshaJwTValidationOptions`, including standard `services.Configure<RamshaJwTValidationOptions>(...)` registrations. Refresh tokens default to 30 days; `RamshaRefreshTokenOptions.Expiration` must be positive, and cookie options must be valid.

The JWT module also registers the Identity ASP.NET Core and MVC dependencies. Configure Identity persistence and JWT refresh-token persistence separately as required by the host. Refresh-token rotation requires an atomic repository implementation; see [the regression notes](../tests/README.md).

Refresh tokens are rotated on every refresh and delivered in an HTTP-only cookie. `RamshaRefreshTokenOptions.ReturnRefreshTokenInResponse` is `false` by default, so the response never includes the refresh token; enable it only for clients that cannot rely on cookies, since returning the token in JSON exposes it to scripts and weakens XSS protection.

Refresh also checks the current owner’s sign-in eligibility (including configured email, phone and account confirmation), lockout and soft deletion before issuing tokens. An ineligible owner receives a 400 response without consuming the refresh token or setting a cookie; a temporarily locked or unconfirmed account can retry once eligible. A revoked or expired refresh token still requires signing in again.

## Refresh-token storage and migration

New refresh tokens are stored as `sha256:` followed by the uppercase hexadecimal SHA-256 digest of the UTF-8 bearer value. The raw value is returned only to the caller and is available on a newly issued in-memory entity for compatibility; reloaded entities expose the digest. A stored digest is not accepted as a bearer token. The existing `Token` column is reused, so no column rename is required, but hosts must add the model's unique index on `Token` and cleanup indexes on `ExpiresOn` and `RevokedOn` through their normal EF migration process. Resolve duplicate legacy bearer values before creating the unique index; do not deploy concurrent old and new writers during migration.

The EF repository accepts legacy plaintext tokens for existing sessions, prefers a matching digest if both forms exist, and upgrades a legacy token when it is rotated or revoked. The JWT persistence module also runs maintenance at startup and hourly by default to hash remaining legacy rows and remove expired or revoked rows older than seven days. Configure it with `services.Configure<RefreshTokenMaintenanceOptions>(...)` (`Enabled`, `RunOnStartup`, `Interval`, `Retention`, `BatchSize`). The service processes bounded batches and can be disabled if the host schedules `IRefreshTokenRepository.UpgradeLegacyTokensAsync` and `CleanupAsync` itself. Custom repositories can use the default hash-first lookup (with a legacy plaintext fallback) or override `FindByTokenAsync`; they must implement these maintenance methods, whose defaults do not perform migration or cleanup. Keep the raw-token lookup compatibility for existing clients, but never store new raw values.

For an existing database, add the indexes through the host’s EF migration (the sample does not register JWT persistence). The provider-neutral migration operations are:

```csharp
migrationBuilder.CreateIndex(name: "IX_RamshaRefreshTokens_Token",
    table: "RamshaRefreshTokens", column: "Token", unique: true);
migrationBuilder.CreateIndex(name: "IX_RamshaRefreshTokens_ExpiresOn",
    table: "RamshaRefreshTokens", column: "ExpiresOn");
migrationBuilder.CreateIndex(name: "IX_RamshaRefreshTokens_RevokedOn",
    table: "RamshaRefreshTokens", column: "RevokedOn");
```

If the host already manages a migration history for this table, generate and review the migration with that history, rather than applying these operations outside it. Before adding the unique index, check for duplicate stored values; for PostgreSQL, for example: `SELECT "Token", COUNT(*) FROM "RamshaRefreshTokens" GROUP BY "Token" HAVING COUNT(*) > 1;`. Resolve duplicates without exposing bearer values in logs, and stop old writers before starting data migration. The EF model itself does not rename or widen the existing `Token` column; if a host used a narrower column, widen it to at least 71 characters before migrating (the stored SHA-256 representation is 71 characters).

## Rate limits and security events

JWT login and refresh actions use an in-process fixed-window limiter. Defaults are 10 login attempts per client address and per normalized username per minute, and 30 refresh attempts per client address per minute. Rejections return HTTP 429 with `Retry-After`. Configure `JwtAuthRateLimitOptions` through `services.Configure<JwtAuthRateLimitOptions>(...)` or Ramsha's `PrepareOptions`; `Enabled = false` disables it. The limiter uses `HttpContext.Connection.RemoteIpAddress`; configure trusted forwarded-header middleware if the host is behind a proxy. Multiple application instances need a shared gateway limiter if a global quota is required.

Security events use stable `JwtAuthSecurityEvents` identifiers for failed authentication, rejected refresh, replay, revocation rejection and rate limiting. They log only operation/reason or partition metadata, never passwords, usernames or refresh-token values. Configure the host logger to retain these events as appropriate.
