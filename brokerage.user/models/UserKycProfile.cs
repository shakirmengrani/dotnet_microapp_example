namespace brokerage.user.Models;

public enum KycStatus
{
    Unverified,
    Pending,
    Approved,
    Rejected,
    RequiresResubmission
}

public enum KycDocumentType
{
    Passport,
    NationalId,
    DriversLicense,
    ProofOfAddress,
    Selfie
}

public class UserKycProfile
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public DateTime DateOfBirth { get; set; }
    public string Nationality { get; set; } = string.Empty;
    public string? TaxIdNumber { get; set; }
    
    public KycStatus Status { get; set; } = KycStatus.Pending;
    public string? RejectionReason { get; set; }
    
    public DateTime? SubmittedAt { get; set; }
    public DateTime? VerifiedAt { get; set; }

    // Navigation Properties
    public UserAccount User { get; set; } = null!;
    public ICollection<UserKycDocument> Documents { get; set; } = new List<UserKycDocument>();
    public ICollection<UserAddress> Addresses { get; set; } = new List<UserAddress>();
}

public class UserKycDocument
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid KycProfileId { get; set; }
    public KycDocumentType DocumentType { get; set; }
    public string? DocumentNumber { get; set; }
    public string FileUrl { get; set; } = string.Empty;
    public KycStatus VerificationStatus { get; set; } = KycStatus.Pending;
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;

    public UserKycProfile KycProfile { get; set; } = null!;
}

public class UserAddress
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid KycProfileId { get; set; }
    public string StreetLine1 { get; set; } = string.Empty;
    public string? StreetLine2 { get; set; }
    public string City { get; set; } = string.Empty;
    public string? State { get; set; }
    public string PostalCode { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;
    public bool IsPrimary { get; set; } = true;

    public UserKycProfile KycProfile { get; set; } = null!;
}