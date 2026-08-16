using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace brokerage.core.jwt;

public class JwtVerificationMiddleware
{
    private readonly RequestDelegate _next;

    public JwtVerificationMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, IConfiguration configuration)
    {
        var authHeader = context.Request.Headers["Authorization"].FirstOrDefault();

        if (!string.IsNullOrEmpty(authHeader) && authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            var token = authHeader["Bearer ".Length..].Trim();
            var userPrincipal = ValidateAndDecodeJwt(token, configuration);

            if (userPrincipal != null)
            {
                // Attach the structured model to HttpContext.Items
                context.SetJwtUser(userPrincipal?.User);

                // Attach ClaimsPrincipal to HttpContext.User for [Authorize] compatibility
                context.User = userPrincipal?.ClaimsPrincipal;
            }
        }

        await _next(context);
    }

    private static (JwtUserPrincipal User, ClaimsPrincipal ClaimsPrincipal)? ValidateAndDecodeJwt(
        string token, 
        IConfiguration configuration)
    {
        try
        {
            var secret = configuration["JwtSettings:Secret"];
            if (string.IsNullOrEmpty(secret))
                return null;

            var issuer = configuration["JwtSettings:Issuer"] ?? "brokerage-api";
            var audience = configuration["JwtSettings:Audience"] ?? "brokerage-clients";

            var handler = new JsonWebTokenHandler();
            var validationParameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)),
                ValidateIssuer = true,
                ValidIssuer = issuer,
                ValidateAudience = true,
                ValidAudience = audience,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromMinutes(1)
            };

            var result = handler.ValidateToken(token, validationParameters);
            if (!result.IsValid)
                return null;

            var jwtToken = result.SecurityToken as JsonWebToken;
            if (jwtToken == null)
                return null;

            // Extract Claims
            var userIdStr = jwtToken.Claims.FirstOrDefault(c => c.Type == JwtRegisteredClaimNames.Sub)?.Value;
            var email = jwtToken.Claims.FirstOrDefault(c => c.Type == JwtRegisteredClaimNames.Email)?.Value ?? string.Empty;
            var phone = jwtToken.Claims.FirstOrDefault(c => c.Type == "phone")?.Value ?? string.Empty;
            var kycStatus = jwtToken.Claims.FirstOrDefault(c => c.Type == "kyc_status")?.Value ?? bool.FalseString;

            if (!Guid.TryParse(userIdStr, out var userId))
                return null;
                
            var userPrincipal = new JwtUserPrincipal(
                UserId: userId,
                Email: email,
                KycStatus: kycStatus == bool.TrueString
            );

            var claimsIdentity = new ClaimsIdentity(jwtToken.Claims, "JwtBearer");
            var claimsPrincipal = new ClaimsPrincipal(claimsIdentity);

            return (userPrincipal, claimsPrincipal);
        }
        catch
        {
            // Token validation failed (invalid signature, expired, corrupted string, etc.)
            return null;
        }
    }
}