using TiaExporter.Core.Models;

namespace TiaExporter.Core.Interfaces;

public interface IWatchTableExporter
{
    ExportResult Export(PlcContext plc, WatchTableExportOptions options);
}