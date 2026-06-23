using TiaExporter.Core.Models;

namespace TiaExporter.Core.Interfaces;

public interface ICrossReferenceExporter
{
    ExportResult Export(PlcContext plc, string outputDirectory);
}