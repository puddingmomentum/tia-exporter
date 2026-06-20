using TiaExporter.Core.Enums;

namespace TiaExporter.Core.Models;

public sealed class WorkerInput
{
    public string ProjectPath { get; set; } = string.Empty;
    public string OutputDirectory { get; set; } = string.Empty;
    public ExportOptions Options { get; set; } = new();
}