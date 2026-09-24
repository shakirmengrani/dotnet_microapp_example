using brokerage.core;
using brokerage.core.jwt;
using brokerage.resilientengine.BackgroundServices;
using brokerage.resilientengine.Engine;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);
var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Postgres") 
    ?? builder.Configuration.GetConnectionString("Postgres");

builder.Services.AddEndpointsApiExplorer();

// 1. Add Bearer Token Support to Swagger
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Brokerage Core API",
        Version = "v1"
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter your raw JWT token."
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

// 2. Dynamic Module Discovery & Assembly Resolution
string addonsPath = Environment.GetEnvironmentVariable("ADDONS_PATH") ?? "/app/addons";
var addonLoader = new AddonModuleLoader(addonsPath);

// Register addon services into DI
addonLoader.DiscoverAndRegisterModules(builder.Services, builder.Configuration);
builder.Services.AddSingleton(addonLoader);

// 3. Register PostgreSQL Database (Injects AddonModuleLoader to apply module entities in OnModelCreating)
builder.Services.AddDbContext<Database>((serviceProvider, options) =>
{
    options.UseNpgsql(connectionString, (opt) =>
    {
     opt.MigrationsHistoryTable("__EFMigrationsHistory", "suppressed");
    });
});

// Forward base DbContext to concrete Database for ResilientDelegateEngine
builder.Services.AddScoped<DbContext>(sp => sp.GetRequiredService<Database>());

// 4. Register Resilient Engine Infrastructure
builder.Services.AddScoped<ResilientDelegateEngine>();
builder.Services.AddHostedService<WorkflowRecoveryService>();

var app = builder.Build();

// 5. Apply JWT Verification Middleware
app.UseBrokerageJwtVerification();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Core Root Endpoint
app.MapGet("/", () => $"Brokerage Core Active. Installed modules count: {addonLoader.LoadedModules.Count}");

// 6. Map Module Endpoints & Register Engine Workflows
addonLoader.MapAndRegisterWorkflows(app, app.Services);

app.Run();