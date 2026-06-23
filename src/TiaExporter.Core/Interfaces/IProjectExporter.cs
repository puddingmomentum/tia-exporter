using System.Threading;
using TiaExporter.Core.Models;

namespace TiaExporter.Core.Interfaces;

public interface IProjectExporter
{
    void Export(ProjectContext project, ExportOptions options, CancellationToken ct = default);
}