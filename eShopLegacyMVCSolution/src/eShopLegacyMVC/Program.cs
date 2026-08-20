using Autofac;
using Autofac.Extensions.DependencyInjection;
using eShopLegacyMVC.Models;
using eShopLegacyMVC.Models.Infrastructure;
using eShopLegacyMVC.Modules;
using log4net;
using log4net.Config;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using System;
using System.IO;
using System.Reflection;

// Configure log4net
var logRepository = LogManager.GetRepository(Assembly.GetEntryAssembly());
var configFile = new FileInfo("log4Net.xml");
if (configFile.Exists)
{
    XmlConfigurator.Configure(logRepository, configFile);
}

var builder = WebApplication.CreateBuilder(args);

// Use Autofac as the DI container
builder.Host.UseServiceProviderFactory(new AutofacServiceProviderFactory());

bool useMockData = builder.Configuration.GetValue<bool>("UseMockData");

builder.Services.AddMvc(options => options.EnableEndpointRouting = false);

if (!useMockData)
{
    string connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
    builder.Services.AddDbContext<CatalogDBContext>(options =>
        options.UseSqlServer(connectionString));
}

builder.Services.AddSession();
builder.Services.AddHttpContextAccessor();

builder.Host.ConfigureContainer<ContainerBuilder>(containerBuilder =>
{
    containerBuilder.RegisterModule(new ApplicationModule(useMockData));
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler("/Home/Error");
}

// Serve static files from legacy folders
var contentRoot = app.Environment.ContentRootPath;

app.UseStaticFiles(); // serves from wwwroot if present

// Serve CSS from /Content
if (Directory.Exists(Path.Combine(contentRoot, "Content")))
{
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(Path.Combine(contentRoot, "Content")),
        RequestPath = "/Content"
    });
}

// Serve images from /images (lowercase, as referenced in views)
if (Directory.Exists(Path.Combine(contentRoot, "Images")))
{
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(Path.Combine(contentRoot, "Images")),
        RequestPath = "/images"
    });
}

// Serve product pictures from /Pics
if (Directory.Exists(Path.Combine(contentRoot, "Pics")))
{
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(Path.Combine(contentRoot, "Pics")),
        RequestPath = "/Pics"
    });
}

// Serve fonts
if (Directory.Exists(Path.Combine(contentRoot, "fonts")))
{
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(Path.Combine(contentRoot, "fonts")),
        RequestPath = "/fonts"
    });
}

// Serve scripts from /Scripts
if (Directory.Exists(Path.Combine(contentRoot, "Scripts")))
{
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(Path.Combine(contentRoot, "Scripts")),
        RequestPath = "/Scripts"
    });
}

app.UseRouting();
app.UseSession();

app.UseMvc(routes =>
{
    routes.MapRoute(
        name: "PicRoute",
        template: "items/{catalogItemId:int}/pic",
        defaults: new { controller = "Pic", action = "Index" });

    routes.MapRoute(
        name: "Default",
        template: "{controller=Catalog}/{action=Index}/{id?}");
});

// Seed database if not using mock data
if (!useMockData)
{
    using var scope = app.Services.CreateScope();
    try
    {
        var dbContext = scope.ServiceProvider.GetRequiredService<CatalogDBContext>();
        var hiLoGenerator = scope.ServiceProvider.GetRequiredService<CatalogItemHiLoGenerator>();
        var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var env = scope.ServiceProvider.GetRequiredService<IWebHostEnvironment>();
        CatalogDBSeeder.Seed(dbContext, hiLoGenerator, config, env);
    }
    catch (Exception ex)
    {
        var logger = LogManager.GetLogger(typeof(Program));
        logger.Error("Error seeding database", ex);
    }
}

app.Run();
