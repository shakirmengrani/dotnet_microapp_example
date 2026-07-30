using brokerage.user.DTOs;
using brokerage.user.Models;
using Microsoft.EntityFrameworkCore;

namespace brokerage.user;

public interface IKycVerificationService
{
    Task<(bool Success, string Message, Guid ProfileId)> SubmitKycProfileAsync(Guid userId, SubmitKycRequest request);
    Task<(bool Success, string Message)> UploadKycDocumentAsync(Guid profileId, KycDocumentType documentType, string fileUrl, string? documentNumber = null);
    Task<KycStatusResponse?> GetKycStatusByUserIdAsync(Guid userId);
    Task<(bool Success, string Message)> ReviewKycProfileAsync(Guid profileId, bool approve, string? rejectionReason = null);
}

public class KycVerificationService : IKycVerificationService
{
    private readonly DbContext _db;

    public KycVerificationService(DbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Submits basic user identity and address information to initiate or update a KYC profile.
    /// </summary>
    public async Task<(bool Success, string Message, Guid ProfileId)> SubmitKycProfileAsync(Guid userId, SubmitKycRequest request)
    {
        var user = await _db.Set<UserAccount>()
            .Include(u => u.KycProfile)
            .FirstOrDefaultAsync(u => u.Id == userId);

        if (user == null)
            return (false, "User not found.", Guid.Empty);

        var profile = user.KycProfile;

        if (profile == null)
        {
            profile = new UserKycProfile
            {
                UserId = userId,
                FirstName = request.FirstName,
                LastName = request.LastName,
                DateOfBirth = request.DateOfBirth,
                Nationality = request.Nationality,
                TaxIdNumber = request.TaxIdNumber,
                Status = KycStatus.Pending,
                SubmittedAt = DateTime.UtcNow
            };

            _db.Set<UserKycProfile>().Add(profile);
        }
        else
        {
            // Update existing profile
            profile.FirstName = request.FirstName;
            profile.LastName = request.LastName;
            profile.DateOfBirth = request.DateOfBirth;
            profile.Nationality = request.Nationality;
            profile.TaxIdNumber = request.TaxIdNumber;
            profile.Status = KycStatus.Pending;
            profile.RejectionReason = null;
            profile.SubmittedAt = DateTime.UtcNow;
        }

        // Attach Primary Address
        var address = new UserAddress
        {
            KycProfileId = profile.Id,
            StreetLine1 = request.Address.StreetLine1,
            StreetLine2 = request.Address.StreetLine2,
            City = request.Address.City,
            State = request.Address.State,
            PostalCode = request.Address.PostalCode,
            Country = request.Address.Country,
            IsPrimary = true
        };

        _db.Set<UserAddress>().Add(address);
        await _db.SaveChangesAsync();

        return (true, "KYC profile submitted successfully.", profile.Id);
    }

    /// <summary>
    /// Attaches an uploaded identity or proof-of-address document to a KYC profile.
    /// </summary>
    public async Task<(bool Success, string Message)> UploadKycDocumentAsync(
        Guid profileId, 
        KycDocumentType documentType, 
        string fileUrl, 
        string? documentNumber = null)
    {
        var profile = await _db.Set<UserKycProfile>().FindAsync(profileId);
        if (profile == null)
            return (false, "KYC profile not found.");

        var document = new UserKycDocument
        {
            KycProfileId = profileId,
            DocumentType = documentType,
            DocumentNumber = documentNumber,
            FileUrl = fileUrl,
            VerificationStatus = KycStatus.Pending,
            UploadedAt = DateTime.UtcNow
        };

        _db.Set<UserKycDocument>().Add(document);
        await _db.SaveChangesAsync();

        return (true, "Document uploaded successfully.");
    }

    /// <summary>
    /// Retrieves current KYC status details for a user.
    /// </summary>
    public async Task<KycStatusResponse?> GetKycStatusByUserIdAsync(Guid userId)
    {
        var profile = await _db.Set<UserKycProfile>()
            .AsNoTracking()
            .FirstOrDefaultAsync(k => k.UserId == userId);

        if (profile == null)
            return null;

        return new KycStatusResponse(
            profile.UserId,
            profile.Status.ToString(),
            profile.RejectionReason,
            profile.SubmittedAt ?? DateTime.UtcNow,
            profile.VerifiedAt
        );
    }

    /// <summary>
    /// Back-office or automated approval/rejection of a user's KYC profile.
    /// </summary>
    public async Task<(bool Success, string Message)> ReviewKycProfileAsync(
        Guid profileId, 
        bool approve, 
        string? rejectionReason = null)
    {
        var profile = await _db.Set<UserKycProfile>()
            .Include(k => k.Documents)
            .FirstOrDefaultAsync(k => k.Id == profileId);

        if (profile == null)
            return (false, "KYC profile not found.");

        if (approve)
        {
            profile.Status = KycStatus.Approved;
            profile.VerifiedAt = DateTime.UtcNow;
            profile.RejectionReason = null;

            foreach (var doc in profile.Documents)
            {
                doc.VerificationStatus = KycStatus.Approved;
            }
        }
        else
        {
            profile.Status = KycStatus.Rejected;
            profile.RejectionReason = rejectionReason ?? "Verification failed due to document discrepancies.";

            foreach (var doc in profile.Documents)
            {
                doc.VerificationStatus = KycStatus.Rejected;
            }
        }

        await _db.SaveChangesAsync();
        return (true, $"KYC profile {(approve ? "approved" : "rejected")} successfully.");
    }
}