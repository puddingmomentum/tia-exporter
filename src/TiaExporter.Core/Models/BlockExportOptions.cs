using TiaExporter.Core.Enums;

namespace TiaExporter.Core.Models;

public sealed class BlockExportOptions
{
    public string OutputDirectory { get; }
    public SclFormat SclFormat { get; }
    public StlFormat StlFormat { get; }
    public LadFormat LadFormat { get; }
    public DbFormat DbFormat { get; }
    public SafetyDbFormat SafetyDbFormat { get; }
    public bool KeepFolderStructure { get; }

    public BlockExportOptions(
        string outputDirectory,
        SclFormat sclFormat = SclFormat.ExternalSource,
        StlFormat stlFormat = StlFormat.ExternalSource,
        LadFormat ladFormat = LadFormat.SimaticML,
        DbFormat dbFormat = DbFormat.ExternalSource,
        SafetyDbFormat safetyDbFormat = SafetyDbFormat.SimaticML,
        bool keepFolderStructure = false)
    {
        OutputDirectory = outputDirectory ?? throw new ArgumentNullException(nameof(outputDirectory));
        SclFormat = sclFormat;
        StlFormat = stlFormat;
        LadFormat = ladFormat;
        DbFormat = dbFormat;
        SafetyDbFormat = safetyDbFormat;
        KeepFolderStructure = keepFolderStructure;
    }
}