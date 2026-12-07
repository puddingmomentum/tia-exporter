using System.IO;
using System.Threading;
using Serilog;
using TiaExporter.App.Configuration;
using TiaExporter.App.Export;
using TiaExporter.Core;
using TiaExporter.Core.Enums;
using TiaExporter.Core.Exceptions;
using TiaExporter.Core.Helpers;
using TiaExporter.Core.Models;
using TiaExporter.Cli.Logging;
using Microsoft.Extensions.DependencyInjection;

namespace TiaExporter.Cli;

public static class Program
{
    public static int Main(string[] args)
    {
        Log.Logger = LoggingConfiguration.CreateDefaultLogger();

        try
        {
            var cts = new CancellationTokenSource();

            Console.CancelKeyPress += (sender, e) =>
            {
                Log.Information("Ctrl+C detected. Cancelling all operations and releasing TIA Portal...");
                e.Cancel = true;
                cts.Cancel();
                ActiveDisposables.DisposeAll();
            };

            var app = new McMaster.Extensions.CommandLineUtils.CommandLineApplication();
            app.HelpOption("-h|--help");

            var indirOption = app.Option("--indir <PATH>", "Input directory containing TIA projects", McMaster.Extensions.CommandLineUtils.CommandOptionType.SingleValue);
            var outdirOption = app.Option("--outdir <PATH>", "Output directory for exported files", McMaster.Extensions.CommandLineUtils.CommandOptionType.SingleValue);
            var logfileOption = app.Option("--logfile <PATH>", "Log file path", McMaster.Extensions.CommandLineUtils.CommandOptionType.SingleValue);
            var loglevelOption = app.Option("--loglevel <LEVEL>", "Minimum log level: debug, info, warn, error", McMaster.Extensions.CommandLineUtils.CommandOptionType.SingleValue);
            var portalModeOption = app.Option("--portal-mode <MODE>", "TIA Portal mode: WithoutUserInterface (default), WithUserInterface", McMaster.Extensions.CommandLineUtils.CommandOptionType.SingleValue);
            var keepFolderOption = app.Option("--keep-folder-structure", "Keep original folder structure", McMaster.Extensions.CommandLineUtils.CommandOptionType.NoValue);
            var sclFormatOption = app.Option("--scl-format <FORMAT>", "SCL export format: ExternalSource (default), SimaticML, SimaticSD", McMaster.Extensions.CommandLineUtils.CommandOptionType.SingleValue);
            var stlFormatOption = app.Option("--stl-format <FORMAT>", "STL export format: ExternalSource (default), SimaticML", McMaster.Extensions.CommandLineUtils.CommandOptionType.SingleValue);
            var ladFormatOption = app.Option("--lad-format <FORMAT>", "LAD export format: SimaticML (default), SimaticSD", McMaster.Extensions.CommandLineUtils.CommandOptionType.SingleValue);
            var dbFormatOption = app.Option("--db-format <FORMAT>", "DB export format: ExternalSource (default), SimaticML, SimaticSD", McMaster.Extensions.CommandLineUtils.CommandOptionType.SingleValue);
            var udtFormatOption = app.Option("--udt-format <FORMAT>", "UDT export format: ExternalSource (default), SimaticML, SimaticSD", McMaster.Extensions.CommandLineUtils.CommandOptionType.SingleValue);
            var safetyDbFormatOption = app.Option("--safety-db-format <FORMAT>", "Safety DB export format: SimaticML (default), SimaticSD", McMaster.Extensions.CommandLineUtils.CommandOptionType.SingleValue);
            var safetyUdtFormatOption = app.Option("--safety-udt-format <FORMAT>", "Safety UDT export format: SimaticML (default), SimaticSD", McMaster.Extensions.CommandLineUtils.CommandOptionType.SingleValue);
            var umacUserOption = app.Option("--umac-user <USER>", "UMAC local user name", McMaster.Extensions.CommandLineUtils.CommandOptionType.SingleValue);
            var umacPasswordOption = app.Option("--umac-password <PASSWORD>", "UMAC local user password", McMaster.Extensions.CommandLineUtils.CommandOptionType.SingleValue);
            var maxWorkersOption = app.Option("--max-workers <N>", "Maximum number of parallel workers", McMaster.Extensions.CommandLineUtils.CommandOptionType.SingleValue);
            var projectFilterOption = app.Option("--project-filter <REGEX>", "Regex filter for project names", McMaster.Extensions.CommandLineUtils.CommandOptionType.SingleValue);
            var incrementalUpdateOption = app.Option("--incremental-update", "Incremental update mode: don't delete existing output, only overwrite", McMaster.Extensions.CommandLineUtils.CommandOptionType.NoValue);
            var hmiFilterOption = app.Option("--hmi-filter <NAME>", "Export only the HMI whose device or HMI name matches", McMaster.Extensions.CommandLineUtils.CommandOptionType.SingleValue);
            var hmiProbeOption = app.Option("--hmi-probe", "Also write hmi-probe.txt listing each HMI's Openness members", McMaster.Extensions.CommandLineUtils.CommandOptionType.NoValue);
            var compileOption = app.Option("--compile", "Compile each PLC before exporting it (the project is not saved)", McMaster.Extensions.CommandLineUtils.CommandOptionType.NoValue);
            var skipReferencesOption = app.Option("--skip-references", "Skip the cross reference export, even when the export mode includes it", McMaster.Extensions.CommandLineUtils.CommandOptionType.NoValue);
            var referenceSkipOption = app.Option("--reference-skip <REGEX>", "Regex (case-insensitive): blocks and UDTs whose name matches are not cross-referenced", McMaster.Extensions.CommandLineUtils.CommandOptionType.SingleValue);
            var previousExportOption = app.Option("--previous-export <PATH>", "Output folder of an earlier export: cross references are queried only for blocks and UDTs that changed since, the rest are copied", McMaster.Extensions.CommandLineUtils.CommandOptionType.SingleValue);
            var exportModeOption = app.Option("--export-mode <MODE>", "Export mode(s): comma-separated (e.g. block,tag) or single value. Options: hardware, block, tag, udt, watchtable, reference, hmi, all (default)", McMaster.Extensions.CommandLineUtils.CommandOptionType.SingleValue);

            app.OnExecute(() =>
            {
                // Validate required arguments
                if (!indirOption.HasValue())
                {
                    Log.Fatal("--indir is required");
                    return ExitCodes.InvalidArguments;
                }
                if (!outdirOption.HasValue())
                {
                    Log.Fatal("--outdir is required");
                    return ExitCodes.InvalidArguments;
                }

                // Validate enum options
                if (!TryParseEnumOption(portalModeOption, "portal-mode", out PortalMode? portalMode)) return ExitCodes.InvalidArguments;
                if (!TryParseEnumOption(sclFormatOption, "scl-format", out SclFormat? sclFormat)) return ExitCodes.InvalidArguments;
                if (!TryParseEnumOption(stlFormatOption, "stl-format", out StlFormat? stlFormat)) return ExitCodes.InvalidArguments;
                if (!TryParseEnumOption(ladFormatOption, "lad-format", out LadFormat? ladFormat)) return ExitCodes.InvalidArguments;
                if (!TryParseEnumOption(dbFormatOption, "db-format", out DbFormat? dbFormat)) return ExitCodes.InvalidArguments;
                if (!TryParseEnumOption(udtFormatOption, "udt-format", out UdtFormat? udtFormat)) return ExitCodes.InvalidArguments;
                if (!TryParseEnumOption(safetyDbFormatOption, "safety-db-format", out SafetyDbFormat? safetyDbFormat)) return ExitCodes.InvalidArguments;
                if (!TryParseEnumOption(safetyUdtFormatOption, "safety-udt-format", out SafetyUdtFormat? safetyUdtFormat)) return ExitCodes.InvalidArguments;
                if (!TryParseExportModeOption(exportModeOption, out ExportMode? exportMode)) return ExitCodes.InvalidArguments;
                if (!ValidateLogLevelOption(loglevelOption)) return ExitCodes.InvalidArguments;
                if (!TryParseIntOption(maxWorkersOption, "max-workers", out int? maxWorkers)) return ExitCodes.InvalidArguments;
                if (!ValidateRegexOption(referenceSkipOption, "reference-skip")) return ExitCodes.InvalidArguments;

                string? previousExport = null;
                if (previousExportOption.HasValue())
                {
                    previousExport = ResolvePath(previousExportOption.Value()!);
                    if (!Directory.Exists(previousExport))
                    {
                        Log.Fatal("--previous-export folder does not exist: {Path}", previousExport);
                        return ExitCodes.InvalidArguments;
                    }
                    if (!incrementalUpdateOption.HasValue()
                        && string.Equals(TrimSeparators(previousExport), TrimSeparators(ResolvePath(outdirOption.Value()!)), StringComparison.OrdinalIgnoreCase))
                    {
                        Log.Fatal("--previous-export is the same folder as --outdir, which is cleared before the export. Add --incremental-update or export to another folder.");
                        return ExitCodes.InvalidArguments;
                    }
                }

                // Reconfigure logging with file sink if specified
                if (logfileOption.HasValue() || loglevelOption.HasValue())
                {
                    Log.Logger = LoggingConfiguration.CreateLogger(logfileOption.Value(), loglevelOption.Value());
                }

                var options = new ExportOptions
                {
                    InputDirectory = ResolvePath(indirOption.Value()!),
                    OutputDirectory = ResolvePath(outdirOption.Value()!),
                    LogFilePath = logfileOption.HasValue() ? ResolvePath(logfileOption.Value()!) : null,
                    PortalMode = portalMode ?? PortalMode.WithoutUserInterface,
                    KeepFolderStructure = keepFolderOption.HasValue(),
                    SclFormat = sclFormat ?? SclFormat.ExternalSource,
                    StlFormat = stlFormat ?? StlFormat.ExternalSource,
                    LadFormat = ladFormat ?? LadFormat.SimaticML,
                    DbFormat = dbFormat ?? DbFormat.ExternalSource,
                    UdtFormat = udtFormat ?? UdtFormat.ExternalSource,
                    SafetyDbFormat = safetyDbFormat ?? SafetyDbFormat.SimaticML,
                    SafetyUdtFormat = safetyUdtFormat ?? SafetyUdtFormat.SimaticML,
                    UmacUser = umacUserOption.Value(),
                    UmacPassword = umacPasswordOption.Value(),
                    MaxWorkers = maxWorkers,
                    ProjectFilter = projectFilterOption.Value(),
                    ExportMode = exportMode ?? ExportMode.All,
                    IncrementalUpdate = incrementalUpdateOption.HasValue(),
                    HmiFilter = hmiFilterOption.Value(),
                    HmiProbe = hmiProbeOption.HasValue(),
                    Compile = compileOption.HasValue(),
                    SkipReferences = skipReferencesOption.HasValue(),
                    ReferenceSkipPattern = referenceSkipOption.Value(),
                    PreviousExportDirectory = previousExport
                };

                var services = new ServiceCollection();
                services.AddAppServices();
                var serviceProvider = services.BuildServiceProvider();

                var pipeline = serviceProvider.GetRequiredService<ExportPipeline>();
                return pipeline.Run(options, cts.Token);
            });

            return app.Execute(args);
        }
        catch (ExportException ex)
        {
            Log.Error(ex, "Export failed with exit code {ExitCode}", ex.ExitCode);
            return ex.ExitCode;
        }
        catch (OperationCanceledException)
        {
            Log.Information("Export cancelled by user");
            return ExitCodes.UnexpectedError;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Unexpected error");
            return ExitCodes.UnexpectedError;
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }

    private static bool TryParseEnumOption<T>(
        McMaster.Extensions.CommandLineUtils.CommandOption option,
        string name,
        out T? result) where T : struct, Enum
    {
        result = null;
        if (!option.HasValue())
            return true;

        if (Enum.TryParse<T>(option.Value(), ignoreCase: true, out var parsed))
        {
            result = parsed;
            return true;
        }

        Log.Fatal("Invalid value for --{Option}: '{Value}'. Valid values: {ValidValues}",
            name, option.Value(), string.Join(", ", Enum.GetNames(typeof(T))));
        return false;
    }

    private static bool TryParseExportModeOption(
        McMaster.Extensions.CommandLineUtils.CommandOption option,
        out ExportMode? result)
    {
        result = null;
        if (!option.HasValue())
            return true;

        var value = option.Value()!;
        var mode = ExportMode.None;
        var parts = value.Split(',');

        foreach (var part in parts)
        {
            var trimmed = part.Trim();
            if (Enum.TryParse<ExportMode>(trimmed, ignoreCase: true, out var parsed))
            {
                mode |= parsed;
            }
            else
            {
                Log.Fatal("Invalid value in --export-mode: '{Value}'. Valid values: {ValidValues}",
                    trimmed, string.Join(", ", Enum.GetNames(typeof(ExportMode))));
                return false;
            }
        }

        if (mode == ExportMode.None)
            mode = ExportMode.All;

        result = mode;
        return true;
    }

    private static bool ValidateLogLevelOption(
        McMaster.Extensions.CommandLineUtils.CommandOption option)
    {
        if (!option.HasValue())
            return true;

        var valid = new[] { "debug", "info", "warn", "error", "warning" };
        var lower = option.Value()!.ToLowerInvariant();
        if (Array.Exists(valid, v => v == lower))
            return true;

        Log.Fatal("Invalid value for --loglevel: '{Value}'. Valid values: debug, info, warn, error",
            option.Value());
        return false;
    }

    private static bool TryParseIntOption(
        McMaster.Extensions.CommandLineUtils.CommandOption option,
        string name,
        out int? result)
    {
        result = null;
        if (!option.HasValue())
            return true;

        if (int.TryParse(option.Value(), out var parsed) && parsed > 0)
        {
            result = parsed;
            return true;
        }

        Log.Fatal("Invalid value for --{Option}: '{Value}'. Must be a positive integer.",
            name, option.Value());
        return false;
    }

    private static bool ValidateRegexOption(
        McMaster.Extensions.CommandLineUtils.CommandOption option,
        string name)
    {
        if (!option.HasValue())
            return true;

        if (NameFilter.TryValidate(option.Value(), out var error))
            return true;

        Log.Fatal("Invalid value for --{Option}: '{Value}'. Not a valid regular expression: {Error}",
            name, option.Value(), error);
        return false;
    }

    /// <summary>
    /// Resolves a path to an absolute path. Relative paths are resolved against
    /// the current working directory.
    /// </summary>
    private static string ResolvePath(string path)
    {
        return Path.GetFullPath(path);
    }

    private static string TrimSeparators(string path)
    {
        return path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }
}
