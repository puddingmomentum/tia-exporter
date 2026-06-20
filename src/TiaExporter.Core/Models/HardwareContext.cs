namespace TiaExporter.Core.Models;

public sealed class HardwareContext
{
    public string OutputDirectory { get; }

    public HardwareContext(string outputDirectory)
    {
        OutputDirectory = outputDirectory ?? throw new ArgumentNullException(nameof(outputDirectory));
    }
}