using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;
using brokerage.resilientengine.Engine;

namespace brokerage.Contract;

public abstract class IAppModule
{
    public virtual string Name { get; } = "";
    public virtual string TechnicalName { get; } = ""; // e.g., "sale_management"
    
    // Register module-specific services (like DbContexts, Repositories)
    public virtual void ConfigureServices(IServiceCollection services){}
    
    // Register module-specific Minimal API endpoints
    public virtual void MapEndpoints(IEndpointRouteBuilder endpoints){}

    // 3. 🌟 NEW: Register module EF Core entity mappings into central DbContext
    public virtual void ConfigureDbContext(ModelBuilder modelBuilder) { }

    // 🌟 OPTIONAL: Default interface implementation (Empty by default)
    public virtual void RegisterWorkflowSteps(ResilientDelegateEngine engine, IServiceProvider serviceProvider)
    {
        // Addons don't have to implement this unless they want to participate 
        // in the step-delegation transaction loop.
    }
}