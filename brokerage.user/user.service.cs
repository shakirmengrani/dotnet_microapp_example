using System.Security.Cryptography;
using System.Text;
using brokerage.user.DTOs;
using brokerage.user.Models;
using Microsoft.EntityFrameworkCore;

namespace brokerage.user;

public class UserService
{
    private readonly DbContext _db;
    private readonly IJwtTokenService _jwtTokenService;

    public UserService(DbContext db, IJwtTokenService jwtTokenService)
    {
        _db = db;
        _jwtTokenService = jwtTokenService;
    }

    // ==========================================
    // AUTHENTICATION & CREDENTIALS
    // ==========================================

    public async Task<(bool Success, string Message, Guid UserId)> RegisterUserAsync(RegisterUserRequest req)
    {
        string normalizedEmail = req.Email.ToLowerInvariant().Trim();
        string normalizedPhone = req.Phone.Trim();

        if (await _db.Set<UserAccount>().AnyAsync(u => u.Email == normalizedEmail || u.Phone == normalizedPhone))
        {
            return (false, "Email or Phone is already registered.", Guid.Empty);
        }

        var user = new UserAccount
        {
            Email = normalizedEmail,
            Phone = normalizedPhone,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.Password)
        };

        _db.Set<UserAccount>().Add(user);

        // Fetch default 'Trader' role or create if not present
        var defaultRole = await _db.Set<Role>().FirstOrDefaultAsync(r => r.Name == "Trader");
        if (defaultRole == null)
        {
            defaultRole = new Role
            {
                Name = "Trader",
                Description = "Standard Retail Trader"
            };
            _db.Set<Role>().Add(defaultRole);
        }

        // Assign UserRole
        var userRole = new UserRole
        {
            UserId = user.Id,
            RoleId = defaultRole.Id,
            User = user,
            Role = defaultRole
        };

        _db.Set<UserRole>().Add(userRole);

        // Generate Registration OTP
        var (rawOtp, hashedOtp) = GenerateCryptoOtp();
        var otp = new UserOtp
        {
            UserId = user.Id,
            CodeHash = hashedOtp,
            Type = OtpType.Registration,
            Destination = user.Phone,
            ExpiresAt = DateTime.UtcNow.AddMinutes(10)
        };

        _db.Set<UserOtp>().Add(otp);
        await _db.SaveChangesAsync();

        // Dispatch OTP via SMS gateway / logger
        Console.WriteLine($"[SMS DISPATCH] Registration OTP for {user.Phone}: {rawOtp}");

        return (true, "User registered successfully.", user.Id);
    }

    public async Task<(bool Success, string Message)> VerifyOtpAsync(VerifyOtpRequest req)
    {
        var otp = await _db.Set<UserOtp>()
            .Where(o => o.UserId == req.UserId 
                     && o.Destination == req.Destination 
                     && !o.IsUsed 
                     && o.ExpiresAt > DateTime.UtcNow)
            .OrderByDescending(o => o.CreatedAt)
            .FirstOrDefaultAsync();

        if (otp == null)
            return (false, "Invalid or expired OTP.");

        if (otp.AttemptCount >= 3)
        {
            otp.IsUsed = true;
            await _db.SaveChangesAsync();
            return (false, "Maximum attempts reached. Request a new OTP.");
        }

        if (!VerifyHash(req.Code, otp.CodeHash))
        {
            otp.AttemptCount++;
            await _db.SaveChangesAsync();
            return (false, "Incorrect OTP code.");
        }

        otp.IsUsed = true;

        var user = await _db.Set<UserAccount>().FindAsync(req.UserId);
        if (user != null && otp.Type == OtpType.Registration)
        {
            user.IsPhoneVerified = true;
        }

        await _db.SaveChangesAsync();
        return (true, "OTP verified successfully.");
    }

    public async Task<(bool Success, AuthResponse? Response, string Message)> LoginAsync(LoginRequest req)
    {
        string normalizedEmail = req.Email.ToLowerInvariant().Trim();
        var user = await _db.Set<UserAccount>()
            .Include(u => u.KycProfile)
            .Include(u => u.UserRoles)
                .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.Email == normalizedEmail);

        if (user == null || !BCrypt.Net.BCrypt.Verify(req.Password, user.PasswordHash))
            return (false, null, "Invalid email or password.");

        if (!user.IsActive)
            return (false, null, "Account is deactivated.");

        user.LastLoginAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        // Generate token including assigned roles
        var (token, expiresAt) = _jwtTokenService.GenerateToken(user);
        KycStatus kycStatus = user.KycProfile?.Status ?? KycStatus.Unverified;

        // Fetch primary role name for response
        string primaryRole = user.UserRoles.FirstOrDefault()?.Role.Name ?? "Trader";

        var authResponse = new AuthResponse(token, user.Id, primaryRole, user.Email, kycStatus == KycStatus.Approved, expiresAt);
        return (true, authResponse, "Login successful.");
    }

    // ==========================================
    // HELPER SECURITY METHODS
    // ==========================================

    private static (string RawCode, string HashedCode) GenerateCryptoOtp()
    {
        var randomBytes = new byte[4];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(randomBytes);
        int number = Math.Abs(BitConverter.ToInt32(randomBytes, 0)) % 1000000;
        string rawCode = number.ToString("D6");

        return (rawCode, HashString(rawCode));
    }

    private static bool VerifyHash(string input, string storedHash) 
        => HashString(input) == storedHash;

    private static string HashString(string value)
    {
        using var sha256 = SHA256.Create();
        var bytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(value));
        return Convert.ToBase64String(bytes);
    }
}