using System;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace brokerage.orders;

public enum OrderType
{
    Buy,
    Sell
}

public enum OrderStatus
{
    Draft,
    PendingAllocation, // Stock has been requested for reservation
    Allocated,         // Inventory is locked/reserved for this order
    Executing,         // Trade is hitting the ledger/clearing pipeline
    Completed,         // Successfully processed and closed
    Failed,            // Processing error, allocations rolled back
    Cancelled          // User-terminated, allocations released
}

public class Order
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty; // Handled dynamically by MongoDB driver on entry

    [BsonElement("userId")]
    public string UserId { get; set; } = string.Empty;

    [BsonElement("sku")]
    public string Sku { get; set; } = string.Empty;

    [BsonElement("side")]
    [BsonRepresentation(BsonType.String)] // Saves as string value ("Buy"/"Sell") for clean database cross-auditing
    public OrderType Side { get; set; }

    [BsonElement("quantity")]
    public int Quantity { get; set; }

    [BsonElement("targetPrice")]
    public decimal TargetPrice { get; set; }

    // Calculated state property (ignored by MongoDB storage layout engine to save space)
    [BsonIgnore]
    public decimal TotalAmount => Quantity * TargetPrice;

    [BsonElement("status")]
    [BsonRepresentation(BsonType.String)] // Saves state names directly inside DB for tracking logs
    public OrderStatus Status { get; set; } = OrderStatus.Draft;   

    [BsonElement("createdAt")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [BsonElement("updatedAt")]
    public DateTime? UpdatedAt { get; set; }
}

// =========================================================================
// 🎯 PIPELINE OUTCOME WRAPPERS (Used by OrdersService & dynamic API Routing)
// =========================================================================

public class OrderPlacementResult
{
    public bool Success { get; set; }
    public Order? Order { get; set; }
    public string? ErrorMessage { get; set; }
}

public class TradeExecutionResult
{
    public bool Success { get; set; }
    public bool IsNotFound { get; set; }
    public string? Message { get; set; }
    public string? ErrorMessage { get; set; }
}