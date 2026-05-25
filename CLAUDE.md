# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Commands

**Build**
```bash
dotnet restore GrandNode.sln
dotnet build GrandNode.sln --configuration Release
```

**Login credentials** (stored in `.env`, gitignored)
- Storefront: https://localhost:5001
- Admin panel: https://localhost:5001/admin — email `admin@grandnode.com`, password `Admin1234!`

**First-time setup** — build module DLLs that `dotnet run` doesn't copy automatically (required once, or after module changes):
```bash
for mod in Grand.Module.Installer Grand.Module.Migration Grand.Module.ScheduledTasks; do
  dotnet publish src/Modules/$mod/$mod.csproj -c Debug \
    -o src/Web/Grand.Web/Modules/$mod --no-self-contained
done
```

**Run the web app (recommended)** — starts MongoDB via Podman, Vue dev server, and the .NET app:
```powershell
.\start-dev.ps1
```
Options: `-SkipMongo` (skip Podman MongoDB start), `-SkipVue` (skip Vue dev server).
App runs at **https://localhost:5001**. Requires Podman and Node.js installed.

**Run the web app manually** (requires MongoDB on `localhost:27017`)
```bash
dotnet run --project src/Web/Grand.Web
```

**Run all tests** (requires MongoDB — start first: `docker run -d -p 27017:27017 mongo`)
```bash
dotnet test GrandNode.sln
```

**Run a single test project**
```bash
dotnet test src/Tests/Grand.Business.Catalog.Tests/Grand.Business.Catalog.Tests.csproj
```

**Run via Docker**
```bash
docker run -d -p 27017:27017 --name mongodb mongo
docker run -d -p 80:8080 --name grandnode2 --link mongodb:mongo grandnode/grandnode2
```

## Architecture

GrandNode 2 is a multi-store e-commerce platform built on ASP.NET Core 10 + MongoDB. The solution is organized under `src/` into these top-level directories:

### Core (`src/Core/`)
Foundation libraries with no business logic:
- **`Grand.Domain`** — all entity classes; every entity inherits `BaseEntity` (which adds audit fields and `UserFields`) → `ParentEntity` (which holds the `string Id`)
- **`Grand.Data`** — `IRepository<T>` abstraction over MongoDB (`MongoRepository<T>`) and LiteDB; `DataSettingsManager` reads connection info at startup
- **`Grand.Infrastructure`** — startup pipeline, DI wiring, caching (`ICacheBase`), MediatR event definitions (`EntityInserted<T>`, `EntityUpdated<T>`, `EntityDeleted<T>`), plugin loader, module loader, AutoMapper bootstrap, type searcher
- **`Grand.Mapping`** — thin custom wrapper around AutoMapper; mapping profiles implement `IAutoMapperProfile`
- **`Grand.SharedKernel`** — shared constants, field size limits, base exceptions

### Business (`src/Business/`)
Domain services split by bounded context (Catalog, Checkout, Customers, Cms, Common, Marketing, Messages, Storage, Authentication). **`Grand.Business.Core`** holds all service interfaces, commands, queries, and DTOs — the other `Grand.Business.*` projects implement those interfaces. New features always start by defining an interface in `Grand.Business.Core`.

### Web (`src/Web/`)
- **`Grand.Web`** — customer-facing storefront; controllers delegate to MediatR handlers in `Features/Handlers/`; the `vueapp/` directory contains Vue.js components
- **`Grand.Web.Admin`** — admin panel
- **`Grand.Web.Vendor`** — vendor portal
- **`Grand.Web.Common`** — shared web infrastructure: middleware, filters, tag helpers, routing, work/store context setters
- **`Grand.Web.AdminShared`** / **`Grand.Web.Store`** — shared view resources

### Modules (`src/Modules/`)
Feature-flag-controlled assemblies loaded at runtime via `FeatureManagement` settings: `Grand.Module.Api` (REST API), `Grand.Module.Installer`, `Grand.Module.Migration`, `Grand.Module.ScheduledTasks`. Enable/disable in `appsettings.json` under `FeatureManagement`.

### Plugins (`src/Plugins/`)
Pluggable payment, shipping, tax, auth, and widget integrations. Each plugin implements `IPlugin` and is loaded by `PluginManager` as an MVC `ApplicationPart`. Plugin activation state is persisted in `App_Data/InstalledPlugins.cfg`.

### Tests (`src/Tests/`)
One MSTest project per business/infrastructure layer. Tests use `MongoDBRepositoryTest<T>` (an in-memory MongoDB-backed repository) and Moq. All tests require a real MongoDB instance on port 27017.

## Key Design Patterns

**Startup registration** — `StartupBase.ConfigureServices` uses `ITypeSearcher` to discover all `IStartupApplication` implementations across every loaded assembly (including plugins/modules) and calls them in `Priority` order. To register services for a new feature, implement `IStartupApplication`.

**CQRS via MediatR** — business operations are expressed as `IRequest`/`INotification`. Commands and queries live in `Grand.Business.Core/Commands` and `Grand.Business.Core/Queries`; handlers live in `Grand.Business.*` projects and `Grand.Web/Features/Handlers/`. Entity lifecycle events (`EntityInserted<T>`, etc.) are published through MediatR.

**Caching** — always go through `ICacheBase`. Cache keys are string constants defined per service. Invalidation is prefix-based; call `RemoveByPrefix` on mutation. In multi-server deployments Redis pub/sub propagates invalidation (`RedisPubSubEnabled`).

**Two REST APIs** — Backend API (admin, JWT) and Frontend API (storefront, JWT) are both optional modules configured in `appsettings.json` under `BackendAPI` / `FrontendAPI`. Scalar UI is available in Development at `/scalar/v1` and `/scalar/v2`.

**Database** — MongoDB is the default. LiteDB is available for lightweight/embedded scenarios (`Database:UseLiteDb: true`). The connection string is read from `ConnectionStrings:Mongodb` or `App_Data/dataSettings.json` (written by the installer).
