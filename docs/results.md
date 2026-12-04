# Results and localized errors

Existing result constructors, factory methods, implicit conversions, `.Error`,
`.Succeeded`, and `RamshaActionResultError(RamshaErrorResult, HttpContext)` remain
available. Results are still ordinary records; constructing one does not resolve
services or freeze a request's culture.

## Configure the error resource

Choose the same resource type your application uses for its error codes:

```csharp
using Microsoft.Extensions.DependencyInjection;
using Ramsha;

services.Configure<RamshaErrorLocalizationOptions>(options =>
{
    options.ResourceType = typeof(AppResource);
});
```

The standard Ramsha core registration registers `IRamshaErrorLocalizer`.
For standalone use without the module bootstrapper:

```csharp
services.AddRamshaResultLocalization(options =>
    options.ResourceType = typeof(AppResource));
```

The localizer uses `IStringLocalizerFactory.Create(ResourceType)`, so it supports
Ramsha JSON/database resources and the standard Microsoft resource factory.
Register `AppResource` and its translations in your normal localization setup;
this option selects a resource, it does not register its files or definitions.
Configure request localization middleware before your controller endpoints so
`CurrentUICulture` reflects the request. No default application resource is guessed.

For example, put `Orders.NotFound` in your resource's Arabic and English translations,
then return an existing error factory just as before:

```csharp
return RamshaResults.NotFound(code: "Orders.NotFound");
```

`RamshaActionResult` (used by `RamshaControllerBase.RamshaResult`) and the global
exception handler localize messages when preparing a response:

- `null`, empty, and whitespace-only messages use **Code** as the translation key.
- A supplied nonblank message is preserved exactly; Code is never translated.
- The same rule applies to `NamedError.Message` when its Code is present.
- Missing/blank translations, no configured resource, or an unavailable translation
  store fall back to Code. Translation failures are logged without replacing the
  original error.
- The original error and field errors are not mutated; the response is a snapshot
  in the current request's UI culture. This also works for generic errors produced
  by the existing implicit conversion to `RamshaResult<T>`.

For another transport, background work, or a custom controller that returns raw
objects without `RamshaActionResult`, use the localizer explicitly:

```csharp
RamshaErrorResult localized = errorLocalizer.Localize(error);
// Or use a caller-supplied translator without DI:
RamshaErrorResult snapshot = error.WithLocalizedMessages(code => myLocalizer[code].Value);
```

Plain `JsonSerializer.Serialize(error)` does **not** resolve DI or localize messages.
No global result filter is added that would change custom controller envelopes.
`RamshaErrorException.ToResult()` now retains an omitted message as null instead
of exposing .NET's synthetic exception-type message, allowing response localization
using the existing `Status.ToString()` code. Explicit exception messages still win.

## Serialization and status fixes

- `.Error` remains a navigation property for callers, but is excluded from JSON,
  including when serialized through `IRamshaResult` or `IRamshaErrorResult`.
  It previously referred back to the same error and caused a JSON cycle.
- Record formatting no longer walks `.Error` either, avoiding recursion in
  logging or `ToString()`.
- Generic errors use the same MVC error envelope and context projection as
  non-generic errors. Success value unwrapping and `PagedInfo` headers are unchanged.
- `ForbiddenError` returns 403, not 404. Error records always report
  `Succeeded == false`; raw `NetworkError`/`Error` statuses no longer count as success.
  Existing custom success statuses >= 2000 remain supported. The Error factory
  also accepts the existing NetworkError/Error enum values rather than rejecting them.
- At HTTP boundaries, non-HTTP error statuses (0, 1, 999, etc.) map to 500.
  Valid HTTP error statuses are preserved; custom success statuses map to 200.
  The result's original domain Status is not mutated.

This fixes framework-owned self-references, not every possible object graph:
application payloads or `RamshaErrorContext.Source`, `Sender`, and `Data` can still
contain arbitrary cycles. Prefer acyclic DTOs. MVC's existing `IgnoreCycles` setting
and the exception handler's cycle handling remain unchanged; the MVC error envelope
continues omitting Source/Sender/Data. Exception diagnostics are still exposed by
existing handler behavior: review production disclosure separately. Interface
result deserialization is not implemented; use concrete transport DTOs for input.

## Regression tests

`tests/Ramsha.Tests/RamshaResultTests.cs` covers concrete/interface/generic JSON,
record formatting, status mapping, explicit and blank messages, named errors,
request culture/resource selection, translation-store failure, MVC projection,
success/paging compatibility, and exception responses.

```sh
dotnet test tests/Ramsha.Tests/Ramsha.Tests.csproj --configuration Release --filter FullyQualifiedName~RamshaResultTests
```
