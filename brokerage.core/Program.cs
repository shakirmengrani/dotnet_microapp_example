using System.Reflection;
using System.Runtime.Loader;
using brokerage.resilientengine.Engine;
using brokerage.resilientengine.BackgroundServices;
using brokerage.Contract;
using MongoDB.Driver;

var builder = WebApplication.CreateBuilder(args);
var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__MongoDb") ?? builder.Configuration.GetConnectionString("MongoDb");

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddSingleton<IMongoClient>(_ => new MongoClient(connectionString));
builder.Services.AddSingleton<IMongoDatabase>(sp => 
{
    var client = sp.GetRequiredService<IMongoClient>();
    return client.GetDatabase("brokerage_db");
});


// 🚀 Register the Resilient Engine Infrastructure
builder.Services.AddSingleton<ResilientDelegateEngine>();
builder.Services.AddHostedService<WorkflowRecoveryService>(); // Runs self-healing checks on startup

string addonsPath = Path.Combine(AppContext.BaseDirectory, "addons");
if (!Directory.Exists(addonsPath)) Directory.CreateDirectory(addonsPath);
var modules = new List<IAppModule>();
var dllFiles = Directory.GetFiles(addonsPath, "*.dll", SearchOption.AllDirectories);

dllFiles.ToList().ForEach(dll =>
{
    try
    {
        var assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(dll);
        var moduleTypes = assembly.GetTypes().Where(t => typeof(IAppModule).IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract);

        foreach (var type in moduleTypes)
        {
            if (typeof(IAppModule).IsAssignableFrom(type) && !type.IsAbstract)
            {
                var moduleInstance = (IAppModule)Activator.CreateInstance(type)!;
                modules.Add(moduleInstance);
                moduleInstance.ConfigureServices(builder.Services);
            }
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Failed to load module from {dll}: {ex.Message}");
    }
});



var app = builder.Build();

// ==========================================
// 3. ENGINE SEEDING LOOP (THE IMPORTANT PART)
// ==========================================

// Resolve the engine instance once the host container is built
var engine = app.Services.GetRequiredService<ResilientDelegateEngine>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();      // Generates the JSON file at /swagger/v1/swagger.json
    app.UseSwaggerUI();    // Generates the interactive UI web page at /swagger
}

// Core root route
app.MapGet("/", () => $"Brokerage Core Active. Installed modules count: {modules.Count}");

modules.ForEach(module =>
{
    try
    {
        module.MapEndpoints(app);
        module.RegisterWorkflowSteps(engine, app.Services);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Failed to configure module {module.GetType().Name}: {ex.Message}");
    }
});

app.Run();