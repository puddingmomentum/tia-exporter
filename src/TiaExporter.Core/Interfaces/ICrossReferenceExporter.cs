using TiaExporter.Core.Models;

namespace TiaExporter.Core.Interfaces;

public interface ICrossReferenceExporter
{
    void Export(PlcContext plc, string outputDirectory);
}