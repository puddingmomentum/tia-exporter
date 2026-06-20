using System.Collections.Generic;

namespace TiaExporter.Core.Models;

public sealed class WorkerOutput
{
    public bool Success { get; set; }
    public long DurationMs { get; set; }
    public List<string> Warnings { get; set; } = [];
    public string? ErrorMessage { get; set; }
}