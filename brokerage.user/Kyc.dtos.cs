namespace brokerage.user.DTOs;

public record SubmitKycRequest(
    string FirstName,
    string LastName,
    DateTime DateOfBirth,
    string Nationality,
    string? TaxIdNumber,
    UserAddressDto Address
);

public record UserAddressDto(
    string StreetLine1,
    string? StreetLine2,
    string City,
    string? State,
    string PostalCode,
    string Country
);

public record ReviewKycRequest(
    bool Approve,
    string? RejectionReason
);