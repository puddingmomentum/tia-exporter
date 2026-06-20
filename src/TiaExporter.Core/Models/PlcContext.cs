namespace TiaExporter.Core.Models;

public sealed class PlcContext
{
    public string PlcName { get; }
    public string OutputDirectory { get; }

    public PlcContext(string plcName, string outputDirectory)
    {
        PlcName = plcName ?? throw new ArgumentNullException(nameof(plcName));
        OutputDirectory = outputDirectory ?? throw new ArgumentNullException(nameof(outputDirectory));
    }
}