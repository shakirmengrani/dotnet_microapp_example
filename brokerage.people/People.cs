using brokerage.Contract;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;

namespace brokerage.people;

public class People : IAppModule
{
    public override string Name => "People & Contacts Module";
    public override string TechnicalName => "people";

    public override void ConfigureServices(IServiceCollection services)
    {
        // Register the business service into the DI container
        services.AddScoped<PeopleService>();
        ServiceTypeRegistry.Register("PeopleService", typeof(PeopleService)); // Register the service in the registry
    }

    public override void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/people").WithTags("People & Relationship Engine");

        // 1. FETCH ALL CONTACTS (Optional Broker Filter)
        group.MapGet("/", async (string? brokerId, PeopleService peopleService) =>
        {
            var contacts = await peopleService.GetAllContactsAsync(brokerId);
            return Results.Ok(contacts);
        });

        // 2. FETCH SINGLE CONTACT BY ID
        group.MapGet("/{id}", async (string id, PeopleService peopleService) =>
        {
            var contact = await peopleService.GetContactByIdAsync(id);
            return contact is not null ? Results.Ok(contact) : Results.NotFound("Contact profile not found.");
        });

        // 3. CREATE NEW CONTACT RECORD
        group.MapPost("/", async (ContactProfile contact, PeopleService peopleService) =>
        {
            return await peopleService.CreateContactAsync(contact);
        });

        // 4. ASSIGN CLIENT TO BROKER
        group.MapPost("/{id}/assign-broker", async (string id, string brokerId, PeopleService peopleService) =>
        {
            return await peopleService.AssignBrokerToClientAsync(id, brokerId);
        });
    }
}