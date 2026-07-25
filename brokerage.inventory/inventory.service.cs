using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using MongoDB.Driver;

namespace brokerage.inventory;

public class InventoryService
{
    private readonly IMongoDatabase _db;
    private readonly IMongoCollection<InventoryItem> _items;
    private readonly IMongoCollection<InventoryTrailRecord> _trail;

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

    // 🚀 ATOMIC SAFE ADJUSTMENT
    public async Task<IResult> AdjustStockAsync(string sku, int quantityChange, string reason, string? referenceId)
    {
        using var session = await _db.Client.StartSessionAsync();
        session.StartTransaction();

        try
        {
            // Lock constraint: Ensure quantity on hand never drops below current allocations
            var filter = Builders<InventoryItem>.Filter.And(
                Builders<InventoryItem>.Filter.Eq(i => i.Sku, sku),
                Builders<InventoryItem>.Filter.Where(i => i.QuantityOnHand + quantityChange >= i.QuantityAllocated)
            );

            var update = Builders<InventoryItem>.Update
                .Inc(i => i.QuantityOnHand, quantityChange)
                .Set(i => i.UpdatedAt, DateTime.UtcNow);

            var updatedItem = await _items.FindOneAndUpdateAsync(
                session, filter, update, 
                new FindOneAndUpdateOptions<InventoryItem> { ReturnDocument = ReturnDocument.After }
            );

            if (updatedItem == null)
            {
                return Results.BadRequest("Adjustment rejected: SKU not found or adjustment causes total stock to drop below allocated stock.");
            }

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

    // 🚀 ATOMIC SAFE ALLOCATION
    public async Task<IResult> AllocateStockAsync(string sku, int qtyToAllocate, string reason, string? referenceId)
    {
        using var session = await _db.Client.StartSessionAsync();
        session.StartTransaction();

        try
        {
            // Atomic check: Ensure Available Stock (OnHand - Allocated) >= qtyToAllocate
            var filter = Builders<InventoryItem>.Filter.And(
                Builders<InventoryItem>.Filter.Eq(i => i.Sku, sku),
                Builders<InventoryItem>.Filter.Where(i => (i.QuantityOnHand - i.QuantityAllocated) >= qtyToAllocate)
            );

            var update = Builders<InventoryItem>.Update
                .Inc(i => i.QuantityAllocated, qtyToAllocate)
                .Set(i => i.UpdatedAt, DateTime.UtcNow);

            var updatedItem = await _items.FindOneAndUpdateAsync(
                session, filter, update, 
                new FindOneAndUpdateOptions<InventoryItem> { ReturnDocument = ReturnDocument.After }
            );

            if (updatedItem == null)
            {
                return Results.BadRequest($"Allocation failed: SKU not found or insufficient available stock.");
            }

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
    public async Task RecordTrailAsync(string sku, int quantityChange, string reason, string referenceId)
    {
        var record = new InventoryTrailRecord
        {
            Sku = sku,
            QuantityChange = quantityChange,
            Reason = reason,
            ReferenceId = referenceId,
            Timestamp = DateTime.UtcNow
        };

        await _trail.InsertOneAsync(record);
    }
    public async Task<bool> ReserveAndFulfillOrderAsync(string sellerId, string buyerId, string sku, int quantity, string referenceRfqId)
    {
        var filter = Builders<InventoryItem>.Filter.And(
            Builders<InventoryItem>.Filter.Eq(i => i.OwnerContactId, sellerId),
            Builders<InventoryItem>.Filter.Eq(i => i.Sku, sku),
            Builders<InventoryItem>.Filter.Gte(i => (i.QuantityOnHand - i.QuantityAllocated), quantity)
        );

        var update = Builders<InventoryItem>.Update
            .Inc(i => i.QuantityOnHand, -quantity)
            .Set(i => i.UpdatedAt, DateTime.UtcNow);

        var updatedItem = await _items.FindOneAndUpdateAsync(filter, update);
        if (updatedItem == null) return false; // Stock unavailable or seller mismatch

        // Log to Audit Trail
        await RecordTrailAsync(sku, -quantity, $"Fulfilled RFQ deal {referenceRfqId} for buyer {buyerId}", referenceRfqId);
        return true;
    }
}