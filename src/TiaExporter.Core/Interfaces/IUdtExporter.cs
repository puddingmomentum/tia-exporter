using TiaExporter.Core.Models;

namespace TiaExporter.Core.Interfaces;

public interface IUdtExporter
{
    ExportResult Export(PlcContext plc, UdtExportOptions options);
}