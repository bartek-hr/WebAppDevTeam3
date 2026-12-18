using GameShelf.Server.Shared;
using Microsoft.Extensions.Time.Testing;

namespace GameShelf.Server.Tests.Infrastructure;

public class ClubClockTests
{
    // Summer time is UTC+2, winter time UTC+1: the Dutch date flips before UTC midnight
    [Theory]
    [InlineData("2026-06-15T21:59:00Z", "2026-06-15")]
    [InlineData("2026-06-15T22:00:00Z", "2026-06-16")]
    [InlineData("2026-06-15T22:30:00Z", "2026-06-16")]
    [InlineData("2026-01-15T22:59:00Z", "2026-01-15")]
    [InlineData("2026-01-15T23:30:00Z", "2026-01-16")]
    public void Club_today_is_the_dutch_date_whatever_the_server_timezone(string utcNow, string expected)
    {
        var clock = new FakeTimeProvider(DateTimeOffset.Parse(utcNow));

        Assert.Equal(DateOnly.Parse(expected), clock.ClubToday());
    }
}
