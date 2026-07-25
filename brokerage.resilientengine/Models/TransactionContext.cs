using System;
using System.Collections.Generic;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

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