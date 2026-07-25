using System;

namespace brokerage.inventory;

public class InventoryItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Sku { get; set; } = string.Empty; // e.g., "GOLD-1OZ-999"
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = "Commodity";
    
    public int QuantityOnHand { get; set; } = 0;   // Physical items in the vault
    public int QuantityAllocated { get; set; } = 0;  // Reserved/sold but not yet dispatched
    public int QuantityAvailable => QuantityOnHand - QuantityAllocated;
    
    public decimal UnitCost { get; set; } = 0.00m;
    public string Location { get; set; } = "Vault-A";
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}

// 👈 The Immutable Audit Trail Model
public class InventoryTrailRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Sku { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty; // e.g., "Stock_Receipt", "Stock_Adjustment", "Allocation", "Release"
    public int QuantityChange { get; set; } // e.g., +50 or -10
    public int ResultingOnHand { get; set; }
    public int ResultingAllocated { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? ReferenceId { get; set; } // e.g., Linked Purchase Order ID, Client Order ID, or General Ledger Journal Entry ID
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