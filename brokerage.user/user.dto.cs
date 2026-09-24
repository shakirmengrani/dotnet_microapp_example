namespace brokerage.user;

public enum UserRole
{
    Admin,
    Trader,
    Retailer
}

public record RegisterUserRequest(
    string Email, 
    string Password, 
    string FirstName, 
    string LastName,
    UserRole Role = UserRole.Retailer
);

public record LoginUserRequest(
    string Email, 
    string Password
);

public record VerifyUserRequest(
    string VerificationCode
);

public record UserProfileResponse(
    Guid Id, 
    string Email, 
    string FirstName, 
    string LastName, 
    UserRole Role,
    bool IsVerified,
    DateTime CreatedAt
);

public record AuthResponse(
    string Token,
    UserProfileResponse? Profile = null
);