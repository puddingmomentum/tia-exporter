using System.Threading;
using Serilog;
using TiaExporter.Core.Enums;
using TiaExporter.Core.Interfaces;
using TiaExporter.Core.Models;

namespace TiaExporter.App.Export;

public sealed class ExportPipeline
{
    private readonly IProjectScanner _projectScanner;
    private readonly IWorkerScheduler _workerScheduler;
    private readonly DirectoryManager _directoryManager;

    public ExportPipeline(
        IProjectScanner projectScanner,
        IWorkerScheduler workerScheduler,
        DirectoryManager directoryManager)
    {
        _projectScanner = projectScanner;
        _workerScheduler = workerScheduler;
        _directoryManager = directoryManager;
    }

    public int Run(ExportOptions options, CancellationToken ct = default)
    {
        Log.Information("Starting TIA Exporter");
        Log.Information("Input directory: {Input}", options.InputDirectory);
        Log.Information("Output directory: {Output}", options.OutputDirectory);

        // Scan for projects
        IReadOnlyList<ProjectInfo> projects;
        try
        {
            projects = _projectScanner.Scan(options.InputDirectory, options.ProjectFilter);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to scan input directory");
            return ex is Core.Exceptions.ExportException ee ? ee.ExitCode : 2;
        }

        if (projects.Count == 0)
        {
            Log.Warning("No TIA projects found in {Input}", options.InputDirectory);
            return 0;
        }

        Log.Information("Found {Count} project(s)", projects.Count);

        // Prepare output directory
        var projectNames = projects.Select(p => p.ProjectName).ToArray();
        _directoryManager.PrepareOutputDirectory(options.OutputDirectory, projectNames, options.IncrementalUpdate);

        // Schedule workers
        var results = _workerScheduler.Schedule(projects, options, ct);

        // Report results
        var successCount = results.Count(r => r.Success);
        var failureCount = results.Count(r => !r.Success);

        Log.Information("Export complete: {Success} succeeded, {Failed} failed", successCount, failureCount);

        return failureCount > 0 ? 6 : 0;
    }
}