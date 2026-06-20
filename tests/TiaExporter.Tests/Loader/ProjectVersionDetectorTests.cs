using TiaExporter.Loader;
using TiaExporter.Core.Enums;
using Xunit;

namespace TiaExporter.Tests.Loader;

public class ProjectVersionDetectorTests
{
    [Theory]
    [InlineData("Project.ap17", TiaVersion.V17)]
    [InlineData("Project.zap17", TiaVersion.V17)]
    [InlineData("Project.ap18", TiaVersion.V18)]
    [InlineData("Project.zap18", TiaVersion.V18)]
    [InlineData("Project.ap19", TiaVersion.V19)]
    [InlineData("Project.zap19", TiaVersion.V19)]
    [InlineData("Project.ap20", TiaVersion.V20)]
    [InlineData("Project.zap20", TiaVersion.V20)]
    public void DetectFromExtension_KnownExtensions_ReturnsCorrectVersion(string filePath, TiaVersion expected)
    {
        var result = ProjectVersionDetector.DetectFromExtension(filePath);
        Assert.Equal(expected, result);
    }

    [Fact]
    public void DetectFromExtension_UnknownExtension_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            ProjectVersionDetector.DetectFromExtension("Project.txt"));
    }

    [Theory]
    [InlineData(@"D:\Projects\Test.ap20")]
    [InlineData(@"C:\Data\MyProject.zap18")]
    public void DetectFromExtension_WithFullPath_DetectsCorrectly(string filePath)
    {
        // Should not throw for known extensions
        var version = ProjectVersionDetector.DetectFromExtension(filePath);
        Assert.True(Enum.IsDefined(typeof(TiaVersion), version));
    }
}