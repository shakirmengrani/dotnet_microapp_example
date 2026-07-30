namespace brokerage.user.Models;

public enum OtpType
{
    Registration,
    Login2FA,
    PasswordReset,
    KycVerification
}

public class UserAccount
{
    public Guid Id { get; set; } = Guid.NewGuid();
    
    // Credentials
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    
    // Account Flags
    public bool IsEmailVerified { get; set; } = false;
    public bool IsPhoneVerified { get; set; } = false;
    public bool IsTwoFactorEnabled { get; set; } = false;
    public bool IsActive { get; set; } = true;

    // Security Audit
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginAt { get; set; }
    
    // Navigation Properties
    public UserKycProfile? KycProfile { get; set; }
    public List<UserOtp> Otps { get; set; } = new();
}

public class UserOtp
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }

    public string CodeHash { get; set; } = string.Empty; // Hashed OTP code for security
    public OtpType Type { get; set; }
    public string Destination { get; set; } = string.Empty; // Email address or Phone number

    public bool IsUsed { get; set; } = false;
    public int AttemptCount { get; set; } = 0;
    
    public DateTime ExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public UserAccount User { get; set; } = null!;
}