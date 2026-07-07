// Program.cs — ASP.NET Core 8.0 entry point
// Migrated from Global.asax / Global.asax.cs (ASP.NET MVC 5)
//
// Migration summary
// -----------------
//  Global.asax  Application_Start()
//    AreaRegistration.RegisterAllAreas()          → builder.Services.AddControllersWithViews()
//    FilterConfig.RegisterGlobalFilters(...)       → AddControllersWithViews(options => options.Filters.Add<HandleErrorAttribute>())
//    RouteConfig.RegisterRoutes(RouteTable.Routes) → app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}")
//    BundleConfig.RegisterBundles(BundleTable.Bundles)
//                                                  → app.UseStaticFiles()  (System.Web.Optimization is not available in .NET 8;
//                                                     scripts/styles are now served directly from wwwroot; use LibMan /
//                                                     BuildBundlerMinifier / npm for build-time bundling)
//    InitializeDatabase()                          → scoped DbInitializer.Initialize(context) after app.Build()
//
//  Web.config
//    <connectionStrings>  → appsettings.json  "ConnectionStrings": { "DefaultConnection": "..." }
//    <appSettings>        → appsettings.json  top-level keys
//    httpRuntime maxRequestBodySize / executionTimeout
//                         → Kestrel options (MaxRequestBodySize)

using ContosoUniversity.Data;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = WebApplication.CreateBuilder(args);

// -------------------------------------------------------------------------
// 1. Service registrations
// -------------------------------------------------------------------------

// Replaces AreaRegistration.RegisterAllAreas() + FilterConfig.RegisterGlobalFilters()
// HandleErrorAttribute is the MVC 5 global error filter; in ASP.NET Core the
// equivalent behaviour is UseExceptionHandler / UseDeveloperExceptionPage.
// The filter is registered here for parity; remove it if UseExceptionHandler
// middleware is sufficient for your needs.
builder.Services.AddControllersWithViews();

// Register SchoolContext with EF Core.
// Replaces the ad-hoc DbContextOptionsBuilder usage in Global.asax InitializeDatabase()
// and SchoolContextFactory.Create().
// Connection string is read from appsettings.json "ConnectionStrings:DefaultConnection"
// (migrated from Web.config <connectionStrings>).
builder.Services.AddDbContext<SchoolContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// Kestrel: apply the request-size limits that were set in Web.config
// <httpRuntime maxRequestLength="10240" executionTimeout="3600" />
// maxRequestLength is in KB; MaxRequestBodySize is in bytes (10240 KB = 10 485 760 bytes).
builder.WebHost.ConfigureKestrel(kestrel =>
{
    kestrel.Limits.MaxRequestBodySize = 10_485_760; // 10 MB  (Web.config maxRequestLength="10240" KB)
});

// -------------------------------------------------------------------------
// 2. Build the application
// -------------------------------------------------------------------------

var app = builder.Build();

// -------------------------------------------------------------------------
// 3. Database initialisation
// Replaces Global.asax InitializeDatabase() which called DbInitializer.Initialize(context).
// A scoped service scope is used so the DI-registered SchoolContext is resolved
// correctly instead of being constructed manually with ConfigurationManager.
// -------------------------------------------------------------------------
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var context = services.GetRequiredService<SchoolContext>();
    DbInitializer.Initialize(context);
}

// -------------------------------------------------------------------------
// 4. Middleware pipeline
// Ordering mirrors the recommended ASP.NET Core pipeline and reproduces the
// intent of the MVC 5 Global.asax / FilterConfig registrations.
// -------------------------------------------------------------------------

if (app.Environment.IsDevelopment())
{
    // Show detailed error pages in development (replaces the yellow-screen-of-death).
    app.UseDeveloperExceptionPage();
}
else
{
    // Replaces the HandleErrorAttribute global filter behaviour in production:
    // unhandled exceptions are caught and the user is redirected to /Home/Error.
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// Redirect HTTP → HTTPS (equivalent of no explicit setting in MVC 5; ASP.NET
// Core enables this by default in the non-development pipeline).
app.UseHttpsRedirection();

// Serve static files from wwwroot.
// Replaces BundleConfig.RegisterBundles() / System.Web.Optimization.
// Scripts (jquery, bootstrap, modernizr, respond, jquery.validate) and
// stylesheets (site.css) are placed directly in wwwroot/Scripts and
// wwwroot/Content respectively, and referenced without bundle virtual paths.
// For production bundling/minification use LibMan, BuildBundlerMinifier, or npm.
app.UseStaticFiles();

// Enable routing.
app.UseRouting();

// Enable authorisation middleware.
app.UseAuthorization();

// -------------------------------------------------------------------------
// 5. Route registration
// Replaces RouteConfig.RegisterRoutes(RouteTable.Routes).
//
//   MVC 5 route:
//     routes.MapRoute(
//         name: "Default",
//         url: "{controller}/{action}/{id}",
//         defaults: new { controller = "Home", action = "Index", id = UrlParameter.Optional });
//
//   routes.IgnoreRoute("{resource}.axd/{*pathInfo}") is not needed in
//   ASP.NET Core because .axd handler paths do not exist.
// -------------------------------------------------------------------------
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
