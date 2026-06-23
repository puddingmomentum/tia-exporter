using System.Collections.Generic;
using System.Threading;
using TiaExporter.Core.Models;

namespace TiaExporter.Core.Interfaces;

public interface IWorkerScheduler
{
    IReadOnlyList<WorkerOutput> Schedule(
        IReadOnlyList<ProjectInfo> projects,
        ExportOptions options,
        CancellationToken ct = default);
}