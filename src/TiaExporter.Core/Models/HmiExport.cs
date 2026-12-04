using System.Collections.Generic;

namespace TiaExporter.Core.Models;

public sealed class HmiExport
{
    public string HmiName { get; set; } = string.Empty;
    public string DeviceName { get; set; } = string.Empty;
    public List<ExportResult> Results { get; set; } = [];
}
