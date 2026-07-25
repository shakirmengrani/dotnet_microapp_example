using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using MongoDB.Driver;
using brokerage.Contract;

namespace brokerage.inventory;

public class InventoryService
{
    private readonly IMongoDatabase _db;
    private readonly IMongoCollection<InventoryItem> _items;
    private readonly IMongoCollection<InventoryTrailRecord> _trail; // 👈 Immutable audit collection

    public InventoryService(IMongoDatabase db)
    {
        _db = db;
        _items = _db.GetCollection<InventoryItem>("inventory");
        _trail = _db.GetCollection<InventoryTrailRecord>("inventory_trail");
    }

    public async Task<List<InventoryItem>> GetAllItemsAsync() =>
        await _items.Find(_ => true).ToListAsync();

    public async Task<InventoryItem?> GetItemBySkuAsync(string sku) =>
        await _items.Find(i => i.Sku == sku).FirstOrDefaultAsync();

    // Fetch the history trail for a specific SKU
    public async Task<List<InventoryTrailRecord>> GetItemTrailAsync(string sku) =>
        await _trail.Find(t => t.Sku == sku).SortByDescending(t => t.Timestamp).ToListAsync();

    public async Task<IResult> CreateItemAsync(InventoryItem item)
    {
        var exists = await _items.Find(i => i.Sku == item.Sku).AnyAsync();
        if (exists) return Results.BadRequest($"An inventory item with SKU '{item.Sku}' already exists.");

        using var session = await _db.Client.StartSessionAsync();
        session.StartTransaction();

        try
        {
            item.CreatedAt = DateTime.UtcNow;
            await _items.InsertOneAsync(session, item);

            // Write initial creation record to the ledger trail
            var initialTrail = new InventoryTrailRecord
            {
                Sku = item.Sku,
                Action = "Item_Created",
                QuantityChange = item.QuantityOnHand,
                ResultingOnHand = item.QuantityOnHand,
                ResultingAllocated = item.QuantityAllocated,
                Reason = "Initial item initialization",
                Timestamp = DateTime.UtcNow
            };
            await _trail.InsertOneAsync(session, initialTrail);

            await session.CommitTransactionAsync();
            return Results.Created($"/api/inventory/{item.Sku}", item);
        }
        catch (Exception ex)
        {
            await session.AbortTransactionAsync();
            return Results.BadRequest($"Failed to construct item: {ex.Message}");
        }
    }

    // Atomic stock adjustments paired with an audit trail write
    public async Task<IResult> AdjustStockAsync(string sku, int quantityChange, string reason, string? referenceId)
    {
        using var session = await _db.Client.StartSessionAsync();
        session.StartTransaction();

        try
        {
            var filter = Builders<InventoryItem>.Filter.Eq(i => i.Sku, sku);
            var item = await _items.Find(session, filter).FirstOrDefaultAsync();
            if (item == null) return Results.NotFound("SKU not found.");

            if (item.QuantityOnHand + quantityChange < item.QuantityAllocated)
            {
                return Results.BadRequest("Adjustment rejected: total quantity cannot fall below currently allocated stock.");
            }

            var update = Builders<InventoryItem>.Update
                .Inc(i => i.QuantityOnHand, quantityChange)
                .Set(i => i.UpdatedAt, DateTime.UtcNow);

            var updatedItem = await _items.FindOneAndUpdateAsync(
                session, 
                filter, 
                update, 
                new FindOneAndUpdateOptions<InventoryItem> { ReturnDocument = ReturnDocument.After }
            );

            // Write the audit record
            var trailRecord = new InventoryTrailRecord
            {
                Sku = sku,
                Action = quantityChange >= 0 ? "Stock_Receipt" : "Stock_Adjustment",
                QuantityChange = quantityChange,
                ResultingOnHand = updatedItem.QuantityOnHand,
                ResultingAllocated = updatedItem.QuantityAllocated,
                Reason = reason,
                ReferenceId = referenceId,
                Timestamp = DateTime.UtcNow
            };
            await _trail.InsertOneAsync(session, trailRecord);

            await session.CommitTransactionAsync();
            return Results.Ok(updatedItem);
        }
        catch (Exception ex)
        {
            await session.AbortTransactionAsync();
            return Results.BadRequest($"Adjustment failed: {ex.Message}");
        }
    }

    // Atomic Allocation (Reserve stock) paired with an audit trail write
    public async Task<IResult> AllocateStockAsync(string sku, int qtyToAllocate, string reason, string? referenceId)
    {
        using var session = await _db.Client.StartSessionAsync();
        session.StartTransaction();

        try
        {
            var filter = Builders<InventoryItem>.Filter.Eq(i => i.Sku, sku);
            var item = await _items.Find(session, filter).FirstOrDefaultAsync();
            if (item == null) return Results.NotFound("SKU not found.");

            if (item.QuantityAvailable < qtyToAllocate)
            {
                return Results.BadRequest($"Insufficient available stock. Available: {item.QuantityAvailable}, Requested: {qtyToAllocate}");
            }

            var update = Builders<InventoryItem>.Update
                .Inc(i => i.QuantityAllocated, qtyToAllocate)
                .Set(i => i.UpdatedAt, DateTime.UtcNow);

            var updatedItem = await _items.FindOneAndUpdateAsync(
                session, 
                filter, 
                update, 
                new FindOneAndUpdateOptions<InventoryItem> { ReturnDocument = ReturnDocument.After }
            );

            // Write the audit record
            var trailRecord = new InventoryTrailRecord
            {
                Sku = sku,
                Action = "Stock_Allocation",
                QuantityChange = qtyToAllocate,
                ResultingOnHand = updatedItem.QuantityOnHand,
                ResultingAllocated = updatedItem.QuantityAllocated,
                Reason = reason,
                ReferenceId = referenceId,
                Timestamp = DateTime.UtcNow
            };
            await _trail.InsertOneAsync(session, trailRecord);

            await session.CommitTransactionAsync();
            return Results.Ok(updatedItem);
        }
        catch (Exception ex)
        {
            await session.AbortTransactionAsync();
            return Results.BadRequest($"Allocation failed: {ex.Message}");
        }
    }
}