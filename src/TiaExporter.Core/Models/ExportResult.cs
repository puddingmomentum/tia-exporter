namespace TiaExporter.Core.Models;

public sealed class ExportResult
{
    public string ExportType { get; set; } = string.Empty;
    public string ExportTime { get; set; } = string.Empty;
    public int SuccessCount { get; set; }
    public int FailureCount { get; set; }
}
