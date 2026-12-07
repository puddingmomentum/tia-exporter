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

    public string? HmiFilter { get; set; }
    public bool HmiProbe { get; set; }

    /// <summary>Compile each PLC's software before exporting it. The project is never saved.</summary>
    public bool Compile { get; set; }

    /// <summary>Leave out cross references, even when the export mode includes them.</summary>
    public bool SkipReferences { get; set; }

    /// <summary>Case-insensitive regex: blocks and UDTs whose name matches are not cross-referenced.</summary>
    public string? ReferenceSkipPattern { get; set; }

    /// <summary>
    /// Output folder of an earlier export (--previous-export). Cross references are queried again
    /// only for blocks and UDTs that may have changed since; the rest are copied from there.
    /// </summary>
    public string? PreviousExportDirectory { get; set; }

    /// <summary>
    /// The export mode actually run: <see cref="ExportMode"/> without
    /// <see cref="Enums.ExportMode.Reference"/> when <see cref="SkipReferences"/> is set.
    /// </summary>
    public ExportMode EffectiveExportMode =>
        SkipReferences ? ExportMode & ~ExportMode.Reference : ExportMode;
}