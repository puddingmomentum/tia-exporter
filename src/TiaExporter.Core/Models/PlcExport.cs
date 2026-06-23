using System.Collections.Generic;

namespace TiaExporter.Core.Models;

public sealed class PlcExport
{
    public string PlcName { get; set; } = string.Empty;
    public List<ExportResult> Results { get; set; } = [];
}
