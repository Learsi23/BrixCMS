using System.Threading.RateLimiting;

namespace BrixCMS.Open.Services;

/// <summary>
/// Per-client message limit for the public AI chatbot. Chat messages travel over the Blazor
/// circuit, which the HTTP rate limiter never sees, so the Chat component asks this service before
/// every model call — otherwise any visitor could burn through the site owner's AI quota.
/// </summary>
public sealed class ChatRateLimiter : IDisposable
{
    /// <summary>Longest user message sent to the model.</summary>
    public const int MaxMessageLength = 2000;

    /// <summary>Only the most recent messages are sent as context, so cost can't grow without bound.</summary>
    public const int MaxHistoryMessages = 20;

    private readonly PartitionedRateLimiter<string> _limiter;

    public ChatRateLimiter(IConfiguration configuration)
    {
        var perMinute = configuration.GetValue("Chat:MessagesPerMinute", 10);
        _limiter = PartitionedRateLimiter.Create<string, string>(clientKey =>
            RateLimitPartition.GetFixedWindowLimiter(clientKey, _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = perMinute,
                Window      = TimeSpan.FromMinutes(1),
                QueueLimit  = 0,
            }));
    }

    /// <summary>Consumes one message from <paramref name="clientKey"/>'s budget; false when exhausted.</summary>
    public bool TryAcquire(string clientKey)
    {
        using var lease = _limiter.AttemptAcquire(clientKey);
        return lease.IsAcquired;
    }

    public void Dispose() => _limiter.Dispose();
}
