namespace TiaExporter.Core.Models;

/// <summary>
/// Options for classic WinCC (Comfort/Advanced) HMI export.
/// One sub-directory per HMI is created under <see cref="OutputDirectory"/>.
/// </summary>
public sealed class HmiExportOptions
{
    public string OutputDirectory { get; }
    public string? HmiFilter { get; }
    public bool Probe { get; }
    public bool IncrementalUpdate { get; }

    public HmiExportOptions(
        string outputDirectory,
        string? hmiFilter = null,
        bool probe = false,
        bool incrementalUpdate = false)
    {
        OutputDirectory = outputDirectory ?? throw new ArgumentNullException(nameof(outputDirectory));
        HmiFilter = hmiFilter;
        Probe = probe;
        IncrementalUpdate = incrementalUpdate;
    }
}
