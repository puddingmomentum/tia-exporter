using System.Collections.Generic;
using System.Threading;
using TiaExporter.Core.Models;

namespace TiaExporter.Core.Interfaces;

public interface IHmiExporter
{
    IReadOnlyList<HmiExport> Export(HmiExportOptions options, CancellationToken ct = default);
}
