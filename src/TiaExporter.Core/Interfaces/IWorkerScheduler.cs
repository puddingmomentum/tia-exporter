using System.Collections.Generic;
using TiaExporter.Core.Models;

namespace TiaExporter.Core.Interfaces;

public interface IWorkerScheduler
{
    IReadOnlyList<WorkerOutput> Schedule(
        IReadOnlyList<ProjectInfo> projects,
        ExportOptions options);
}