using Microsoft.EntityFrameworkCore;
using brokerage.Contract;
using brokerage.resilientengine.Configuration;

namespace brokerage.core;

public class Database : DbContext
{
    private readonly IEnumerable<IAppModule> _modules;

    public Database(DbContextOptions<Database> options, IEnumerable<IAppModule> modules) 
        : base(options)
    {
        _modules = modules;
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ConfigureResilientEngineEntities();
        // 🚀 Each module configures its own entity mappings onto the central DbContext
        foreach (var module in _modules)
        {
            module.ConfigureDbContext(modelBuilder);
        }
    }
}