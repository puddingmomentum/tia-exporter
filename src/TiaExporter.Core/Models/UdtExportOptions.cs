using TiaExporter.Core.Enums;

namespace TiaExporter.Core.Models;

public sealed class UdtExportOptions
{
    public string OutputDirectory { get; }
    public UdtFormat UdtFormat { get; }
    public SafetyUdtFormat SafetyUdtFormat { get; }
    public bool KeepFolderStructure { get; }

    public UdtExportOptions(
        string outputDirectory,
        UdtFormat udtFormat = UdtFormat.ExternalSource,
        SafetyUdtFormat safetyUdtFormat = SafetyUdtFormat.SimaticML,
        bool keepFolderStructure = false)
    {
        OutputDirectory = outputDirectory ?? throw new ArgumentNullException(nameof(outputDirectory));
        UdtFormat = udtFormat;
        SafetyUdtFormat = safetyUdtFormat;
        KeepFolderStructure = keepFolderStructure;
    }
}