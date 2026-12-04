# Regression suite

Run with .NET SDK 10.0 from the repository root:

```sh
dotnet test tests/Ramsha.Tests/Ramsha.Tests.csproj --configuration Release
```

The test project references the source projects (not published Ramsha packages).
Package versions are managed in `Directory.Packages.props`. Initial restore needs
access to NuGet.org. `.github/workflows/regression-tests.yml` runs this command on
Windows and Linux and uploads TRX results.

Coverage:

- JWT refresh: reject missing, unknown, revoked and expired tokens; never mint a
  replacement for an expired token; use current claims for the refresh owner,
  ignoring another user's signed old access token and removed roles; cookie flow.
- Local files: private/public round trips, overwrite protection, absolute paths,
  parent/sibling-prefix traversal, Unix case sensitivity and existing symlinks.
- Unit of work: stable IDs, draining events queued by handlers and subsequent
  saves, commit/callback ordering, handler/commit/callback failures, rollback and
  runaway event chains. Database/transaction collaborators here are test doubles.
- Notes sample: HTTP creation/read/audit, persistence across hosts, input
  validation, and 404s, using real local file storage and module registration.

Security compatibility note: `OldAccessToken` is retained in the JWT request DTO
but is no longer read to construct identity or roles. A valid refresh token is
sufficient; an expired one now requires signing in again. This patch does not
introduce refresh-token rotation or atomic replay detection.
