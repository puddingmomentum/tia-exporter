using TiaExporter.Core.Helpers;
using TiaExporter.Core.Models;

namespace TiaExporter.Core.Interfaces;

public interface ICrossReferenceExporter
{
    /// <summary>
    /// Exports cross references for every block and UDT of the PLC.
    /// Blocks and UDTs whose name matches <paramref name="skipFilter"/> are not cross-referenced.
    /// </summary>
    ExportResult Export(PlcContext plc, string outputDirectory, NameFilter? skipFilter = null);
}
