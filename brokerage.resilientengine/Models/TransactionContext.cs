using System;
using System.Collections.Generic;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using System.Text.Json;

namespace brokerage.resilientengine.Models;

public class TransactionContext
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;
    
    // 🌟 NEW: Track which specific workflow sequence this context instance belongs to
    [BsonElement("workflowKey")]
    public string WorkflowKey { get; set; } = string.Empty;
    
    [BsonElement("referenceId")]
    public string ReferenceId { get; set; } = string.Empty;
    
    [BsonElement("currentStep")]
    public int CurrentStep { get; set; } = 0;
    
    [BsonElement("state")]
    [BsonRepresentation(BsonType.String)]
    public DelegateState State { get; set; } = DelegateState.Pending;
    
    [BsonElement("dataPayload")]
    public string DataPayload { get; set; } = string.Empty;
    
    [BsonElement("historyLog")]
    public List<string> HistoryLog { get; set; } = new();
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