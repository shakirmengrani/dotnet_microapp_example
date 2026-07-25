using System;
using brokerage.Contract;
using brokerage.resilientengine.Engine;
using brokerage.resilientengine.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace brokerage.inventory;

public class Inventory : IAppModule
{
    public override string Name => "Vault & Inventory Ledger Engine";
    public override string TechnicalName => "inventory";

    public override void ConfigureServices(IServiceCollection services)
    {
        services.AddScoped<InventoryService>();
        ServiceTypeRegistry.Register("InventoryService", typeof(InventoryService)); // Register the service in the registry
    }

    public override void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/inventory").WithTags("Inventory & Warehousing Core");

        // 1. GET ALL INVENTORY
        group.MapGet("/", async (InventoryService service) =>
        {
            var items = await service.GetAllItemsAsync();
            return Results.Ok(items);
        });

        // 2. GET ITEM BY SKU
        group.MapGet("/{sku}", async (string sku, InventoryService service) =>
        {
            var item = await service.GetItemBySkuAsync(sku);
            return item is not null ? Results.Ok(item) : Results.NotFound();
        });

        // 3. GET SKU AUDIT TRAIL ledger
        group.MapGet("/{sku}/trail", async (string sku, InventoryService service) =>
        {
            var trail = await service.GetItemTrailAsync(sku);
            return Results.Ok(trail);
        });

        // 4. CREATE NEW SKU ENTRY
        group.MapPost("/", async (InventoryItem item, InventoryService service) =>
        {
            return await service.CreateItemAsync(item);
        });

        // 5. INCOMING/OUTGOING STOCK ADJUSTMENT
        group.MapPost("/{sku}/adjust", async (string sku, StockAdjustmentRequest req, InventoryService service) =>
        {
            return await service.AdjustStockAsync(sku, req.QuantityChange, req.Reason, req.ReferenceId);
        });

        // 6. ALLOCATE RESERVED STOCK
        group.MapPost("/{sku}/allocate", async (string sku, StockAllocationRequest req, InventoryService service) =>
        {
            return await service.AllocateStockAsync(sku, req.QuantityToAllocate, req.Reason, req.ReferenceId);
        });
    }

    // 🌟 REGISTER WORKFLOW DELEGATES FOR RESILIENT SAGA ENGINE
    public override void RegisterWorkflowSteps(ResilientDelegateEngine engine, IServiceProvider serviceProvider)
    {
        engine.RegisterStep(
            workflowKey: "RFQ_ACCEPTANCE_WORKFLOW",
            stepName: "ReserveInventoryStock",
            
            // 1. EXECUTE STEP
            execute: async (TransactionContext ctx) =>
            {
                var payload = ctx.GetPayload<RfqAcceptancePayload>();

                using var scope = serviceProvider.CreateScope();
                var inventoryService = ServiceTypeRegistry.Get("InventoryService");
                
                return await (Task<bool>)inventoryService.GetMethod("ReserveAndFulfillOrderAsync")?.Invoke(inventoryService, new object?[] {
                    payload.SellerContactId,
                    payload.BuyerContactId,
                    payload.Sku,
                    payload.Quantity,
                    payload.RfqId
                })!;
            },

            // 2. COMPENSATE STEP
            compensate: async (TransactionContext ctx) =>
            {
                var payload = ctx.GetPayload<RfqAcceptancePayload>();

                using var scope = serviceProvider.CreateScope();
                var inventoryService = ServiceTypeRegistry.Get("InventoryService");
                
                await (Task<IResult>)inventoryService.GetMethod("AdjustStockAsync")?.Invoke(inventoryService, new object?[] {
                    payload.Sku,
                    -payload.Quantity,
                    $"Rollback RFQ transaction {payload.RfqId}",
                    payload.RfqId
                })!; 
            }
        );
    }
}