namespace brokerage.user.DTOs;

// ==========================================
// 1. AUTHENTICATION & OTP DTOs
// ==========================================

public record RegisterUserRequest(
    string Email,
    string Phone,
    string Password
);

public record VerifyOtpRequest(
    Guid UserId,
    string Destination, // Email or Phone number
    string Code
);

public record LoginRequest(
    string Email,
    string Password
);

public record AuthResponse(
    string Token,
    Guid UserId,
    string Role,
    string Email,
    bool KycStatus,
    DateTime ExpiresAt
);

// ==========================================
// 2. KYC SUBMISSION DTOs
// ==========================================

/// <summary>
/// Common base information required for all KYC applications
/// </summary>
public record BaseKycRequest(
    Guid UserId,
    string LegalFirstName,
    string LegalLastName,
    DateOnly DateOfBirth,
    string CountryCode, // ISO-2 (e.g. "US", "AE")
    string DocumentNumber,
    string DocumentFrontUrl,
    string? DocumentBackUrl
);

/// <summary>
/// Mandatory KYC payload for Buyers
/// </summary>
public record SubmitBuyerKycRequest(
    BaseKycRequest BaseInfo,
    string SourceOfFunds,
    bool IsPoliticallyExposedPerson,
    string TaxResidencyCountry
);

/// <summary>
/// Mandatory KYC payload for Sellers / Merchants
/// </summary>
public record SubmitSellerKycRequest(
    BaseKycRequest BaseInfo,
    string TaxIdNumber,
    string BankIban,
    string BankSwiftCode,
    string BankAccountHolderName,
    
    // Enterprise / Corporate Seller Details (Optional for individual sellers)
    bool IsCorporate = false,
    string? CompanyRegistrationNumber = null,
    string? CompanyDocumentUrl = null
);

// ==========================================
// 3. KYC RESPONSE DTOs
// ==========================================

public record KycStatusResponse(
    Guid UserId,
    string Status, // NotSubmitted, Pending, Approved, Rejected
    string? RejectionReason,
    DateTime SubmittedAt,
    DateTime? VerifiedAt
);