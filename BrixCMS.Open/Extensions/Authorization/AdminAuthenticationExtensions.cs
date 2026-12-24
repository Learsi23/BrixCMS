using Microsoft.AspNetCore.Authentication.Cookies;

namespace BrixCMS.Open.Extensions.Authorization;

/// <summary>
/// Admin cookie authentication, shared by Program.cs and AddBrixCms() so both hosts get the same
/// cookie settings and the same per-request revalidation (<see cref="AdminCookieEvents"/>).
/// </summary>
public static class AdminAuthenticationExtensions
{
    public static IServiceCollection AddAdminCookieAuthentication(this IServiceCollection services, string cookieName)
    {
        services.AddScoped<AdminCookieEvents>();

        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(CookieAuthenticationDefaults.AuthenticationScheme, options =>
            {
                options.Cookie.Name = cookieName;
                options.Cookie.HttpOnly = true;
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                options.Cookie.SameSite = SameSiteMode.Strict;
                options.ExpireTimeSpan = TimeSpan.FromHours(24);
                options.SlidingExpiration = true;
                options.LoginPath = "/admin/manager";
                // The Security page is the one Manager page every signed-in admin can open. /Manager itself
                // needs the "pages" permission, so sending people there would redirect forever.
                options.AccessDeniedPath = "/Manager/Admins";
                options.EventsType = typeof(AdminCookieEvents);
            });

        return services;
    }
}
