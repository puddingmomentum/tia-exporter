namespace TiaExporter.Core.Models;

public sealed class ProjectContext
{
    public ProjectInfo Project { get; }
    public ExportOptions Options { get; }

    public ProjectContext(ProjectInfo project, ExportOptions options)
    {
        Project = project ?? throw new ArgumentNullException(nameof(project));
        Options = options ?? throw new ArgumentNullException(nameof(options));
    }
}