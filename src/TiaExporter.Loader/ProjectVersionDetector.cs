using System.IO;
using System.Text.RegularExpressions;
using TiaExporter.Core.Enums;
using TiaExporter.Core.Models;

namespace TiaExporter.Loader;

public sealed class ProjectVersionDetector
{
    private static readonly Dictionary<string, TiaVersion> ExtensionVersionMap = new(StringComparer.OrdinalIgnoreCase)
    {
        [".ap17"] = TiaVersion.V17,
        [".zap17"] = TiaVersion.V17,
        [".ap18"] = TiaVersion.V18,
        [".zap18"] = TiaVersion.V18,
        [".ap19"] = TiaVersion.V19,
        [".zap19"] = TiaVersion.V19,
        [".ap20"] = TiaVersion.V20,
        [".zap20"] = TiaVersion.V20,
    };

    public static TiaVersion DetectFromExtension(string filePath)
    {
        var extension = Path.GetExtension(filePath);

        if (ExtensionVersionMap.TryGetValue(extension, out var version))
        {
            return version;
        }

        // Try to extract version number from extension like .ap20, .zap19
        var match = Regex.Match(extension, @"\d+");
        if (match.Success && int.TryParse(match.Value, out var versionNumber))
        {
            if (Enum.IsDefined(typeof(TiaVersion), versionNumber))
            {
                return (TiaVersion)versionNumber;
            }
        }

        throw new ArgumentException($"Cannot detect TIA version from file extension: {extension}");
    }
}