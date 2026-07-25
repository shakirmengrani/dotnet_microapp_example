using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

public enum UserRole { User, Admin }
public enum KycStatus { Unverified, Pending, Approved, Rejected }

public class UserProfile
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }
    
    public string Email { get; set; } = null!;
    public string FullName { get; set; } = null!;
    public UserRole Role { get; set; } = UserRole.User;
    public KycStatus KycState { get; set; } = KycStatus.Unverified;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}