using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace BrixCMS.Open.Extensions;

/// <summary>
/// Rate-limit policies, shared by Program.cs and AddBrixCms(). Every bucket is partitioned per
/// client IP, so one abusive client can no longer exhaust a bucket shared with everyone else —
/// the old single global "login" window let 5 bad attempts from anyone lock the owner out.
/// Behind a reverse proxy, enable ForwardedHeaders so RemoteIpAddress is the real client IP.
/// </summary>
public static class RateLimitPolicies
{
    public const string Login      = "login";
    public const string TwoFactor  = "two-factor";
    public const string PublicApi  = "public-api";
    public const string Newsletter = "newsletter";
    public const string Images     = "images";
    public const string Ai         = "ai";

    public static IServiceCollection AddBrixRateLimiting(
        this IServiceCollection services, int loginPerMinute = 5, int aiPerMinute = 20)
    {
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            o.AddPolicy(Login,      ctx => PerIp(ctx, loginPerMinute));
            o.AddPolicy(TwoFactor,  ctx => PerIp(ctx, 5));
            o.AddPolicy(PublicApi,  ctx => PerIp(ctx, 120));
            o.AddPolicy(Newsletter, ctx => PerIp(ctx, 5));
            o.AddPolicy(Images,     ctx => PerIp(ctx, 300));   // each distinct resize is a full decode
            o.AddPolicy(Ai,         ctx => PerIp(ctx, aiPerMinute));

            // Safety net for every routed request (static files are served before the limiter runs).
            o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx => PerIp(ctx, 600));

            o.OnRejected = async (ctx, token) =>
            {
                if (ctx.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                    ctx.HttpContext.Response.Headers.RetryAfter = ((int)retryAfter.TotalSeconds).ToString();
                ctx.HttpContext.Response.ContentType = "text/plain; charset=utf-8";
                await ctx.HttpContext.Response.WriteAsync("Too many requests. Please wait a minute and try again.", token);
            };
        });

        return services;
    }

    private static RateLimitPartition<string> PerIp(HttpContext ctx, int permitsPerMinute) =>
        RateLimitPartition.GetFixedWindowLimiter(
            ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitsPerMinute,
                Window      = TimeSpan.FromMinutes(1),
                QueueLimit  = 0,
            });
}
