namespace brokerage.core.jwt;

public record JwtUserPrincipal(
    Guid UserId,
    string Email,
    bool KycStatus
);

public static class HttpContextExtensions
{
    private const string UserPrincipalKey = "JwtUserPrincipal";

    public static void SetJwtUser(this HttpContext context, JwtUserPrincipal user)
    {
        context.Items[UserPrincipalKey] = user;
    }

    public static JwtUserPrincipal? GetJwtUser(this HttpContext context)
    {
        return context.Items[UserPrincipalKey] as JwtUserPrincipal;
    }
}