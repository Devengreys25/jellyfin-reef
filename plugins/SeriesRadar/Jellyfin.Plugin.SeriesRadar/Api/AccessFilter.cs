using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Data;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Database.Implementations.Enums;
using Jellyfin.Plugin.SeriesRadar.Radar;
using MediaBrowser.Controller.Library;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.SeriesRadar.Api;

/// <summary>Marks an endpoint anyone may call (it checks nothing, or checks by itself).</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class RadarOpenAttribute : Attribute
{
}

/// <summary>Marks an endpoint only administrators may call.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class RadarAdminAttribute : Attribute
{
}

/// <summary>
/// Lets in administrators, and the profiles an administrator enabled in the settings.
/// Everyone else gets 403.
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class RadarAccessAttribute : ActionFilterAttribute
{
    /// <summary>The claim Jellyfin puts the user id in.</summary>
    public const string UserIdClaim = "Jellyfin-UserId";

    /// <summary>Who is calling.</summary>
    /// <param name="context">The request.</param>
    /// <param name="admin">Whether they are an administrator.</param>
    /// <param name="allowed">Whether they may use Series Radar.</param>
    public static void Who(Microsoft.AspNetCore.Http.HttpContext context, out bool admin, out bool allowed)
    {
        admin = false;
        allowed = false;
        May(Caller(context), out admin, out allowed);
    }

    private static void May(User? user, out bool admin, out bool allowed)
    {
        admin = false;
        allowed = false;
        if (user is null || user.HasPermission(PermissionKind.IsDisabled))
        {
            return;
        }

        admin = user.HasPermission(PermissionKind.IsAdministrator);
        var n = user.Id.ToString("N");
        allowed = admin || (Plugin.Instance?.Configuration.AllowedUserIds ?? Array.Empty<string>())
            .Any(x => string.Equals(x?.Replace("-", string.Empty, StringComparison.Ordinal), n, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The series the caller may see: the same they see in Jellyfin.</summary>
    /// <param name="context">The request.</param>
    /// <returns>Series ids ("N"), or null for an administrator, who sees them all.</returns>
    public static HashSet<string>? Visible(Microsoft.AspNetCore.Http.HttpContext context)
    {
        Who(context, out var admin, out _);
        return admin ? null
            : Caller(context) is { } user ? context.RequestServices.GetRequiredService<SeriesReader>().VisibleTo(user) : new HashSet<string>();
    }

    /// <summary>
    /// The secret of the caller's own calendar address. Calendar apps can't sign in, so the address itself says whose it
    /// is: administrators have the one that shows every series, the others one that shows what they see in Jellyfin.
    /// </summary>
    /// <param name="context">The request.</param>
    /// <param name="secret">The secret in the settings.</param>
    /// <returns>What goes in the address.</returns>
    public static string CalendarToken(Microsoft.AspNetCore.Http.HttpContext context, string secret)
    {
        Who(context, out var admin, out _);
        return admin || Caller(context) is not { } user ? secret : Signed(user.Id, secret);
    }

    /// <summary>What a calendar address shows.</summary>
    /// <param name="context">The request.</param>
    /// <param name="token">What is in the address.</param>
    /// <param name="secret">The secret in the settings.</param>
    /// <param name="visible">The series to show, or null for all.</param>
    /// <returns>False when the address isn't valid, or its user may no longer use Series Radar.</returns>
    public static bool Calendar(Microsoft.AspNetCore.Http.HttpContext context, string token, string secret, out HashSet<string>? visible)
    {
        visible = null;
        if (string.IsNullOrEmpty(secret))
        {
            return false;
        }

        if (Same(token, secret))
        {
            return true;
        }

        if (token.Length < 32 || !Guid.TryParseExact(token[..32], "N", out var id) || !Same(token, Signed(id, secret)))
        {
            return false;
        }

        var user = context.RequestServices.GetRequiredService<IUserManager>().GetUserById(id);
        May(user, out var admin, out var allowed);
        if (allowed && !admin)
        {
            visible = context.RequestServices.GetRequiredService<SeriesReader>().VisibleTo(user!);
        }

        return allowed;
    }

    private static string Signed(Guid user, string secret) => user.ToString("N")
        + Convert.ToHexString(System.Security.Cryptography.HMACSHA256.HashData(System.Text.Encoding.UTF8.GetBytes(secret), System.Text.Encoding.UTF8.GetBytes("calendar " + user.ToString("N"))))[..32].ToLowerInvariant();

    private static bool Same(string a, string b) =>
        System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(System.Text.Encoding.UTF8.GetBytes(a), System.Text.Encoding.UTF8.GetBytes(b));

    private static User? Caller(Microsoft.AspNetCore.Http.HttpContext context) =>
        Guid.TryParse(context.User.FindFirst(UserIdClaim)?.Value, out var id) && id != Guid.Empty
            ? context.RequestServices.GetRequiredService<IUserManager>().GetUserById(id)
            : null;

    /// <inheritdoc />
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        var meta = context.ActionDescriptor.EndpointMetadata;
        if (meta.OfType<RadarOpenAttribute>().Any())
        {
            return;
        }

        Who(context.HttpContext, out var admin, out var allowed);
        if (!allowed || (!admin && meta.OfType<RadarAdminAttribute>().Any()))
        {
            context.Result = new StatusCodeResult(403);
        }
        else if (!admin && context.RouteData.Values["id"] is string series && Visible(context.HttpContext)?.Contains(series) == false)
        {
            context.Result = new NotFoundResult();
        }
    }
}
