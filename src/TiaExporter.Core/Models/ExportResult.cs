using Newtonsoft.Json;

namespace TiaExporter.Core.Models;

public sealed class ExportResult
{
    public string ExportType { get; set; } = string.Empty;
    public string ExportTime { get; set; } = string.Empty;
    public int SuccessCount { get; set; }
    public int FailureCount { get; set; }

    /// <summary>
    /// Optional remark, e.g. why an export type could not be exported. Omitted from JSON when null.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public string? Note { get; set; }
}
