using TiaExporter.Core.Enums;

namespace TiaExporter.Core.Models;

public sealed class ExportOptions
{
    public string InputDirectory { get; set; } = string.Empty;
    public string OutputDirectory { get; set; } = string.Empty;
    public string? LogFilePath { get; set; }
    public PortalMode PortalMode { get; set; } = PortalMode.WithoutUserInterface;
    public bool KeepFolderStructure { get; set; }
    public ExportMode ExportMode { get; set; } = ExportMode.All;

    public SclFormat SclFormat { get; set; } = SclFormat.ExternalSource;
    public StlFormat StlFormat { get; set; } = StlFormat.ExternalSource;
    public LadFormat LadFormat { get; set; } = LadFormat.SimaticML;
    public DbFormat DbFormat { get; set; } = DbFormat.ExternalSource;
    public UdtFormat UdtFormat { get; set; } = UdtFormat.ExternalSource;
    public SafetyDbFormat SafetyDbFormat { get; set; } = SafetyDbFormat.SimaticML;
    public SafetyUdtFormat SafetyUdtFormat { get; set; } = SafetyUdtFormat.SimaticML;

    public string? UmacUser { get; set; }
    public string? UmacPassword { get; set; }
    public int? MaxWorkers { get; set; }
    public string? ProjectFilter { get; set; }
    public bool IncrementalUpdate { get; set; }
}