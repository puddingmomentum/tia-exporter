using System.Text.RegularExpressions;
using TiaExporter.Core;
using TiaExporter.Core.Enums;
using TiaExporter.Core.Exceptions;
using TiaExporter.Core.Interfaces;
using TiaExporter.Core.Models;

namespace TiaExporter.App.Scanning;

public sealed class ProjectScanner : IProjectScanner
{
    private static readonly string[] ApPatterns = { "*.ap17", "*.ap18", "*.ap19", "*.ap20" };
    private static readonly string[] ZapPatterns = { "*.zap17", "*.zap18", "*.zap19", "*.zap20" };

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

    public IReadOnlyList<ProjectInfo> Scan(string inputDirectory, string? projectFilter)
    {
        if (!Directory.Exists(inputDirectory))
        {
            throw new ExportException(ExitCodes.ProjectScanFailed,
                $"Input directory does not exist: {inputDirectory}");
        }

        var projects = new List<ProjectInfo>();
        var allPatterns = ApPatterns.Concat(ZapPatterns);

        foreach (var pattern in allPatterns)
        {
            foreach (var file in Directory.GetFiles(inputDirectory, pattern, SearchOption.AllDirectories))
            {
                var extension = Path.GetExtension(file);
                if (!ExtensionVersionMap.TryGetValue(extension, out var version))
                    continue;

                var projectName = Path.GetFileNameWithoutExtension(file);

                if (!string.IsNullOrEmpty(projectFilter))
                {
                    try
                    {
                        if (!Regex.IsMatch(projectName, projectFilter))
                            continue;
                    }
                    catch (ArgumentException ex)
                    {
                        throw new ExportException(ExitCodes.InvalidArguments,
                            $"Invalid project filter regex: {projectFilter}", ex);
                    }
                }

                projects.Add(new ProjectInfo(file, projectName, version));
            }
        }

        return projects;
    }
}