using System.Threading;
using System.Threading.Tasks;
using MongoDB.Driver;

namespace brokerage.identity;

class UserService
{
    private readonly IMongoDatabase _db;

    public UserService(IMongoDatabase db)
    {
        _db = db;
    }

    public async Task<UserProfile?> GetUserByEmailAsync(string email)
    {
        var collection = _db.GetCollection<UserProfile>("users");
        return await collection.Find(u => u.Email == email).FirstOrDefaultAsync();
    }

    public async Task<UserProfile?> GetUserByIdAsync(string userId)
    {
        var collection = _db.GetCollection<UserProfile>("users");
        return await collection.Find(u => u.Id == userId).FirstOrDefaultAsync();
    }

    public async Task<bool> RegisterUserAsync(UserProfile user)
    {
        var collection = _db.GetCollection<UserProfile>("users");

        // Check if email already exists
        var exists = await collection.Find(u => u.Email == user.Email).AnyAsync();
        if (exists) return false;

        user.KycState = KycStatus.Unverified;
        await collection.InsertOneAsync(user);
        return true;
    }

    public async Task<bool> UpdateKycStatusAsync(string userId, KycStatus newStatus)
    {
        var collection = _db.GetCollection<UserProfile>("users");
        var update = Builders<UserProfile>.Update.Set(u => u.KycState, newStatus);
        var result = await collection.UpdateOneAsync(u => u.Id == userId, update);
        return result.ModifiedCount > 0;
    }

    public async Task<IResult> SubmitKycDocumentsAsync(KycSubmission submission)
    {
        var usersCollection = _db.GetCollection<UserProfile>("users");
        var kycCollection = _db.GetCollection<KycSubmission>("kyc_submissions");

        // Verify user exists
        var user = await usersCollection.Find(u => u.Id == submission.UserId).FirstOrDefaultAsync();
        if (user == null) return Results.NotFound("User not found.");

        // Save submission and flip user state to Pending
        await kycCollection.InsertOneAsync(submission);

        var update = Builders<UserProfile>.Update.Set(u => u.KycState, KycStatus.Pending);
        await usersCollection.UpdateOneAsync(u => u.Id == submission.UserId, update);

        return Results.Ok(new { Message = "KYC documents submitted. Status is now Pending Verification." });
    }

    public async Task<IResult> VerifyKycAsync(string userId, bool approve, string? reason)
    {
        var usersCollection = _db.GetCollection<UserProfile>("users");

        var targetStatus = approve ? KycStatus.Approved : KycStatus.Rejected;

        var update = Builders<UserProfile>.Update.Set(u => u.KycState, targetStatus);
        var result = await usersCollection.UpdateOneAsync(u => u.Id == userId, update);

        if (result.MatchedCount == 0) return Results.NotFound("User not found.");

        return Results.Ok(new { Message = $"User KYC status updated to: {targetStatus}" });
    }
}