using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Newtonsoft.Json;
using Serilog;
using Siemens.Engineering;
using Siemens.Engineering.Compiler;
using Siemens.Engineering.SW;
using TiaExporter.Core;
using TiaExporter.Core.Enums;
using TiaExporter.Core.Exceptions;
using TiaExporter.Core.Helpers;
using TiaExporter.Core.Interfaces;
using TiaExporter.Core.Models;
using TiaExporter.Openness.Access;
using TiaExporter.Openness.Helpers;
using CoreExportOptions = TiaExporter.Core.Models.ExportOptions;

namespace TiaExporter.Openness.Exporters;

/// <summary>
/// Central orchestrator that opens a TIA Portal project, discovers PLCs,
/// and delegates to sub-exporters for each export type.
///
/// The Siemens.Engineering.dll must be loaded (via IPortalAssemblyLoader)
/// before calling Export. The caller is responsible for initializing the
/// assembly resolver before invoking this class.
/// </summary>
public sealed class ProjectExporter : IProjectExporter
{
    private readonly IBlockExporter _blockExporter;
    private readonly ITagTableExporter _tagTableExporter;
    private readonly IUdtExporter _udtExporter;
    private readonly IWatchTableExporter _watchTableExporter;
    private readonly ICrossReferenceExporter _crossReferenceExporter;
    private readonly IHardwareExporter _hardwareExporter;
    private readonly IHmiExporter _hmiExporter;
    private readonly PlcSoftwareHolder _plcHolder;
    private readonly ProjectHolder _projectHolder;

    public ProjectExporter(
        IBlockExporter blockExporter,
        ITagTableExporter tagTableExporter,
        IUdtExporter udtExporter,
        IWatchTableExporter watchTableExporter,
        ICrossReferenceExporter crossReferenceExporter,
        IHardwareExporter hardwareExporter,
        IHmiExporter hmiExporter,
        PlcSoftwareHolder plcHolder,
        ProjectHolder projectHolder)
    {
        _blockExporter = blockExporter ?? throw new ArgumentNullException(nameof(blockExporter));
        _tagTableExporter = tagTableExporter ?? throw new ArgumentNullException(nameof(tagTableExporter));
        _udtExporter = udtExporter ?? throw new ArgumentNullException(nameof(udtExporter));
        _watchTableExporter = watchTableExporter ?? throw new ArgumentNullException(nameof(watchTableExporter));
        _crossReferenceExporter = crossReferenceExporter ?? throw new ArgumentNullException(nameof(crossReferenceExporter));
        _hardwareExporter = hardwareExporter ?? throw new ArgumentNullException(nameof(hardwareExporter));
        _hmiExporter = hmiExporter ?? throw new ArgumentNullException(nameof(hmiExporter));
        _plcHolder = plcHolder ?? throw new ArgumentNullException(nameof(plcHolder));
        _projectHolder = projectHolder ?? throw new ArgumentNullException(nameof(projectHolder));
    }

