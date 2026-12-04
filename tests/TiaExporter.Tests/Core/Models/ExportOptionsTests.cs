using TiaExporter.Core.Enums;
using TiaExporter.Core.Models;
using Xunit;

namespace TiaExporter.Tests.Core.Models;

public class ExportOptionsTests
{
    [Fact]
    public void EffectiveExportMode_SkipReferences_ShouldRemoveReferenceFromAll()
    {
        var options = new ExportOptions { ExportMode = ExportMode.All, SkipReferences = true };

        Assert.False(options.EffectiveExportMode.HasFlag(ExportMode.Reference));
        Assert.Equal(ExportMode.All & ~ExportMode.Reference, options.EffectiveExportMode);
    }

    [Fact]
    public void EffectiveExportMode_WithoutSkipReferences_ShouldKeepMode()
    {
        var options = new ExportOptions { ExportMode = ExportMode.All };

        Assert.Equal(ExportMode.All, options.EffectiveExportMode);
    }

    [Fact]
    public void EffectiveExportMode_SkipReferences_ShouldKeepOtherModes()
    {
        var options = new ExportOptions { ExportMode = ExportMode.Block | ExportMode.Reference, SkipReferences = true };

        Assert.Equal(ExportMode.Block, options.EffectiveExportMode);
    }

    [Fact]
    public void Defaults_ShouldNotCompileOrSkipReferences()
    {
        var options = new ExportOptions();

        Assert.False(options.Compile);
        Assert.False(options.SkipReferences);
        Assert.Null(options.ReferenceSkipPattern);
    }
}
