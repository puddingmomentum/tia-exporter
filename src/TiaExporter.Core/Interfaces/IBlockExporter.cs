using TiaExporter.Core.Models;

namespace TiaExporter.Core.Interfaces;

public interface IBlockExporter
{
    ExportResult Export(PlcContext plc, BlockExportOptions options);
}