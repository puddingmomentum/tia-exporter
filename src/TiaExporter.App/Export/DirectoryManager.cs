using Serilog;

namespace TiaExporter.App.Export;

public sealed class DirectoryManager
{
    public void PrepareOutputDirectory(string outputDirectory)
    {
        if (Directory.Exists(outputDirectory))
        {
            Log.Information("Cleaning output directory: {Directory}", outputDirectory);
            Directory.Delete(outputDirectory, recursive: true);
        }

        Directory.CreateDirectory(outputDirectory);
        Log.Information("Created output directory: {Directory}", outputDirectory);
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