using System;
using System.Collections.Generic;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace brokerage.sourcing;

public enum RfqStatus { Open, Negotiating, Accepted, Rejected, Cancelled }
public enum PartyRole { Buyer, Seller, Intermediary }

public class RfqDeal
{
    [BsonId]
    [BsonRepresentation(BsonType.String)]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    public string BuyerContactId { get; set; } = string.Empty;
    public string SellerContactId { get; set; } = string.Empty;

    public string Sku { get; set; } = string.Empty;
    public int TargetQuantity { get; set; }
    public decimal TargetUnitPrice { get; set; }

    public int FinalQuantity { get; set; }
    public decimal FinalUnitPrice { get; set; }

    [BsonRepresentation(BsonType.String)]
    public RfqStatus Status { get; set; } = RfqStatus.Open;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ClosedAt { get; set; }
}

public class RfqMessage
{
    [BsonId]
    [BsonRepresentation(BsonType.String)]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    public string RfqId { get; set; } = string.Empty;
    public string SenderContactId { get; set; } = string.Empty;

    [BsonRepresentation(BsonType.String)]
    public PartyRole SenderRole { get; set; }

    public string Text { get; set; } = string.Empty;
    public decimal? CounterUnitPrice { get; set; }
    public int? CounterQuantity { get; set; }

    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

public class CreateRfqRequest
{
    public string BuyerContactId { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public int TargetQuantity { get; set; }
    public decimal TargetUnitPrice { get; set; }
}

public class SendRfqMessageRequest
{
    public string SenderContactId { get; set; } = string.Empty;
    public PartyRole SenderRole { get; set; }
    public string Text { get; set; } = string.Empty;
    public decimal? CounterUnitPrice { get; set; }
    public int? CounterQuantity { get; set; }
}

public class AcceptRfqRequest
{
    public string AcceptedByContactId { get; set; } = string.Empty;
    public int FinalQuantity { get; set; }
    public decimal FinalUnitPrice { get; set; }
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