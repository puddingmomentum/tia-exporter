using TiaExporter.Core.Models;

namespace TiaExporter.Core.Interfaces;

public interface IHardwareExporter
{
    ExportResult Export(HardwareContext hardware, string outputDirectory);
}