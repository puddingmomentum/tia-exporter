using TiaExporter.Core.Enums;

namespace TiaExporter.Core.Models;

public sealed class ProjectInfo
{
    public string FilePath { get; }
    public string ProjectName { get; }
    public TiaVersion Version { get; }

    public ProjectInfo(string filePath, string projectName, TiaVersion version)
    {
        FilePath = filePath ?? throw new ArgumentNullException(nameof(filePath));
        ProjectName = projectName ?? throw new ArgumentNullException(nameof(projectName));
        Version = version;
    }
}