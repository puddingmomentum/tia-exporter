using TiaExporter.Core.Enums;

namespace TiaExporter.Core.Models;

/// <summary>
/// Options for PLC tag table export.
/// </summary>
public sealed class TagTableExportOptions
{
    public string OutputDirectory { get; }
    public bool KeepFolderStructure { get; }

    public TagTableExportOptions(string outputDirectory, bool keepFolderStructure = false)
    {
        OutputDirectory = outputDirectory ?? throw new ArgumentNullException(nameof(outputDirectory));
        KeepFolderStructure = keepFolderStructure;
    }
}