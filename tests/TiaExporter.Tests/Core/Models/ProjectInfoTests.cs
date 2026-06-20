using TiaExporter.Core.Enums;
using TiaExporter.Core.Models;
using Xunit;

namespace TiaExporter.Tests.Core.Models;

public class ProjectInfoTests
{
    [Fact]
    public void Constructor_SetsProperties()
    {
        var info = new ProjectInfo(@"D:\Projects\Test.ap20", "Test", TiaVersion.V20);

        Assert.Equal(@"D:\Projects\Test.ap20", info.FilePath);
        Assert.Equal("Test", info.ProjectName);
        Assert.Equal(TiaVersion.V20, info.Version);
    }

    [Fact]
    public void Constructor_NullFilePath_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new ProjectInfo(null!, "Test", TiaVersion.V20));
    }

    [Fact]
    public void Constructor_NullProjectName_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new ProjectInfo("path", null!, TiaVersion.V20));
    }
}