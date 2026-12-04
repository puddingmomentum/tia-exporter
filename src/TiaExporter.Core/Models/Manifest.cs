using System.Collections.Generic;

namespace TiaExporter.Core.Models;

public sealed class Manifest
{
    public string ProjectName { get; set; } = string.Empty;
    public string TiaVersion { get; set; } = string.Empty;
    public string ExportTime { get; set; } = string.Empty;
    public string ExporterVersion { get; set; } = string.Empty;
    public List<string> Plcs { get; set; } = [];
    public ExportResult? HardwareExport { get; set; }
    public List<PlcExport> PlcExports { get; set; } = [];
    public List<string> Hmis { get; set; } = [];
    public List<HmiExport> HmiExports { get; set; } = [];
}
