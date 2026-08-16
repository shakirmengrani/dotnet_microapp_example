namespace brokerage.user.Authorization;

public class PermissionsConfig
{
    public Dictionary<string, List<string>> Roles { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}