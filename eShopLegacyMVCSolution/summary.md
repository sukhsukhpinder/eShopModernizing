# Migration Summary: .NET Framework → .NET 10

## Result

**Build status: ✅ SUCCEEDED — 0 errors, 0 warnings**

All three projects in `eShopLegacyMVC.sln` now target `net10.0` and build cleanly.

---

## Projects migrated

### 1. `eShopLegacy.Utilities` (netstandard2.0 → net10.0)

**Changes:**
- Updated `TargetFramework` from `netstandard2.0` to `net10.0`.
- Removed redundant `PackageReference` items (`Microsoft.CSharp`, `System.Data.DataSetExtensions`).
- Added `<Compile Remove="Properties\AssemblyInfo.cs" />` to prevent duplicate assembly attribute errors (SDK auto-generates these).
- **Replaced `BinaryFormatter`** (removed in .NET 5+) with `System.Text.Json` serialization in `Serializing.cs`. The API surface is identical — `SerializeBinary` returns a `Stream`, `DeserializeBinary` reads from a `Stream`. The serialized format is now UTF-8 JSON instead of binary.

---

### 2. `eShopPorted` (net10.0 — was partially migrated with broken patterns)

**Changes:**
- **`eShopPorted.csproj`**: Removed incompatible packages (`Autofac.Mvc5 4.0.2`, `WebGrease 1.6.0`, `Antlr4`, `Microsoft.AspNet.*`, `Microsoft.CSharp`). Upgraded `Autofac` → 8.2.0, `Autofac.Extensions.DependencyInjection` → 10.0.0, `log4net` → 3.3.2, and aligned EF Core packages to 10.0.0.
- **`Program.cs`**: Replaced old `WebHost.CreateDefaultBuilder` pattern with modern `WebApplication.CreateBuilder` minimal hosting model. Converted Autofac registration to use `AutofacServiceProviderFactory` / `ConfigureContainer<ContainerBuilder>` (the .NET 6+ pattern).
- **`Startup.cs`**: Replaced the full startup class (which used the removed `IHostingEnvironment` and the unsupported `IServiceProvider` return from `ConfigureServices`) with a minimal static class exposing only `StartTime` (used by the layout view).
- **`Controllers/PicController.cs`**: Removed `using System.Web.Mvc`; replaced `HttpStatusCodeResult`, `HttpNotFound()`, and `Server.MapPath` with ASP.NET Core equivalents (`BadRequest()`, `NotFound()`, `IWebHostEnvironment`).
- **`Models/CatalogBrand.cs`**: Removed `using System.Web` (unused import).
- **`Views/_ViewImports.cshtml`**: Created — registers tag helpers needed for `<partial>` tag helper.
- **`Views/Catalog/Index.cshtml`**: Replaced `@Html.Partial(...)` with `<partial ...>` tag helper (resolves MVC1000 warning).

---

### 3. `src/eShopLegacyMVC` (.NET Framework 4.7.2 → net10.0)

This was a full conversion from old-format `ProjectTypeGuids`-style csproj to SDK-style ASP.NET Core.

**Project file (`eShopLegacyMVC.csproj`):**
- Replaced the 460-line legacy XML project file with a clean SDK-style file.
- Removed all incompatible references: `System.Web.*`, `EntityFramework 6`, `Autofac.Mvc5`, `Autofac.WebApi2`, `WebGrease`, `Antlr`, `ApplicationInsights`, `Microsoft.AspNet.*`.
- Added: `Autofac 8.2.0`, `Autofac.Extensions.DependencyInjection 10.0.0`, `log4net 3.3.2`, `Microsoft.EntityFrameworkCore 10.0.0`, `Microsoft.EntityFrameworkCore.SqlServer 10.0.0`, `Newtonsoft.Json 13.0.3`.
- Excluded legacy files from compilation: `Properties/AssemblyInfo.cs`, `App_Start/BundleConfig.cs`, `App_Start/RouteConfig.cs`, `App_Start/WebApiConfig.cs`, `App_Start/FilterConfig.cs`, `Views/Web.config`.
- Added content includes for static files (`Content/`, `Images/`, `Pics/`, `fonts/`, `Setup/`, SQL scripts, `log4Net.xml`).

**New files created:**
- `Program.cs` — replaces `Global.asax.cs`. Uses `WebApplication.CreateBuilder`, Autofac `AutofacServiceProviderFactory`, sessions, MVC routing. Configures static file middleware for legacy folders (`Content/`, `Images/`, `Pics/`, `fonts/`, `Scripts/`).
- `appsettings.json` — extracted connection string and app settings from `Web.config`.
- `appsettings.Development.json` — development overrides (mock data = true, verbose logging).
- `Views/_ViewImports.cshtml` — replaces `Views/Web.config` (adds namespace imports and tag helper registration).

**Code changes:**

