using System;
using brokerage.Contract;
using brokerage.resilientengine.Engine;
using brokerage.resilientengine.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace brokerage.sourcing;

public class Sourcing : IAppModule
{
    public override string Name => "Global Sourcing & RFQ Negotiation Engine";
    public override string TechnicalName => "sourcing";

    public override void ConfigureServices(IServiceCollection services)
    {
        services.AddScoped<SourcingService>();
        ServiceTypeRegistry.Register("SourcingService", typeof(SourcingService));
    }

    public override void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/sourcing/rfqs").WithTags("Sourcing & Multi-Party RFQ");

        // 1. GET ALL RFQs
        group.MapGet("/", async (SourcingService service) =>
            Results.Ok(await service.GetAllRfqsAsync()));

        // 2. GET RFQ THREAD
        group.MapGet("/{rfqId}", async (string rfqId, SourcingService service) =>
            await service.GetRfqThreadAsync(rfqId));

        // 3. CREATE RFQ
        group.MapPost("/", async (CreateRfqRequest req, SourcingService service) =>
            await service.CreateRfqAsync(req));

        // 4. POST MESSAGES / COUNTER-OFFER
        group.MapPost("/{rfqId}/messages", async (string rfqId, SendRfqMessageRequest req, SourcingService service) =>
            await service.PostMessageAsync(rfqId, req));

        // 5. ACCEPT RFQ (Triggers Resilient Saga Workflow)
        group.MapPost("/{rfqId}/accept", async (string rfqId, AcceptRfqRequest req, SourcingService service) =>
            await service.AcceptRfqAndFulfillAsync(rfqId, req));
    }

    // 🌟 PARTICIPATE IN SAGA WORKFLOW STEP DELEGATION
    public override void RegisterWorkflowSteps(ResilientDelegateEngine engine, IServiceProvider serviceProvider)
    {
        engine.RegisterStep(
            workflowKey: "RFQ_ACCEPTANCE_WORKFLOW",
            stepName: "LockRfqDealStatus",

            // 1. EXECUTE: Mark RFQ as Accepted
            execute: async (TransactionContext ctx) =>
            {
                var payload = ctx.GetPayload<RfqAcceptancePayload>();

                using var scope = serviceProvider.CreateScope();
                var serviceType = ServiceTypeRegistry.Get("SourcingService");
                var sourcingService = (SourcingService)scope.ServiceProvider.GetRequiredService(serviceType);

                return await sourcingService.MarkRfqAsAcceptedAsync(payload.RfqId, payload.SellerContactId, payload.Quantity, payload.UnitPrice);
            },

            // 2. COMPENSATE: Revert RFQ back to Negotiating state if inventory allocation fails
            compensate: async (TransactionContext ctx) =>
            {
                var payload = ctx.GetPayload<RfqAcceptancePayload>();

                using var scope = serviceProvider.CreateScope();
                var serviceType = ServiceTypeRegistry.Get("SourcingService");
                var sourcingService = (SourcingService)scope.ServiceProvider.GetRequiredService(serviceType);

                await sourcingService.RevertRfqStatusAsync(payload.RfqId);
            }
        );
    }
}