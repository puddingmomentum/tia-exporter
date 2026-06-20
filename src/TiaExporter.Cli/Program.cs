using System.IO;
using Serilog;
using TiaExporter.App.Configuration;
using TiaExporter.App.Export;
using TiaExporter.Core;
using TiaExporter.Core.Enums;
using TiaExporter.Core.Exceptions;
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
            var exportModeOption = app.Option("--export-mode <MODE>", "Export mode(s): comma-separated (e.g. block,tag) or single value. Options: hardware, block, tag, udt, watchtable, reference, all (default)", McMaster.Extensions.CommandLineUtils.CommandOptionType.SingleValue);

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
                    PortalMode = ParsePortalMode(portalModeOption.Value()),
                    KeepFolderStructure = keepFolderOption.HasValue(),
                    SclFormat = ParseEnum<SclFormat>(sclFormatOption.Value(), SclFormat.ExternalSource),
                    StlFormat = ParseEnum<StlFormat>(stlFormatOption.Value(), StlFormat.ExternalSource),
                    LadFormat = ParseEnum<LadFormat>(ladFormatOption.Value(), LadFormat.SimaticML),
                    DbFormat = ParseEnum<DbFormat>(dbFormatOption.Value(), DbFormat.ExternalSource),
                    UdtFormat = ParseEnum<UdtFormat>(udtFormatOption.Value(), UdtFormat.ExternalSource),
                    SafetyDbFormat = ParseEnum<SafetyDbFormat>(safetyDbFormatOption.Value(), SafetyDbFormat.SimaticML),
                    SafetyUdtFormat = ParseEnum<SafetyUdtFormat>(safetyUdtFormatOption.Value(), SafetyUdtFormat.SimaticML),
                    UmacUser = umacUserOption.Value(),
                    UmacPassword = umacPasswordOption.Value(),
                    MaxWorkers = maxWorkersOption.HasValue() ? int.Parse(maxWorkersOption.Value()!) : null,
                    ProjectFilter = projectFilterOption.Value(),
                    ExportMode = ParseExportMode(exportModeOption.Value())
                };

                var services = new ServiceCollection();
                services.AddAppServices();
                var serviceProvider = services.BuildServiceProvider();

                var pipeline = serviceProvider.GetRequiredService<ExportPipeline>();
                return pipeline.Run(options);
            });

            return app.Execute(args);
        }
        catch (ExportException ex)
        {
            Log.Error(ex, "Export failed with exit code {ExitCode}", ex.ExitCode);
            return ex.ExitCode;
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

    private static PortalMode ParsePortalMode(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return PortalMode.WithoutUserInterface;

        return Enum.TryParse<PortalMode>(value, ignoreCase: true, out var mode)
            ? mode
            : PortalMode.WithoutUserInterface;
    }

    private static T ParseEnum<T>(string? value, T defaultValue) where T : struct, Enum
    {
        if (string.IsNullOrEmpty(value))
            return defaultValue;

        return Enum.TryParse<T>(value, ignoreCase: true, out var result)
            ? result
            : defaultValue;
    }

    /// <summary>
    /// Parses --export-mode supporting comma-separated values, e.g. "block,tag" or "block,tag,udt".
    /// Also supports single values like "all" or "reference".
    /// Unrecognized values are ignored. Returns <see cref="ExportMode.All"/> when empty or null.
    /// </summary>
    private static ExportMode ParseExportMode(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return ExportMode.All;

        var result = ExportMode.None;
        foreach (var part in value!.Split(','))
        {
            var trimmed = part.Trim();
            if (Enum.TryParse<ExportMode>(trimmed, ignoreCase: true, out var mode))
                result |= mode;
        }

        return result == ExportMode.None ? ExportMode.All : result;
    }

    /// <summary>
    /// Resolves a path to an absolute path. Relative paths are resolved against
    /// the current working directory.
    /// </summary>
    private static string ResolvePath(string path)
    {
        return Path.GetFullPath(path);
    }
}