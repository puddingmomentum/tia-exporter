using Serilog;

namespace TiaExporter.App.Export;

public sealed class DirectoryManager
{
    public void PrepareOutputDirectory(string outputDirectory, IReadOnlyList<string> projectNames, bool incrementalUpdate)
    {
        Directory.CreateDirectory(outputDirectory);

        if (incrementalUpdate)
        {
            Log.Information("Incremental update mode: preserving all existing content in {Directory}", outputDirectory);
            return;
        }

        foreach (var projectName in projectNames)
        {
            var projectDir = Path.Combine(outputDirectory, projectName);
            if (Directory.Exists(projectDir))
            {
                Log.Information("Removing existing output for project: {Project}", projectName);
                Directory.Delete(projectDir, recursive: true);
            }
        }
    }

    public string EnsureSubDirectory(string parent, string subDirectoryName)
    {
        var path = Path.Combine(parent, subDirectoryName);
        Directory.CreateDirectory(path);
        return path;
    }

    public string GetProjectOutputPath(string baseOutputDirectory, string projectName)
    {
        return Path.Combine(baseOutputDirectory, projectName);
    }

    public string GetPlcOutputPath(string projectOutputPath, string plcName)
    {
        return Path.Combine(projectOutputPath, plcName);
    }
}