    public void Export(ProjectContext project, CoreExportOptions options, CancellationToken ct = default)
    {
        if (project == null) throw new ArgumentNullException(nameof(project));
        if (options == null) throw new ArgumentNullException(nameof(options));

        // Open TIA Portal project
        using var opener = new TiaProjectOpener();
        ActiveDisposables.Register(opener);
        Project tiaProject;
        try
        {
            tiaProject = opener.OpenProject(
                project.Project.FilePath,
                options.PortalMode,
                options.UmacUser,
                options.UmacPassword);
        }
        catch (ExportException)
        {
            throw; // Re-throw ExportException as-is
        }
        catch (EngineeringException ex)
        {
            throw new ExportException(ExitCodes.ProjectOpenFailed,
                $"TIA Portal error opening project: {ex.Message}", ex);
        }

        try
        {
            // Set the Project reference for HardwareExporter
            _projectHolder.Project = tiaProject;

            // Discover PLCs in the project
            var discoverer = new PlcDiscoverer();
            var plcs = discoverer.DiscoverPlcs(tiaProject);

            if (plcs.Count == 0)
            {
                Log.Warning("No PLC devices found in project {Name}", project.Project.ProjectName);
            }

            Log.Information("Found {Count} PLC(s) in project {Name}", plcs.Count, project.Project.ProjectName);

            // Create project output directory structure
            var projectOutputDir = Path.Combine(options.OutputDirectory, project.Project.ProjectName);
            Directory.CreateDirectory(projectOutputDir);

            var mode = options.EffectiveExportMode;
            if (options.SkipReferences && options.ExportMode.HasFlag(ExportMode.Reference))
                Log.Information("Cross references skipped (--skip-references)");

            var referenceSkipFilter = NameFilter.Create(options.ReferenceSkipPattern);

            var hardwareResult = default(ExportResult);
            if (mode.HasFlag(ExportMode.Hardware))
            {
                if (options.IncrementalUpdate)
                {
                    var hwFile = Path.Combine(projectOutputDir, "hardware.aml");
                    if (File.Exists(hwFile))
                    {
                        File.Delete(hwFile);
                        Log.Information("Incremental update: removed existing hardware.aml");
                    }
                }

                try
                {
                    var hwSw = Stopwatch.StartNew();
                    var hwContext = new HardwareContext(projectOutputDir);
                    hardwareResult = _hardwareExporter.Export(hwContext, projectOutputDir);
                    hwSw.Stop();
                    Log.Information("Hardware export for project {Name} took {Ms}ms", project.Project.ProjectName, hwSw.ElapsedMilliseconds);
                }
                catch (Exception ex)
                {
                    hardwareResult = new ExportResult { ExportType = "hardware", ExportTime = DateTime.UtcNow.ToString("O"), SuccessCount = 0, FailureCount = 1 };
                    Log.Warning(ex, "Hardware export failed for project {Name}", project.Project.ProjectName);
                    if (ct.IsCancellationRequested) return;
                }
            }

            // Export each PLC
            if (ct.IsCancellationRequested) return;
            var plcExports = new List<PlcExport>();
            foreach (var (plcName, plcSoftware) in plcs)
            {
                _plcHolder.PlcSoftware = plcSoftware;

                var plcOutputDir = Path.Combine(projectOutputDir, plcName);
                Directory.CreateDirectory(plcOutputDir);

                Log.Information("Exporting PLC: {Name}", plcName);

                if (options.Compile)
                {
                    CompilePlc(plcName, plcSoftware);
                    if (ct.IsCancellationRequested) return;
                }

                var plcExport = new PlcExport { PlcName = plcName };

                if (mode.HasFlag(ExportMode.Block))
                {
                    var blocksDir = Path.Combine(plcOutputDir, "blocks");
                    if (options.IncrementalUpdate && Directory.Exists(blocksDir))
                    {
                        Directory.Delete(blocksDir, recursive: true);
                        Log.Information("Incremental update: removed existing blocks for PLC {Name}", plcName);
                    }
                    Directory.CreateDirectory(blocksDir);
                    var blockOpts = new BlockExportOptions(
                        blocksDir,
                        options.SclFormat,
                        options.StlFormat,
                        options.LadFormat,
                        options.DbFormat,
                        options.SafetyDbFormat,
                        options.KeepFolderStructure);
                    var plcContext = new PlcContext(plcName, plcOutputDir);

                    try
                    {
                        var sw = Stopwatch.StartNew();
                        plcExport.Results.Add(_blockExporter.Export(plcContext, blockOpts));
                        sw.Stop();
                        Log.Information("Block export for PLC {Name} took {Ms}ms", plcName, sw.ElapsedMilliseconds);
                    }
                    catch (Exception ex)
                    {
                        plcExport.Results.Add(new ExportResult { ExportType = "blocks", ExportTime = DateTime.UtcNow.ToString("O"), SuccessCount = 0, FailureCount = 1 });
                        Log.Error(ex, "Block export failed for PLC {Name}", plcName);
                        if (ct.IsCancellationRequested) return;
                    }
                }

                if (mode.HasFlag(ExportMode.Tag))
                {
                    var tagDir = Path.Combine(plcOutputDir, "tagtables");
                    if (options.IncrementalUpdate && Directory.Exists(tagDir))
                    {
                        Directory.Delete(tagDir, recursive: true);
                        Log.Information("Incremental update: removed existing tagtables for PLC {Name}", plcName);
                    }
                    var tagOpts = new TagTableExportOptions(tagDir, options.KeepFolderStructure);
                    var plcContext = new PlcContext(plcName, plcOutputDir);

                    try
                    {
                        var sw = Stopwatch.StartNew();
                        plcExport.Results.Add(_tagTableExporter.Export(plcContext, tagOpts));
                        sw.Stop();
                        Log.Information("Tag table export for PLC {Name} took {Ms}ms", plcName, sw.ElapsedMilliseconds);
                    }
                    catch (Exception ex)
                    {
                        plcExport.Results.Add(new ExportResult { ExportType = "tags", ExportTime = DateTime.UtcNow.ToString("O"), SuccessCount = 0, FailureCount = 1 });
                        Log.Error(ex, "Tag table export failed for PLC {Name}", plcName);
                        if (ct.IsCancellationRequested) return;
                    }
                }

                if (mode.HasFlag(ExportMode.Udt))
                {
                    var udtDir = Path.Combine(plcOutputDir, "udts");
                    if (options.IncrementalUpdate && Directory.Exists(udtDir))
                    {
                        Directory.Delete(udtDir, recursive: true);
                        Log.Information("Incremental update: removed existing udts for PLC {Name}", plcName);
                    }
                    Directory.CreateDirectory(udtDir);
                    var udtOpts = new UdtExportOptions(
                        udtDir,
                        options.UdtFormat,
                        options.SafetyUdtFormat,
                        options.KeepFolderStructure);
                    var plcContext = new PlcContext(plcName, plcOutputDir);

                    try
                    {
                        var sw = Stopwatch.StartNew();
                        plcExport.Results.Add(_udtExporter.Export(plcContext, udtOpts));
                        sw.Stop();
                        Log.Information("UDT export for PLC {Name} took {Ms}ms", plcName, sw.ElapsedMilliseconds);
                    }
                    catch (Exception ex)
                    {
                        plcExport.Results.Add(new ExportResult { ExportType = "udts", ExportTime = DateTime.UtcNow.ToString("O"), SuccessCount = 0, FailureCount = 1 });
                        Log.Error(ex, "UDT export failed for PLC {Name}", plcName);
                        if (ct.IsCancellationRequested) return;
                    }
                }

                if (mode.HasFlag(ExportMode.WatchTable))
                {
                    var watchDir = Path.Combine(plcOutputDir, "watchtables");
                    if (options.IncrementalUpdate && Directory.Exists(watchDir))
                    {
                        Directory.Delete(watchDir, recursive: true);
                        Log.Information("Incremental update: removed existing watchtables for PLC {Name}", plcName);
                    }
                    var watchOpts = new WatchTableExportOptions(watchDir, options.KeepFolderStructure);
                    var plcContext = new PlcContext(plcName, plcOutputDir);

                    try
                    {
                        var sw = Stopwatch.StartNew();
                        plcExport.Results.Add(_watchTableExporter.Export(plcContext, watchOpts));
                        sw.Stop();
                        Log.Information("Watch table export for PLC {Name} took {Ms}ms", plcName, sw.ElapsedMilliseconds);
                    }
                    catch (Exception ex)
                    {
                        plcExport.Results.Add(new ExportResult { ExportType = "watchtables", ExportTime = DateTime.UtcNow.ToString("O"), SuccessCount = 0, FailureCount = 1 });
                        Log.Error(ex, "Watch table export failed for PLC {Name}", plcName);
                        if (ct.IsCancellationRequested) return;
                    }
                }

                if (mode.HasFlag(ExportMode.Reference))
                {
                    var refDir = Path.Combine(plcOutputDir, "references");
                    var previousRefs = GetPreviousReferences(options, project.Project.ProjectName, plcName, refDir);
                    if (options.IncrementalUpdate && Directory.Exists(refDir))
                    {
                        Directory.Delete(refDir, recursive: true);
                        Log.Information("Incremental update: removed existing references for PLC {Name}", plcName);
                    }
                    Directory.CreateDirectory(refDir);
                    var plcContext = new PlcContext(plcName, plcOutputDir);

                    try
                    {
                        var sw = Stopwatch.StartNew();
                        plcExport.Results.Add(_crossReferenceExporter.Export(plcContext, refDir, referenceSkipFilter, previousRefs));
                        sw.Stop();
                        Log.Information("Cross reference export for PLC {Name} took {Ms}ms", plcName, sw.ElapsedMilliseconds);
                    }
                    catch (Exception ex)
                    {
                        plcExport.Results.Add(new ExportResult { ExportType = "references", ExportTime = DateTime.UtcNow.ToString("O"), SuccessCount = 0, FailureCount = 1 });
                        Log.Error(ex, "Cross reference export failed for PLC {Name}", plcName);
                        if (ct.IsCancellationRequested) return;
                    }
                    finally
                    {
                        DeleteMovedPreviousReferences(refDir);
                    }
                }

                plcExports.Add(plcExport);
            }

            // Export classic WinCC HMIs (Comfort/Advanced)
            if (ct.IsCancellationRequested) return;
            var hmiExports = new List<HmiExport>();
            if (mode.HasFlag(ExportMode.Hmi))
            {
                var hmiOpts = new HmiExportOptions(
                    projectOutputDir,
                    options.HmiFilter,
                    options.HmiProbe,
                    options.IncrementalUpdate);

                try
                {
                    var sw = Stopwatch.StartNew();
                    hmiExports.AddRange(_hmiExporter.Export(hmiOpts, ct));
                    sw.Stop();
                    Log.Information("HMI export for project {Name} took {Ms}ms", project.Project.ProjectName, sw.ElapsedMilliseconds);
                }
                catch (Exception ex)
                {
                    hmiExports.Add(new HmiExport
                    {
                        HmiName = options.HmiFilter ?? string.Empty,
                        Results = [new ExportResult { ExportType = "hmi", ExportTime = DateTime.UtcNow.ToString("O"), SuccessCount = 0, FailureCount = 1, Note = ex.Message }]
                    });
                    Log.Error(ex, "HMI export failed for project {Name}", project.Project.ProjectName);
                    if (ct.IsCancellationRequested) return;
                }
            }

            // Write manifest directly in project folder
            var manifest = new Manifest
            {
                ProjectName = project.Project.ProjectName,
                TiaVersion = $"V{(int)project.Project.Version}",
                ExportTime = DateTime.UtcNow.ToString("O"),
                ExporterVersion = "1.0.0",
                Plcs = plcs.Select(p => p.Name).ToList(),
                HardwareExport = hardwareResult,
                PlcExports = plcExports,
                Hmis = hmiExports.Where(h => h.HmiName.Length > 0).Select(h => h.HmiName).ToList(),
                HmiExports = hmiExports
            };
            var manifestJson = JsonConvert.SerializeObject(manifest, Formatting.Indented);
            File.WriteAllText(Path.Combine(projectOutputDir, "manifest.json"), manifestJson);

            Log.Information("Project export completed: {Name}", project.Project.ProjectName);
        }
        finally
        {
            // Clean up holders
            _plcHolder.PlcSoftware = null;
            _projectHolder.Project = null;
        }
    }

