namespace brokerage.core.jwt;

using Microsoft.AspNetCore.Builder;

public static class JwtMiddlewareExtensions
{
    /// <summary>
    /// Adds the custom JWT verification and decoding middleware to the HTTP request pipeline.
    /// </summary>
    public static IApplicationBuilder UseBrokerageJwtVerification(this IApplicationBuilder builder)
    {
        return builder.UseMiddleware<JwtVerificationMiddleware>();
    }
}