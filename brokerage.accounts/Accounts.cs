using brokerage.Contract;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace brokerage.accounts; // 👈 Updated Namespace

public class Accounts : IAppModule
{
    public override string Name => "Accounting & General Ledger Engine";
    public override string TechnicalName => "accounts";

    public override void ConfigureServices(IServiceCollection services)
    {
        services.AddScoped<AccountsService>();
        ServiceTypeRegistry.Register("AccountsService", typeof(AccountsService)); // Register the service in the registry
    }

    public override void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/accounting").WithTags("Accounting Core");

        group.MapGet("/coa", async (AccountsService service) =>
        {
            await service.SeedChartOfAccountsAsync();
            var coa = await service.GetChartOfAccountsAsync();
            return Results.Ok(coa);
        });

        group.MapPost("/journal", async (JournalEntry entry, AccountsService service) =>
        {
            return await service.PostJournalEntryAsync(entry);
        });
    }
}