    private const string MovedPreviousSuffix = ".previous";

    /// <summary>
    /// The previous export's references of this PLC (--previous-export), or null.
    /// When the previous export is the output folder itself (--incremental-update),
    /// its references and index are moved aside first, so they survive the clean-up
    /// of references/ and the new index.
    /// </summary>
    private static PreviousReferenceExport? GetPreviousReferences(CoreExportOptions options, string projectName, string plcName, string refDir)
    {
        if (string.IsNullOrEmpty(options.PreviousExportDirectory))
            return null;

        var previousPlcDir = Path.Combine(options.PreviousExportDirectory, projectName, plcName);
        var previousRefDir = Path.Combine(previousPlcDir, "references");
        var previousIndex = Path.Combine(previousPlcDir, ReferenceIndex.FileName);

        if (!string.Equals(Path.GetFullPath(previousRefDir), Path.GetFullPath(refDir), StringComparison.OrdinalIgnoreCase))
            return new PreviousReferenceExport(previousRefDir, previousIndex);

        var moved = refDir + MovedPreviousSuffix;
        DeleteMovedPreviousReferences(refDir);
        if (!Directory.Exists(refDir) || !File.Exists(previousIndex))
            return new PreviousReferenceExport(previousRefDir, previousIndex);

        Directory.Move(refDir, moved);
        var movedIndex = Path.Combine(moved, ReferenceIndex.FileName);
        File.Move(previousIndex, movedIndex);
        return new PreviousReferenceExport(moved, movedIndex);
    }

