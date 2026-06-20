using TiaExporter.Core.Models;

namespace TiaExporter.Core.Interfaces;

public interface IBlockExporter
{
    void Export(PlcContext plc, BlockExportOptions options);
}