namespace brokerage.core;

using System.Reflection;
using System.Runtime.Loader;
using brokerage.Contract;
using brokerage.resilientengine.Engine;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

public class AddonModuleLoader
{
    private readonly string _addonsPath;
    private readonly List<IAppModule> _loadedModules = new();
    private static bool _isResolverHooked = false;

    public IReadOnlyList<IAppModule> LoadedModules => _loadedModules.AsReadOnly();

    public AddonModuleLoader(string? addonsPath = null)
    {
        _addonsPath = addonsPath ?? Path.Combine(AppContext.BaseDirectory, "addons");
    }

    public void DiscoverAndRegisterModules(IServiceCollection services, IConfiguration configuration)
    {
        if (!Directory.Exists(_addonsPath))
        {
            Directory.CreateDirectory(_addonsPath);
            return;
        }

        // 1. Hook Assembly Resolver once to locate dependencies (e.g. BCrypt) in subfolders
        EnsureAssemblyResolverHooked();

        // 2. Discover module DLLs
        var dllFiles = Directory.GetFiles(_addonsPath, "*.dll", SearchOption.AllDirectories);

        foreach (var dll in dllFiles)
        {
            try
            {
                var assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(dll);
                
                // Safely extract types to prevent crash on non-module 3rd party DLLs
                Type[] types;
                try
                {
                    types = assembly.GetTypes();
                }
                catch (ReflectionTypeLoadException ex)
                {
                    types = ex.Types.Where(t => t != null).ToArray()!;
                }

                var moduleTypes = types.Where(t => 
                    typeof(IAppModule).IsAssignableFrom(t) && 
                    !t.IsInterface && 
                    !t.IsAbstract
                );

                foreach (var type in moduleTypes)
                {
                    // Avoid duplicate instantiation if same module DLL is scanned twice
                    if (_loadedModules.Any(m => m.GetType() == type)) continue;

                    var moduleInstance = (IAppModule)Activator.CreateInstance(type)!;
                    _loadedModules.Add(moduleInstance);
                }
            }
            catch (Exception ex)
            {
                // Skip non-.NET assemblies or native binaries gracefully
                Console.WriteLine($"[AddonLoader] Skipped file '{Path.GetFileName(dll)}': {ex.Message}");
            }
        }

        // 3. Phase 1 DI Registration: Register ALL module services first
        foreach (var module in _loadedModules)
        {
            module.ConfigureServices(services);
            services.AddSingleton(module);
        }
    }

    public void ConfigureDbContexts(ModelBuilder modelBuilder)
    {
        foreach (var module in _loadedModules)
        {
            module.ConfigureDbContext(modelBuilder);
        }
    }

    public void MapAndRegisterWorkflows(IEndpointRouteBuilder app, IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var engine = scope.ServiceProvider.GetRequiredService<ResilientDelegateEngine>();

        // Phase 2 Runtime Setup: Map endpoints and register workflow steps
        foreach (var module in _loadedModules)
        {
            try
            {
                module.MapEndpoints(app);
                module.RegisterWorkflowSteps(engine, serviceProvider);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[AddonLoader] Error configuring module {module.GetType().Name}: {ex.Message}");
            }
        }
    }

    private void EnsureAssemblyResolverHooked()
    {
        if (_isResolverHooked) return;

        AssemblyLoadContext.Default.Resolving += (context, assemblyName) =>
        {
            var matchingFile = Directory
                .GetFiles(_addonsPath, $"{assemblyName.Name}.dll", SearchOption.AllDirectories)
                .FirstOrDefault();

            return matchingFile != null ? context.LoadFromAssemblyPath(matchingFile) : null;
        };

        _isResolverHooked = true;
    }
}