    private static void DeleteMovedPreviousReferences(string refDir)
    {
        var moved = refDir + MovedPreviousSuffix;
        try
        {
            if (Directory.Exists(moved))
                Directory.Delete(moved, recursive: true);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Could not delete {Path}", moved);
        }
    }

    /// <summary>
    /// Compiles the PLC software so that inconsistent blocks can be exported.
    /// A failed compile is logged and the export carries on. The project is never saved.
    /// </summary>
    private static void CompilePlc(string plcName, PlcSoftware plcSoftware)
    {
        try
        {
            var compilable = plcSoftware.GetService<ICompilable>();
            if (compilable == null)
            {
                Log.Warning("PLC {Name} cannot be compiled (no compile service). Exporting without compiling.", plcName);
                return;
            }

            Log.Information("Compiling PLC {Name}", plcName);
            var sw = Stopwatch.StartNew();
            var result = compilable.Compile();
            sw.Stop();

            var level = result.State switch
            {
                CompilerResultState.Error => Serilog.Events.LogEventLevel.Error,
                CompilerResultState.Warning => Serilog.Events.LogEventLevel.Warning,
                _ => Serilog.Events.LogEventLevel.Information
            };
            Log.Write(level, "Compile of PLC {Name}: State={State}, Errors={ErrorCount}, Warnings={WarningCount}, took {Ms}ms",
                plcName, result.State, result.ErrorCount, result.WarningCount, sw.ElapsedMilliseconds);

            ResultMessageLogger.LogCompilerResult(result, $"Compile {plcName}");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Compile failed for PLC {Name}. Exporting without compiling.", plcName);
        }
    }
}
