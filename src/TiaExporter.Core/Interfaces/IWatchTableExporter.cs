using TiaExporter.Core.Models;

namespace TiaExporter.Core.Interfaces;

public interface IWatchTableExporter
{
    void Export(PlcContext plc, WatchTableExportOptions options);
}