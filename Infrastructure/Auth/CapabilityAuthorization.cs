using Microsoft.AspNetCore.Authorization;

namespace MagentaPress.Infrastructure.Auth;

/// <summary>Authorization requirement: the caller must hold a specific admin capability.</summary>
public class CapabilityRequirement : IAuthorizationRequirement
{
    public string Capability { get; }
    public CapabilityRequirement(string capability) => Capability = capability;
}

/// <summary>Grants access when the user's token carries the required capability claim.</summary>
public class CapabilityHandler : AuthorizationHandler<CapabilityRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, CapabilityRequirement requirement)
    {
        var hasCap = context.User.FindAll(CustomClaims.Capability)
            .Any(c => string.Equals(c.Value, requirement.Capability, StringComparison.OrdinalIgnoreCase));
        if (hasCap) context.Succeed(requirement);
        return Task.CompletedTask;
    }
}

/// <summary>Policy names, one per capability, registered in Program.cs.</summary>
public static class Policies
{
    public const string Products  = "cap:products";
    public const string Orders    = "cap:orders";
    public const string Content   = "cap:content";
    public const string Customers = "cap:customers";
    public const string Settings  = "cap:settings";
    public const string Roles     = "cap:roles";
}
