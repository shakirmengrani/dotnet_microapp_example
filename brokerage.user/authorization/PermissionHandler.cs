using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;

namespace brokerage.user.Authorization;

public class PermissionRequirement : IAuthorizationRequirement
{
    public string Permission { get; }
    public PermissionRequirement(string permission) => Permission = permission;
}

public class PermissionHandler : AuthorizationHandler<PermissionRequirement>
{
    private readonly PermissionStore _permissionStore;

    public PermissionHandler(PermissionStore permissionStore)
    {
        _permissionStore = permissionStore;
    }

    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context, 
        PermissionRequirement requirement)
    {
        // Get user roles from JWT claims or Identity Principal
        var userRoles = context.User.Claims
            .Where(c => c.Type == ClaimTypes.Role || c.Type == "role")
            .Select(c => c.Value);

        // Check flat file to see if any assigned role contains the requested permission
        foreach (var role in userRoles)
        {
            if (_permissionStore.RoleHasPermission(role, requirement.Permission))
            {
                context.Succeed(requirement);
                break;
            }
        }

        return Task.CompletedTask;
    }
}