using System;
using System.Linq;
using Jellyfin.Data;
using Jellyfin.Database.Implementations.Enums;
using MediaBrowser.Controller.Library;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.HealthCheck.Api;

/// <summary>Marks an endpoint anyone may call (it checks nothing, or checks by itself).</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class HealthCheckOpenAttribute : Attribute
{
}

/// <summary>Marks an endpoint only administrators may call.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class HealthCheckAdminAttribute : Attribute
{
}

/// <summary>
/// Lets in administrators, and the profiles an administrator enabled in the settings.
/// Everyone else gets 403.
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class HealthCheckAccessAttribute : ActionFilterAttribute
{
    /// <summary>The claim Jellyfin puts the user id in.</summary>
    public const string UserIdClaim = "Jellyfin-UserId";

    /// <summary>Who is calling.</summary>
    /// <param name="context">The request.</param>
    /// <param name="admin">Whether they are an administrator.</param>
    /// <param name="allowed">Whether they may use Health Check.</param>
    public static void Who(Microsoft.AspNetCore.Http.HttpContext context, out bool admin, out bool allowed)
    {
        admin = false;
        allowed = false;
        var value = context.User.FindFirst(UserIdClaim)?.Value;
        if (!Guid.TryParse(value, out var id) || id == Guid.Empty)
        {
            return;
        }

        var user = context.RequestServices.GetRequiredService<IUserManager>().GetUserById(id);
        if (user is null || user.HasPermission(PermissionKind.IsDisabled))
        {
            return;
        }

        admin = user.HasPermission(PermissionKind.IsAdministrator);
        var n = id.ToString("N");
        allowed = admin || (Plugin.Instance?.Configuration.AllowedUserIds ?? Array.Empty<string>())
            .Any(x => string.Equals(x?.Replace("-", string.Empty, StringComparison.Ordinal), n, StringComparison.OrdinalIgnoreCase));
    }

    /// <inheritdoc />
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        var meta = context.ActionDescriptor.EndpointMetadata;
        if (meta.OfType<HealthCheckOpenAttribute>().Any())
        {
            return;
        }

        Who(context.HttpContext, out var admin, out var allowed);
        if (!allowed || (!admin && meta.OfType<HealthCheckAdminAttribute>().Any()))
        {
            context.Result = new StatusCodeResult(403);
        }
    }
}
