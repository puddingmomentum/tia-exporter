using System;
using System.Collections.Generic;
using System.IO;
using Serilog;
using Siemens.Engineering;
using Siemens.Engineering.SW;
using Siemens.Engineering.SW.Types;
using Siemens.Engineering.SW.ExternalSources;
using TiaExporter.Core.Enums;
using TiaExporter.Core.Interfaces;
using TiaExporter.Core.Models;
using TiaExporter.Openness.Access;
using TiaExporter.Openness.Helpers;

using SiemensExportOptions = Siemens.Engineering.ExportOptions;

namespace TiaExporter.Openness.Exporters;

/// <summary>
/// Exports PLC user-defined data types (UDTs and Safety UDTs)
/// using the TIA Portal Openness API.
/// Supports SimaticML (.xml), ExternalSource (.udt), and SimaticSD (.s7dcl/.s7res) formats.
///
/// When KeepFolderStructure=true: preserves TIA Portal type group hierarchy as nested directories.
/// When KeepFolderStructure=false (default):
///   All UDTs are collected from all groups and exported flat into the output directory.
///   Safety detection determines export format but all files go to the same directory.
/// </summary>
public sealed class UdtExporter : IUdtExporter
{
    private readonly PlcSoftwareHolder _plcHolder;

    public UdtExporter(PlcSoftwareHolder plcHolder)
    {
        _plcHolder = plcHolder ?? throw new ArgumentNullException(nameof(plcHolder));
    }

    public ExportResult Export(PlcContext plc, UdtExportOptions options)
    {
        if (_plcHolder.PlcSoftware == null)
            throw new InvalidOperationException("No PlcSoftware available.");

        var plcSoftware = (PlcSoftware)_plcHolder.PlcSoftware;
        var typeGroup = plcSoftware.TypeGroup;

        Log.Information("Exporting UDTs for PLC {Name}", plc.PlcName);

        ExportResult result;
        if (options.KeepFolderStructure)
        {
            result = ExportWithFolderStructure(typeGroup, plcSoftware, options);
        }
        else
        {
            result = ExportWithFlatStructure(typeGroup, plcSoftware, options);
        }

        Log.Information("UDT export completed for PLC {Name}", plc.PlcName);
        return result;
    }

    /// <summary>
    /// Preserve TIA Portal type group hierarchy as nested directories.
    /// Safety detection still determines export format but NOT directory path.
    /// </summary>
    private ExportResult ExportWithFolderStructure(PlcTypeGroup typeGroup, PlcSoftware plcSoftware, UdtExportOptions options)
    {
        Directory.CreateDirectory(options.OutputDirectory);

        var externalSourceTypes = new List<(PlcType Type, bool IsSafety, string OutputDir)>();
        var successCount = 0;
        var failureCount = 0;

        ExportTypeGroupRecursive(typeGroup, options.OutputDirectory, options, plcSoftware, externalSourceTypes, ref successCount, ref failureCount);

        // Batch export ExternalSource format
        if (externalSourceTypes.Count > 0)
        {
            ExportTypesAsExternalSource(plcSoftware, externalSourceTypes);
        }

        Log.Information("Exported {Count} UDT(s) for PLC {Name} (folder structure preserved)", successCount, plcSoftware.Name);
        return new ExportResult { ExportType = "udts", ExportTime = DateTime.UtcNow.ToString("O"), SuccessCount = successCount, FailureCount = failureCount };
    }

    private void ExportTypeGroupRecursive(
        PlcTypeGroup group,
        string currentPath,
        UdtExportOptions options,
        PlcSoftware plcSoftware,
        List<(PlcType Type, bool IsSafety, string OutputDir)> externalSourceTypes,
        ref int successCount,
        ref int failureCount)
    {
        foreach (PlcType plcType in group.Types)
        {
            try
            {
                var isSafety = IsSafetyType(plcType);
                var format = isSafety
                    ? BlockFormatResolver.ResolveSafetyUdtFormat(options.SafetyUdtFormat)
                    : BlockFormatResolver.ResolveUdtFormat(options.UdtFormat);

                Directory.CreateDirectory(currentPath);

                switch (format)
                {
                    case ExportFormat.SimaticML:
                        ExportAsSimaticML(plcType, currentPath);
                        successCount++;
                        break;

                    case ExportFormat.ExternalSource:
                        externalSourceTypes.Add((plcType, isSafety, currentPath));
                        successCount++;
                        break;

                    case ExportFormat.SimaticSD:
                        ExportAsSimaticSD(plcType, currentPath);
                        successCount++;
                        break;
                }
            }
            catch (EngineeringException ex)
            {
                failureCount++;
                Log.Warning(ex, "Failed to export type {Name}. Skipping.", plcType.Name);
            }
        }

        foreach (PlcTypeGroup subGroup in group.Groups)
        {
            try
            {
                var subDir = Path.Combine(currentPath, FileNameSanitizer.Sanitize(subGroup.Name));
                Directory.CreateDirectory(subDir);
                ExportTypeGroupRecursive(subGroup, subDir, options, plcSoftware, externalSourceTypes, ref successCount, ref failureCount);
            }
            catch (EngineeringException ex)
            {
                Log.Warning(ex, "Failed to process type group {Name}. Skipping.", subGroup.Name);
            }
        }
    }

