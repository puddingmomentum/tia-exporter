using System;
using System.IO;
using Serilog;
using Siemens.Engineering;
using Siemens.Engineering.Cax;
using TiaExporter.Core;
using TiaExporter.Core.Exceptions;
using TiaExporter.Core.Interfaces;
using TiaExporter.Core.Models;
using TiaExporter.Openness.Access;

namespace TiaExporter.Openness.Exporters;

/// <summary>
/// Exports project-level hardware configuration using the TIA Portal CaxProvider API.
/// Produces a single hardware.aml file in the project output directory.
/// </summary>
public sealed class HardwareExporter : IHardwareExporter
{
    private readonly ProjectHolder _projectHolder;

    public HardwareExporter(ProjectHolder projectHolder)
    {
        _projectHolder = projectHolder ?? throw new ArgumentNullException(nameof(projectHolder));
    }

    public ExportResult Export(HardwareContext hardware, string outputDirectory)
    {
        if (_projectHolder.Project == null)
            throw new InvalidOperationException("No TIA Project is open. Call ProjectExporter.Export first.");

        var project = (Project)_projectHolder.Project;
        Directory.CreateDirectory(outputDirectory);

        try
        {
            // Only project-level export — single hardware.aml file
            var caxProvider = project.GetService<CaxProvider>();
            if (caxProvider == null)
            {
                Log.Warning("CaxProvider service not available for project {Name}. " +
                            "Skipping hardware export.", project.Name);
                return new ExportResult { ExportType = "hardware", ExportTime = DateTime.UtcNow.ToString("O"), SuccessCount = 0, FailureCount = 0 };
            }

            var projectFilePath = Path.Combine(outputDirectory, "hardware.aml");
            Log.Information("Exporting project hardware configuration to {Path}", projectFilePath);

            var result = caxProvider.Export(project, new FileInfo(projectFilePath));

            if (result != null)
            {
                LogHardwareExportResult(result, "project");
            }

            Log.Information("Hardware export completed to {Directory}", outputDirectory);
            return new ExportResult { ExportType = "hardware", ExportTime = DateTime.UtcNow.ToString("O"), SuccessCount = 1, FailureCount = result?.ErrorCount ?? 0 };
        }
        catch (EngineeringException ex)
        {
            Log.Error(ex, "TIA Portal error during hardware export");
            throw new ExportException(ExitCodes.ExportFailed,
                $"Hardware export failed: {ex.Message}", ex);
        }
    }

    private static void LogHardwareExportResult(TransferResult result, string targetName)
    {
        Log.Information("Hardware export result for {Target}: State={State}, Errors={ErrorCount}, Warnings={WarningCount}",
            targetName, result.State, result.ErrorCount, result.WarningCount);

        if (result.WarningCount > 0 || result.ErrorCount > 0)
        {
            foreach (var message in result.Messages)
            {
                if (result.ErrorCount > 0)
                    Log.Error("Hardware export: {Message}", message.Message);
                else
                    Log.Warning("Hardware export: {Message}", message.Message);
            }
        }
    }
}