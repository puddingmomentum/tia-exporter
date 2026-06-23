using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Serilog;
using TiaExporter.Core;
using TiaExporter.Core.Enums;
using TiaExporter.Core.Exceptions;
using TiaExporter.Core.Interfaces;
using TiaExporter.Core.Models;
using TiaExporter.App.Helpers;
using TiaExporter.Loader;

namespace TiaExporter.App.Workers;

public sealed class WorkerScheduler : IWorkerScheduler
{
    private readonly IProjectExporter _projectExporter;
    private readonly IPortalAssemblyLoader _assemblyLoader;

    public WorkerScheduler(
        IProjectExporter projectExporter,
        IPortalAssemblyLoader assemblyLoader)
    {
        _projectExporter = projectExporter ?? throw new ArgumentNullException(nameof(projectExporter));
        _assemblyLoader = assemblyLoader ?? throw new ArgumentNullException(nameof(assemblyLoader));
    }

    public IReadOnlyList<WorkerOutput> Schedule(
        IReadOnlyList<ProjectInfo> projects,
        ExportOptions options,
        CancellationToken ct = default)
    {
        var maxWorkers = CalculateWorkerCount(projects.Count, options.MaxWorkers);
        Log.Information("Using {WorkerCount} worker(s) for {ProjectCount} project(s)", maxWorkers, projects.Count);

        var results = new List<WorkerOutput>();

        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = maxWorkers,
            CancellationToken = ct
        };

        try
        {
            Parallel.ForEach(projects, parallelOptions, project =>
            {
                ct.ThrowIfCancellationRequested();

                var output = ExecuteWorker(project, options, ct);
                lock (results)
                {
                    results.Add(output);
                }
            });
        }
        catch (OperationCanceledException)
        {
            Log.Information("Export cancelled by user. Processed {Count} of {Total} project(s).",
                results.Count, projects.Count);
        }

        return results;
    }

    internal static int CalculateWorkerCount(int projectCount, int? maxWorkersOverride)
    {
        var cpuCores = SystemInfo.GetLogicalCoreCount();
        var availableMemoryGb = SystemInfo.GetAvailableMemoryGb();
        var calculated = Math.Min(projectCount, Math.Min(cpuCores / 2, (int)(availableMemoryGb / 6)));
        calculated = Math.Max(calculated, 1);

        if (maxWorkersOverride.HasValue && maxWorkersOverride.Value > 0)
        {
            return Math.Min(maxWorkersOverride.Value, projectCount);
        }

        return Math.Max(calculated, 1);
    }

    private WorkerOutput ExecuteWorker(ProjectInfo projectInfo, ExportOptions options, CancellationToken ct = default)
    {
        var stopwatch = Stopwatch.StartNew();

        try
        {
            Log.Information("Processing project: {Project}", projectInfo.FilePath);

            // Detect TIA version from file extension
            var version = ProjectVersionDetector.DetectFromExtension(projectInfo.FilePath);
            Log.Information("Detected TIA version V{Version} for project {Project}", (int)version, projectInfo.FilePath);

            // Initialize Siemens Openness Resolver for the detected version
            // (idempotent — subsequent calls for the same version are no-ops)
            _assemblyLoader.Load(version);

            // Build ProjectContext
            var context = new ProjectContext(projectInfo, options);

            // Execute the export
            _projectExporter.Export(context, options, ct);

            stopwatch.Stop();
            return new WorkerOutput
            {
                Success = true,
                DurationMs = stopwatch.ElapsedMilliseconds
            };
        }
        catch (ExportException ex)
        {
            stopwatch.Stop();
            Log.Error(ex, "Export failed for {Project} with exit code {ExitCode}", projectInfo.FilePath, ex.ExitCode);
            return new WorkerOutput
            {
                Success = false,
                DurationMs = stopwatch.ElapsedMilliseconds,
                ErrorMessage = ex.Message
            };
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            Log.Error(ex, "Worker execution failed for {Project}", projectInfo.FilePath);
            return new WorkerOutput
            {
                Success = false,
                DurationMs = stopwatch.ElapsedMilliseconds,
                ErrorMessage = ex.Message
            };
        }
    }
}