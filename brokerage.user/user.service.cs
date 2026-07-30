using System.Security.Cryptography;
using System.Text;
using brokerage.user.DTOs;
using brokerage.user.Models;
using Microsoft.EntityFrameworkCore;

namespace brokerage.user;

public class UserService
{
    private readonly DbContext _db;

    public UserService(DbContext db)
    {
        _db = db;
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

    public async Task<UserAccount?> ValidateCredentialsAsync(string email, string password)
    {
        string normalizedEmail = email.ToLowerInvariant().Trim();
        var user = await _db.Set<UserAccount>()
            .Include(u => u.KycProfile)
            .FirstOrDefaultAsync(u => u.Email == normalizedEmail);

        if (user == null || !BCrypt.Net.BCrypt.Verify(password, user.PasswordHash))
            return null;

        user.LastLoginAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return user;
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