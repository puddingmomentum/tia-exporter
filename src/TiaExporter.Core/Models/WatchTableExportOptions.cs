using TiaExporter.Core.Enums;

namespace TiaExporter.Core.Models;

/// <summary>
/// Options for PLC watch table export.
/// </summary>
public sealed class WatchTableExportOptions
{
    public string OutputDirectory { get; }
    public bool KeepFolderStructure { get; }

    public WatchTableExportOptions(string outputDirectory, bool keepFolderStructure = false)
    {
        OutputDirectory = outputDirectory ?? throw new ArgumentNullException(nameof(outputDirectory));
        KeepFolderStructure = keepFolderStructure;
    }
}