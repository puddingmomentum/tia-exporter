using TiaExporter.Core.Models;

namespace TiaExporter.Core.Interfaces;

public interface IHardwareExporter
{
    void Export(HardwareContext hardware, string outputDirectory);
}