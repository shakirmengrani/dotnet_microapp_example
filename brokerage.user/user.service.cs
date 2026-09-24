using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace brokerage.user;

public interface IUserService
{
    Task<AuthResponse> RegisterAsync(RegisterUserRequest request, CancellationToken ct = default);
    Task<AuthResponse> LoginAsync(LoginUserRequest request, CancellationToken ct = default);
    Task<AuthResponse> VerifyAsync(Guid userId, VerifyUserRequest request, CancellationToken ct = default);
}

public class UserService : IUserService
{
    private readonly DbContext _db;
    private readonly IConfiguration _configuration;

    public UserService(DbContext db, IConfiguration configuration)
    {
        _db = db;
        _configuration = configuration;
    }

    public async Task<AuthResponse> RegisterAsync(RegisterUserRequest request, CancellationToken ct = default)
    {
        var existingUser = await _db.Set<UserAccount>()
            .FirstOrDefaultAsync(u => u.Email == request.Email.ToLowerInvariant(), ct);

        if (existingUser != null)
            throw new InvalidOperationException("User with this email already exists.");

        var verificationCode = Random.Shared.Next(100000, 999999).ToString();
        var hashedPassword = BCrypt.Net.BCrypt.HashPassword(request.Password);

        var user = UserAccount.CreateUnverified(
            request.Email, 
            hashedPassword, 
            request.FirstName, 
            request.LastName, 
            request.Role,
            verificationCode
        );

        _db.Set<UserAccount>().Add(user);
        await _db.SaveChangesAsync(ct);

        Console.WriteLine($"[SMS DISPATCH] Verification OTP for {user.Email}: {verificationCode}");

        var unverifiedToken = GenerateJwtToken(user, isVerifiedClaim: false, expiresInDays: 7);
        return new AuthResponse(unverifiedToken, null);
    }

    public async Task<AuthResponse> LoginAsync(LoginUserRequest request, CancellationToken ct = default)
    {
        var user = await _db.Set<UserAccount>()
            .FirstOrDefaultAsync(u => u.Email == request.Email.ToLowerInvariant(), ct);

        if (user == null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
            throw new UnauthorizedAccessException("Invalid email or password.");

        var profile = MapToProfile(user);

        if (!user.IsVerified)
        {
            var unverifiedToken = GenerateJwtToken(user, isVerifiedClaim: false, expiresInDays: 7);
            return new AuthResponse(unverifiedToken, profile);
        }

        var verifiedToken = GenerateJwtToken(user, isVerifiedClaim: true, expiresInDays: 1);
        return new AuthResponse(verifiedToken, profile);
    }

    public async Task<AuthResponse> VerifyAsync(Guid userId, VerifyUserRequest request, CancellationToken ct = default)
    {
        var user = await _db.Set<UserAccount>().FindAsync(new object[] { userId }, ct);
        if (user == null) 
            throw new KeyNotFoundException("User record not found.");

        if (!user.Verify(request.VerificationCode))
            throw new InvalidOperationException("Invalid or expired verification code.");

        await _db.SaveChangesAsync(ct);

        var verifiedToken = GenerateJwtToken(user, isVerifiedClaim: true, expiresInDays: 1);
        var profile = MapToProfile(user);

        return new AuthResponse(verifiedToken, profile);
    }

    private string GenerateJwtToken(UserAccount user, bool isVerifiedClaim, int expiresInDays)
    {
        var jwtSecret = _configuration["Jwt:Secret"] ?? "SUPER_SECRET_KEY_FOR_JWT_TOKEN_GENERATION_32_BYTES";
        var jwtIssuer = _configuration["Jwt:Issuer"] ?? "BrokerageCore";

        var tokenHandler = new JwtSecurityTokenHandler();
        var key = Encoding.UTF8.GetBytes(jwtSecret);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role.ToString()), // Standard ASP.NET Core Role claim
            new("is_verified", isVerifiedClaim.ToString().ToLowerInvariant())
        };

        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Expires = DateTime.UtcNow.AddDays(expiresInDays),
            Issuer = jwtIssuer,
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256Signature)
        };

        var token = tokenHandler.CreateToken(tokenDescriptor);
        return tokenHandler.WriteToken(token);
    }

    private static UserProfileResponse MapToProfile(UserAccount user) => new(
        user.Id,
        user.Email,
        user.FirstName,
        user.LastName,
        user.Role,
        user.IsVerified,
        user.CreatedAt
    );
}