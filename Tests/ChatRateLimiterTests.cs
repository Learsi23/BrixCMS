using BrixCMS.Open.Services;
using Microsoft.Extensions.Configuration;

namespace BrixCMS.Open.Tests;

public class ChatRateLimiterTests
{
    private static ChatRateLimiter Create(int perMinute) =>
        new(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Chat:MessagesPerMinute"] = perMinute.ToString() })
            .Build());

    [Fact]
    public void AllowsTheConfiguredBudgetThenRefuses()
    {
        using var limiter = Create(3);

        Assert.True(limiter.TryAcquire("1.2.3.4"));
        Assert.True(limiter.TryAcquire("1.2.3.4"));
        Assert.True(limiter.TryAcquire("1.2.3.4"));
        Assert.False(limiter.TryAcquire("1.2.3.4"));
    }

    [Fact]
    public void EachClientHasItsOwnBudget()
    {
        using var limiter = Create(1);

        Assert.True(limiter.TryAcquire("1.2.3.4"));
        Assert.False(limiter.TryAcquire("1.2.3.4"));
        Assert.True(limiter.TryAcquire("5.6.7.8"));
    }

    [Fact]
    public void DefaultsToTenPerMinute()
    {
        using var limiter = new ChatRateLimiter(new ConfigurationBuilder().Build());

        for (var i = 0; i < 10; i++)
            Assert.True(limiter.TryAcquire("visitor"));
        Assert.False(limiter.TryAcquire("visitor"));
    }
}
