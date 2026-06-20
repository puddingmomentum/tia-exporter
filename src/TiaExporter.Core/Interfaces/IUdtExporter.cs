using TiaExporter.Core.Models;

namespace TiaExporter.Core.Interfaces;

public interface IUdtExporter
{
    void Export(PlcContext plc, UdtExportOptions options);
}