    /// <summary>
    /// Flat structure: all UDTs exported directly into the output directory.
    /// Safety detection determines export format (SimaticML vs ExternalSource vs SimaticSD)
    /// but all files go flat into the same directory.
    /// </summary>
    private ExportResult ExportWithFlatStructure(PlcTypeGroup typeGroup, PlcSoftware plcSoftware, UdtExportOptions options)
    {
        Directory.CreateDirectory(options.OutputDirectory);

        // Collect all types from root and sub-groups
        var types = CollectAllTypes(typeGroup);
        Log.Information("Found {Count} data type(s) in PLC {Name}", types.Count, plcSoftware.Name);

        var externalSourceTypes = new List<(PlcType Type, bool IsSafety, string OutputDir)>();
        var successCount = 0;
        var failureCount = 0;

        for (int i = 0; i < types.Count; i++)
        {
            var plcType = types[i];
            var pct = (i + 1) * 100 / types.Count;
            var lastPct = i * 100 / types.Count;
            if (pct / 10 > lastPct / 10)
                Log.Information("Exporting UDTs for PLC {Name}: {Pct}% ({Current}/{Total})",
                    plcSoftware.Name, pct, i + 1, types.Count);

            try
            {
                var isSafety = IsSafetyType(plcType);
                var format = isSafety
                    ? BlockFormatResolver.ResolveSafetyUdtFormat(options.SafetyUdtFormat)
                    : BlockFormatResolver.ResolveUdtFormat(options.UdtFormat);

                switch (format)
                {
                    case ExportFormat.SimaticML:
                        ExportAsSimaticML(plcType, options.OutputDirectory);
                        break;

                    case ExportFormat.ExternalSource:
                        externalSourceTypes.Add((plcType, isSafety, options.OutputDirectory));
                        break;

                    case ExportFormat.SimaticSD:
                        ExportAsSimaticSD(plcType, options.OutputDirectory);
                        break;
                }

                successCount++;
            }
            catch (EngineeringException ex)
            {
                failureCount++;
                Log.Warning(ex, "Failed to export type {Name}. Skipping.", plcType.Name);
            }
        }

        // Batch export ExternalSource format
        if (externalSourceTypes.Count > 0)
        {
            ExportTypesAsExternalSource(plcSoftware, externalSourceTypes);
        }

        return new ExportResult { ExportType = "udts", ExportTime = DateTime.UtcNow.ToString("O"), SuccessCount = successCount, FailureCount = failureCount };
    }

    private bool IsSafetyType(PlcType plcType)
    {
        var name = plcType.Name;
        return name.StartsWith("F_", StringComparison.OrdinalIgnoreCase)
            || name.Contains("_F_", StringComparison.OrdinalIgnoreCase);
    }

    private void ExportAsSimaticML(PlcType plcType, string outputDir)
    {
        var fileName = $"{FileNameSanitizer.Sanitize(plcType.Name)}.xml";
        var filePath = Path.Combine(outputDir, fileName);
        Log.Debug("Exporting type {Name} as SimaticML to {Path}", plcType.Name, filePath);
        plcType.Export(new FileInfo(filePath), SiemensExportOptions.WithDefaults);
    }

    private void ExportAsSimaticSD(PlcType plcType, string outputDir)
    {
        try
        {
            var dirInfo = new DirectoryInfo(outputDir);
            var fileName = FileNameSanitizer.Sanitize(plcType.Name);
            Log.Debug("Exporting type {Name} as SimaticSD to {Path}", plcType.Name, outputDir);
            plcType.ExportAsDocuments(dirInfo, fileName);
        }
        catch (EngineeringException ex)
        {
            Log.Warning(ex, "SimaticSD export failed for type {Name}. Falling back to SimaticML.", plcType.Name);
            ExportAsSimaticML(plcType, outputDir);
        }
    }

    /// <summary>
    /// ExternalSource export: each entry carries its own output directory.
    /// </summary>
    private void ExportTypesAsExternalSource(
        PlcSoftware plcSoftware,
        List<(PlcType Type, bool IsSafety, string OutputDir)> types)
    {
        var externalSourceGroup = plcSoftware.ExternalSourceGroup;

        foreach (var (plcType, isSafety, typeOutputDir) in types)
        {
            try
            {
                if (plcType is not IGenerateSource generateSource)
                {
                    Directory.CreateDirectory(typeOutputDir);
                    ExportAsSimaticML(plcType, typeOutputDir);
                    continue;
                }

                Directory.CreateDirectory(typeOutputDir);

                // UDT external sources use .udt extension
                var sourceFileName = $"{FileNameSanitizer.Sanitize(plcType.Name)}.udt";
                var sourceFilePath = Path.Combine(typeOutputDir, sourceFileName);

                Log.Debug("Generating external source for type {Name} to {Path}", plcType.Name, sourceFilePath);

                externalSourceGroup.GenerateSource(
                    new[] { generateSource },
                    new FileInfo(sourceFilePath));
            }
            catch (EngineeringException ex)
            {
                Log.Warning(ex, "Failed to generate external source for type {Name}. Falling back to SimaticML.",
                    plcType.Name);
                Directory.CreateDirectory(typeOutputDir);
                ExportAsSimaticML(plcType, typeOutputDir);
            }
        }
    }

    private List<PlcType> CollectAllTypes(PlcTypeGroup group)
    {
        var types = new List<PlcType>();
        CollectAllTypes(group, types);
        return types;
    }

    private static void CollectAllTypes(PlcTypeGroup group, List<PlcType> types)
    {
        foreach (PlcType plcType in group.Types)
            types.Add(plcType);
        foreach (PlcTypeGroup subGroup in group.Groups)
            CollectAllTypes(subGroup, types);
    }
}