using System;
using System.Collections.Generic;
using System.Text.Json;

namespace brokerage.resilientengine.Models;

public enum DelegateState
{
    Pending,
    Executing,
    Completed,
    Failed,
    Compensated
}

public class TransactionContext
{
    // PostgreSQL Primary Key (Guid)
    public Guid Id { get; set; } = Guid.NewGuid();
    
    // Workflow tracking keys
    public string WorkflowKey { get; set; } = string.Empty;
    public string ReferenceId { get; set; } = string.Empty;
    
    public int CurrentStep { get; set; } = 0;
    
    // Store Enum as String or Int in DB
    public DelegateState State { get; set; } = DelegateState.Pending;
    
    // Native JSON String (Stored as jsonb in Postgres)
    public string DataPayload { get; set; } = string.Empty;
    
    // JSON or List column mapping
    public List<string> HistoryLog { get; set; } = new();

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}

public static class TransactionContextExtensions
{
    // Serialize any object directly into DataPayload string
    public static void SetPayload<T>(this TransactionContext ctx, T data)
    {
        ctx.DataPayload = JsonSerializer.Serialize(data);
    }

    // Deserialize DataPayload string into strong C# type
    public static T GetPayload<T>(this TransactionContext ctx) where T : new()
    {
        if (string.IsNullOrWhiteSpace(ctx.DataPayload))
            return new T();

        return JsonSerializer.Deserialize<T>(ctx.DataPayload) ?? new T();
    }
}