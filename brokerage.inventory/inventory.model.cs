using System;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace brokerage.inventory;

public class InventoryItem
{
    [BsonId]
    [BsonRepresentation(BsonType.String)]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    // Multi-tenant & Marketplace Ownership
    public string OwnerContactId { get; set; } = string.Empty;
    public string? OrganizationId { get; set; }

    public string Sku { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = "Commodity";
    
    public int QuantityOnHand { get; set; } = 0;   
    public int QuantityAllocated { get; set; } = 0;  
    public int QuantityAvailable => QuantityOnHand - QuantityAllocated;
    
    public decimal UnitCost { get; set; } = 0.00m;
    public string Location { get; set; } = "Vault-A";
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}

public class InventoryTrailRecord
{
    [BsonId]
    [BsonRepresentation(BsonType.String)]
    public string Id { get; set; } = Guid.NewGuid().ToString();
    
    public string Sku { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty; 
    public int QuantityChange { get; set; } 
    public int ResultingOnHand { get; set; }
    public int ResultingAllocated { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? ReferenceId { get; set; } 
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

public class StockAdjustmentRequest
{
    public int QuantityChange { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? ReferenceId { get; set; }
}

public class StockAllocationRequest
{
    public int QuantityToAllocate { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? ReferenceId { get; set; }
}
public class RfqAcceptancePayload
{
    public string RfqId { get; set; } = string.Empty;
    public string SellerContactId { get; set; } = string.Empty;
    public string BuyerContactId { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}