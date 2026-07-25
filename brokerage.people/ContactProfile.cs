using System;

namespace brokerage.people;

public class ContactProfile
{
    public string Id { get; set; } = Guid.NewGuid().ToString();    
    // Core Identity Fields
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    // Classification / Grouping
    public ContactType Type { get; set; } = ContactType.Customer;
    public ContactStatus Status { get; set; } = ContactStatus.Active;
    // B2B2C Multi-Tenant Assignments
    public string? AssignedBrokerId { get; set; }  // Links client to their broker account
    public string? OrganizationId { get; set; }    // Links contact to a corporate entity/firm
    // System Timestamps
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}

public enum ContactType
{
    Customer,       // Active retail customer / client 
    Supplier,       // External vendor / service provider
    Trader,         // Active retail trader / investor
    Broker,        // Individual institutional broker agent
    Operator,      // Internal ERP back-office administrator
    Lead,          // Unverified potential target
    Counterparty   // External settlement clearing entity
}

public enum ContactStatus
{
    Active,
    Inactive,
    Suspended,
    Archived
}