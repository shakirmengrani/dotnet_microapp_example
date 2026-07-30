using System.Reflection;
using System.Runtime.Loader;
using brokerage.resilientengine.Engine;
using brokerage.resilientengine.BackgroundServices;
using brokerage.Contract;
using Microsoft.EntityFrameworkCore;
using brokerage.core;

var builder = WebApplication.CreateBuilder(args);
var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Postgres") 
    ?? builder.Configuration.GetConnectionString("Postgres");

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// 1. Register PostgreSQL Database
builder.Services.AddDbContext<Database>((serviceProvider, options) =>
{
    options.UseNpgsql(connectionString, opt => opt.MigrationsHistoryTable("__EFMigrationsHistory", "suppressed"));

});

// 🌟 FIX: Forward base DbContext to concrete Database for ResilientDelegateEngine
builder.Services.AddScoped<DbContext>(sp => sp.GetRequiredService<Database>());

// 2. Register Resilient Engine Infrastructure
builder.Services.AddScoped<ResilientDelegateEngine>();
builder.Services.AddHostedService<WorkflowRecoveryService>(); // Runs recovery checks on startup

// 3. Dynamic Module Discovery & Registration
string addonsPath = Path.Combine(AppContext.BaseDirectory, "addons");
if (!Directory.Exists(addonsPath)) Directory.CreateDirectory(addonsPath);

var modules = new List<IAppModule>();
var dllFiles = Directory.GetFiles(addonsPath, "*.dll", SearchOption.AllDirectories);

foreach (var dll in dllFiles)
{
    try
    {
        var assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(dll);
        var moduleTypes = assembly.GetTypes()
            .Where(t => typeof(IAppModule).IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract);

        foreach (var type in moduleTypes)
        {
            var moduleInstance = (IAppModule)Activator.CreateInstance(type)!;
            modules.Add(moduleInstance);
            moduleInstance.ConfigureServices(builder.Services);
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Failed to load module from {dll}: {ex.Message}");
    }
}

// Register Modules as Singletons so they can be injected into DbContext/Engine if needed
foreach (var module in modules)
{
    builder.Services.AddSingleton(module);
}

var app = builder.Build();

// 4. Auto-apply Pending Database Migrations on Boot
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<Database>();
    db.Database.Migrate();
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Core Root Endpoint
app.MapGet("/", () => $"Brokerage Core Active. Installed modules count: {modules.Count}");

// ==========================================
// 5. ENGINE SEEDING & MODULE ENDPOINT MAPPING
// ==========================================

// 🌟 FIX: Use a dedicated Scope to safely resolve Scoped ResilientDelegateEngine
using (var scope = app.Services.CreateScope())
{
    var engine = scope.ServiceProvider.GetRequiredService<ResilientDelegateEngine>();

    foreach (var module in modules)
    {
        try
        {
            module.MapEndpoints(app);
            module.RegisterWorkflowSteps(engine, scope.ServiceProvider);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Failed to configure module {module.GetType().Name}: {ex.Message}");
        }
    }
}

app.Run();