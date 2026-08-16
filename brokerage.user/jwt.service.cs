using System.Security.Claims;
using System.Text;
using brokerage.user.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace brokerage.user;

public interface IJwtTokenService
{
    (string Token, DateTime ExpiresAt) GenerateToken(UserAccount user);
}

public class JwtTokenService : IJwtTokenService
{
    private readonly IConfiguration _configuration;

    public JwtTokenService(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public (string Token, DateTime ExpiresAt) GenerateToken(UserAccount user)
    {
        var secret = _configuration["JwtSettings:Secret"] 
            ?? throw new InvalidOperationException("JwtSettings:Secret is not configured.");
        var issuer = _configuration["JwtSettings:Issuer"] ?? "brokerage-api";
        var audience = _configuration["JwtSettings:Audience"] ?? "brokerage-clients";
        var expiryMinutes = Convert.ToDouble(_configuration["JwtSettings:ExpiryInMinutes"] ?? "120");

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var expiresAt = DateTime.UtcNow.AddMinutes(expiryMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new("phone", user.Phone),
            new("email_verified", user.IsEmailVerified.ToString().ToLowerInvariant()),
            new("phone_verified", user.IsPhoneVerified.ToString().ToLowerInvariant()),
            new("kyc_status", user.KycProfile?.Status.ToString() ?? KycStatus.Unverified.ToString())
        };

        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Issuer = issuer,
            Audience = audience,
            Expires = expiresAt,
            SigningCredentials = credentials
        };

        var handler = new JsonWebTokenHandler();
        string token = handler.CreateToken(tokenDescriptor);

        return (token, expiresAt);
    }
}