using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using SchoolManager.Services.Helpers;
using SchoolManager.Services.Implementations;

namespace SchoolManager.Tests;

public class SchoolClockTests
{
    [Theory]
    [InlineData("2026-12-15T04:59:00Z", 2026, 12, 14)]
    [InlineData("2026-12-15T05:01:00Z", 2026, 12, 15)]
    [InlineData("2027-08-20T04:59:00Z", 2027, 8, 19)]
    [InlineData("2027-08-20T05:01:00Z", 2027, 8, 20)]
    public void Today_FollowsTheSchoolLocalDate(string utc, int year, int month, int day)
    {
        var clock = new FixedTimeProvider(DateTimeOffset.Parse(utc));
        var service = new TimeZoneService(Config(), NullLogger<TimeZoneService>.Instance, clock);

        Assert.Equal(new DateOnly(year, month, day), service.Today());
    }

    [Fact]
    public void PublishedQa_IgnoresTheSimulatedClock()
    {
        var previous = Environment.GetEnvironmentVariable("KRONOSCHOOL_QA");
        try
        {
            Environment.SetEnvironmentVariable("KRONOSCHOOL_QA", "1");
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SchoolClock:Utc"] = "2026-12-15T04:59:00Z"
            }).Build();

            var clock = SchoolClock.Resolve(SchoolClock.IsolatedEnvironment, config);

            Assert.Same(TimeProvider.System, clock);
        }
        finally
        {
            Environment.SetEnvironmentVariable("KRONOSCHOOL_QA", previous);
        }
    }

    [Fact]
    public void IsolatedProcess_UsesTheConfiguredInstant()
    {
        var previous = Environment.GetEnvironmentVariable("KRONOSCHOOL_QA");
        try
        {
            Environment.SetEnvironmentVariable("KRONOSCHOOL_QA", null);
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SchoolClock:Utc"] = "2026-12-15T04:59:00Z"
            }).Build();

            var clock = SchoolClock.Resolve(SchoolClock.IsolatedEnvironment, config);

            Assert.Equal(new DateTimeOffset(2026, 12, 15, 4, 59, 0, TimeSpan.Zero), clock.GetUtcNow());
        }
        finally
        {
            Environment.SetEnvironmentVariable("KRONOSCHOOL_QA", previous);
        }
    }

    private static IConfiguration Config() =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DateTime:DisplayTimeZoneId"] = "America/Panama"
        }).Build();
}
