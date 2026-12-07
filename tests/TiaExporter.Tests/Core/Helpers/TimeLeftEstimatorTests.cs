using TiaExporter.Core.Helpers;
using Xunit;

namespace TiaExporter.Tests.Core.Helpers;

public class TimeLeftEstimatorTests
{
    [Fact]
    public void Estimate_UsesAverageTimePerItem()
    {
        var left = TimeLeftEstimator.Estimate(TimeSpan.FromSeconds(60), done: 30, total: 110);

        Assert.Equal(TimeSpan.FromSeconds(160), left);
    }

    [Fact]
    public void Estimate_BeforeFirstItem_IsUnknown()
    {
        Assert.Null(TimeLeftEstimator.Estimate(TimeSpan.FromSeconds(5), done: 0, total: 10));
    }

    [Fact]
    public void Estimate_WhenDone_IsZero()
    {
        Assert.Equal(TimeSpan.Zero, TimeLeftEstimator.Estimate(TimeSpan.FromSeconds(5), done: 10, total: 10));
    }

    [Theory]
    [InlineData(40, "about 40 s left")]
    [InlineData(200, "about 3 min 20 s left")]
    [InlineData(1500, "about 25 min left")]
    public void Format_ReadsNaturally(int seconds, string expected)
    {
        Assert.Equal(expected, TimeLeftEstimator.Format(TimeSpan.FromSeconds(seconds)));
    }

    [Fact]
    public void Format_Unknown_IsEmpty()
    {
        Assert.Equal("", TimeLeftEstimator.Format(null));
    }
}
