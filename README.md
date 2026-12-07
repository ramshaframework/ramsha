# Ramsha-Framework

A modular .NET framework , designed for building scalable and maintainable applications with  modularity, and extensibility.

## Prerequisites

- .NET SDK 10.0 (download from [dotnet.microsoft.com](https://dotnet.microsoft.com/download))

### CLI Tool - Direct Download 
Download the latest Ramsha cli from [GitHub Releases](https://github.com/sulaimanmugahed/Ramsha-Framework/releases).

Place the executable in a directory included in your PATH, or run it directly.

## Quick Start

### Creating a New Application

Use the CLI tool to scaffold a new application:

```bash
ramsha new api MyApp -d
```

This creates a new ASP.NET Core API project with the Ramsha framework.

For full documentation and guides, visit the [Ramsha Framework Docs](https://ramshaframework.github.io/).


## License

This project is licensed under the MIT License - see the [LICENSE.txt](LICENSE.txt) file for details.

## Small sample and regression tests

See [Ramsha Notes](samples/Ramsha.Notes/README.md) for a small file-backed API
using the module system, chained local events and unit-of-work completion.
Run the [regression suite](tests/README.md) with .NET SDK 10.0:

```sh
dotnet test tests/Ramsha.Tests/Ramsha.Tests.csproj --configuration Release
```

See [permissions API](docs/permissions-api.md) for bulk assignment updates and
permission definition response semantics.

See [translations and localization](docs/translations.md) for language lifecycle,
resource precedence, administration policies, and the database upgrade note.

Settings configuration, management security and deployment/migration requirements: [Settings](docs/settings.md).