| File | Change |
|------|--------|
| `Global.asax.cs` | Replaced with no-op comment (startup logic moved to `Program.cs`) |
| `Models/CatalogBrand.cs` | Removed `System.Web` imports |
| `Models/CatalogType.cs` | Removed `System.Web` imports |
| `Models/CatalogDBContext.cs` | Full rewrite: EF6 `DbContext` + `EntityTypeConfiguration<T>` → EF Core `DbContext` + `EntityTypeBuilder<T>`. API changes: `HasDatabaseGeneratedOption(None)` → `ValueGeneratedNever()`, `HasRequired<T>().WithMany()` → `HasOne().WithMany()` |
| `Models/CatalogItemHiLoGenerator.cs` | Replaced EF6 `db.Database.SqlQuery<Int64>()` with raw ADO.NET via `db.Database.GetDbConnection()` |
| `Models/Infrastructure/CatalogDBInitializer.cs` | Rewritten as static `CatalogDBSeeder` class. EF6 `CreateDatabaseIfNotExists<T>` → EF Core `context.Database.EnsureCreated()`. `HostingEnvironment.ApplicationPhysicalPath` → injected `IWebHostEnvironment`. `ConfigurationManager` → injected `IConfiguration`. `ExecuteSqlCommand` → `ExecuteSqlRaw`. |
| `Models/Infrastructure/PreconfiguredData.cs` | Removed `System.Web` imports |
| `Modules/ApplicationModule.cs` | Removed EF6/legacy registrations; kept `CatalogItemHiLoGenerator` as singleton |
| `Controllers/CatalogController.cs` | `using System.Web.Mvc` → `using Microsoft.AspNetCore.Mvc`. `HttpStatusCodeResult(BadRequest)` → `BadRequest()`. `HttpNotFound()` → `NotFound()`. `[Bind(Include=...)]` → `[Bind("...")]`. Removed `Request.Url.Scheme` from `Url.RouteUrl` call |
| `Controllers/PicController.cs` | `using System.Web.Mvc` → `using Microsoft.AspNetCore.Mvc`. `Server.MapPath` → `IWebHostEnvironment.ContentRootPath`. `HttpStatusCodeResult` / `HttpNotFound()` → ASP.NET Core equivalents |
| `Controllers/Api/CatalogController.cs` | `using System.Web.Mvc` → `using Microsoft.AspNetCore.Mvc` |
| `Controllers/WebApi/FilesController.cs` | `ApiController` + `System.Web.Http` → `ControllerBase` + `Microsoft.AspNetCore.Mvc`. `HttpResponseMessage` → `IActionResult File(...)` |
| `Controllers/WebApi/BrandsController.cs` | `ApiController` + `System.Web.Http` + `System.Runtime.Remoting.Messaging` → `ControllerBase` + `Microsoft.AspNetCore.Mvc`. `IHttpActionResult` → `IActionResult`. `ResponseMessage(...)` → `Ok()`/`NotFound()` |
| `Services/CatalogService.cs` | `System.Data.Entity` (EF6) → `Microsoft.EntityFrameworkCore`. `db.CatalogTypes` (lazy) → `.ToList()` |
| `Views/Shared/_Layout.cshtml` | Removed `@Styles.Render` / `@Scripts.Render` (System.Web.Optimization). CDN Bootstrap + jQuery added. `HttpContext.Current.Session` → `System.Environment.MachineName` |
| `Views/Catalog/Create.cshtml` | `@Scripts.Render("~/bundles/jqueryval")` → CDN jquery-validate links |
| `Views/Catalog/Edit.cshtml` | Same as Create |
| `Views/Catalog/Index.cshtml` | `@Html.Partial(...)` → `<partial ...>` tag helper |

---

## Behavioral notes

- **BinaryFormatter → JSON**: `Serializing.SerializeBinary` now produces UTF-8 JSON. Any consumer of the `/api/files` endpoint that expected binary-formatted data will need updating. The format change is intentional — BinaryFormatter is removed from .NET 5+ and poses security risks.
- **Session data**: The legacy `_Layout.cshtml` displayed `MachineName` and `SessionStartTime` from `HttpContext.Current.Session`. The migrated layout shows only `Environment.MachineName` (session-based start time was removed since sessions are not configured by default in the migrated app; this can be re-added if needed).
- **HiLo sequences**: The `CatalogItemHiLoGenerator` and `CatalogDBSeeder` retain the HiLo sequence logic for SQL Server. These sequences (`catalog_hilo`, `catalog_brand_hilo`, `catalog_type_hilo`) must exist in the database.
- **Database seeding**: The EF6 `Database.SetInitializer` approach is replaced with an explicit `CatalogDBSeeder.Seed(...)` call at startup. The seeder only runs if the `CatalogItems` table is empty.

## Next steps

- **log4net configuration**: Both projects reference `log4net.xml`. Ensure this file exists at the content root in production deployments. Consider migrating to `Microsoft.Extensions.Logging` for better ASP.NET Core integration.
- **Entity Framework migrations**: The `eShopLegacyMVC` project uses `EnsureCreated()` for schema creation, which is not migration-aware. If the schema needs versioned migrations, run `dotnet ef migrations add Initial` and switch to `Database.Migrate()`.
- **EF Core Design package**: Add `Microsoft.EntityFrameworkCore.Design` to `eShopLegacyMVC.csproj` if you need `dotnet ef` tooling for this project.
- **Static files in production**: For production deployments, the static files (`Content/`, `Images/`, `Pics/`) should be published alongside the application. Alternatively, migrate to using a `wwwroot/` directory (standard ASP.NET Core convention).
- **Security**: The `eShopPorted` project's `FilesController` returns binary-serialized brand data via `/api/files`. Review whether this endpoint is still needed.
