using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace MagentaPress.Infrastructure.Auth;

/// <summary>
/// Restricts an admin action to admins of a specific store. Apply alongside the capability policy
/// (e.g. [Authorize(Policy = Policies.Products)]): the policy proves the caller is an admin with the
/// capability; this filter proves they manage THIS store. An unscoped SuperAdmin ("both") passes for
/// either store. Use "magenta_press" for Magenta Press admin endpoints and "estore" for eStore ones.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public class StoreScopeAttribute : Attribute, IAuthorizationFilter
{
    private readonly string _store;
    public StoreScopeAttribute(string store) => _store = store;

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var current = context.HttpContext.RequestServices.GetService(typeof(ICurrentUser)) as ICurrentUser;
        if (current is null || !current.CanManageStore(_store))
            context.Result = new ObjectResult(new { error = "WRONG_STORE", message = $"Your admin account does not manage the '{_store}' store." })
            { StatusCode = 403 };
    }
}

/// <summary>Canonical store wire values, to avoid magic strings in controllers.</summary>
public static class StoreNames
{
    public const string MagentaPress = "magenta_press";
    public const string Estore = "estore";
}
