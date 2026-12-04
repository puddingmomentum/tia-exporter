using TiaExporter.Core.Enums;
using Xunit;

namespace TiaExporter.Tests.Core.Enums;

public class ExportModeTests
{
    [Fact]
    public void All_ShouldIncludeAllIndividualModes()
    {
        var all = ExportMode.Hardware | ExportMode.Block | ExportMode.Tag | ExportMode.Udt
            | ExportMode.WatchTable | ExportMode.Reference | ExportMode.Hmi;

        Assert.Equal(ExportMode.All, all);
    }

    [Fact]
    public void Block_Alone_ShouldNotIncludeTag()
    {
        Assert.True(ExportMode.Block.HasFlag(ExportMode.Block));
        Assert.False(ExportMode.Block.HasFlag(ExportMode.Tag));
    }

    [Theory]
    [InlineData(ExportMode.Block)]
    [InlineData(ExportMode.Tag)]
    [InlineData(ExportMode.Udt)]
    [InlineData(ExportMode.WatchTable)]
    [InlineData(ExportMode.Reference)]
    [InlineData(ExportMode.Hardware)]
    [InlineData(ExportMode.Hmi)]
    public void IndividualModes_ShouldBeIncludedInAll(ExportMode mode)
    {
        Assert.True(ExportMode.All.HasFlag(mode));
    }

    [Fact]
    public void None_ShouldNotHaveAnyFlags()
    {
        Assert.Equal((ExportMode)0, ExportMode.None);
    }
}