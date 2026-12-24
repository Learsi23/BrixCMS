using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.Mvc.Authorization;

namespace BrixCMS.Open.Extensions.Authorization;

/// <summary>
/// Default-deny for the Manager area: every controller there requires a signed-in admin unless it
/// opts out with [AllowAnonymous] (only LoginController does). A new Manager controller is therefore
/// protected even if nobody remembers to add an attribute. Permission-specific rules still go on the
/// controller or action with [Authorize(Policy = "Permission:...")] and stack on top of this.
/// </summary>
public sealed class ManagerAreaAuthorizationConvention : IControllerModelConvention
{
    private static readonly AuthorizationPolicy SignedInAdmin =
        new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();

    public void Apply(ControllerModel controller)
    {
        if (!controller.RouteValues.TryGetValue("area", out var area) ||
            !string.Equals(area, "Manager", StringComparison.OrdinalIgnoreCase))
            return;

        if (controller.Attributes.OfType<IAllowAnonymous>().Any())
            return;

        controller.Filters.Add(new AuthorizeFilter(SignedInAdmin));
        // Admins still on the default/recovery password are held on the Security page.
        controller.Filters.Add(new RequirePasswordChangeFilter());
    }
}
