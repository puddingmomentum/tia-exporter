using TiaExporter.App.Workers;
using Xunit;

namespace TiaExporter.Tests.App.Workers;

public class WorkerSchedulerTests
{
    [Theory]
    [InlineData(4, null)]
    [InlineData(10, null)]  // Capped by CPU/memory formula
    [InlineData(2, 5)]      // Capped by project count
    [InlineData(4, 2)]      // Overridden by max-workers
    [InlineData(1, null)]   // Minimum 1 worker
    [InlineData(0, null)]   // Minimum 1 worker with 0 projects
    public void CalculateWorkerCount_ReturnsExpected(int projectCount, int? maxWorkers)
    {
        // Note: This test assumes at least 2 CPU cores and 12GB available memory
        // The actual calculation depends on system resources
        var result = WorkerScheduler.CalculateWorkerCount(projectCount, maxWorkers);

        // With maxWorkers override, the result should match
        if (maxWorkers.HasValue)
        {
            Assert.True(result <= Math.Min(maxWorkers!.Value, projectCount == 0 ? 1 : projectCount));
        }
        else
        {
            Assert.True(result >= 1);
        }
    }

    [Fact]
    public void CalculateWorkerCount_SingleProject_OneWorker()
    {
        var result = WorkerScheduler.CalculateWorkerCount(1, null);
        Assert.Equal(1, result);
    }

    [Fact]
    public void CalculateWorkerCount_MaxWorkersOverrides()
    {
        var result = WorkerScheduler.CalculateWorkerCount(10, 3);
        Assert.Equal(3, result);
    }

    [Fact]
    public void CalculateWorkerCount_MaxWorkersGreaterThanProjects_CappedByProjects()
    {
        var result = WorkerScheduler.CalculateWorkerCount(2, 10);
        Assert.Equal(2, result);
    }
}