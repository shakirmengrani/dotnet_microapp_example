using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
public class KycSubmission
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }
    
    public string UserId { get; set; } = null!;
    public string DocumentType { get; set; } = null!; // "NationalID", "BusinessLicense"
    public string DocumentNumber { get; set; } = null!;
    public string DocumentUrl { get; set; } = null!;   // Path to file stored in container volume
    public string? RejectionReason { get; set; }
    public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;
}