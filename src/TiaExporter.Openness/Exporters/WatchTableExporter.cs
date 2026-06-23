using System;
using System.Collections.Generic;
using System.IO;
using Serilog;
using Siemens.Engineering;
using Siemens.Engineering.SW;
using Siemens.Engineering.SW.WatchAndForceTables;
using TiaExporter.Core.Interfaces;
using TiaExporter.Core.Models;
using TiaExporter.Openness.Access;
using TiaExporter.Openness.Helpers;

using SiemensExportOptions = Siemens.Engineering.ExportOptions;

namespace TiaExporter.Openness.Exporters;

public sealed class WatchTableExporter : IWatchTableExporter
{
    private readonly PlcSoftwareHolder _plcHolder;

    public WatchTableExporter(PlcSoftwareHolder plcHolder)
    {
        _plcHolder = plcHolder ?? throw new ArgumentNullException(nameof(plcHolder));
    }

    public ExportResult Export(PlcContext plc, WatchTableExportOptions options)
    {
        if (_plcHolder.PlcSoftware == null)
            throw new InvalidOperationException("No PlcSoftware available.");

        var plcSoftware = (PlcSoftware)_plcHolder.PlcSoftware;
        var watchGroup = plcSoftware.WatchAndForceTableGroup;

        Log.Information("Exporting watch tables for PLC {Name}", plc.PlcName);
        Directory.CreateDirectory(options.OutputDirectory);

        var successCount = 0;
        var failureCount = 0;

        if (options.KeepFolderStructure)
        {
            ExportWatchTableGroupRecursive(watchGroup, options.OutputDirectory, ref successCount, ref failureCount);
        }
        else
        {
            var tables = CollectAllWatchTables(watchGroup);
            Log.Information("Found {Count} watch table(s) in PLC {Name}", tables.Count, plc.PlcName);

            for (int i = 0; i < tables.Count; i++)
            {
                var pct = (i + 1) * 100 / tables.Count;
                var lastPct = i * 100 / tables.Count;
                if (pct / 10 > lastPct / 10)
                    Log.Information("Exporting watch tables for PLC {Name}: {Pct}% ({Current}/{Total})",
                        plc.PlcName, pct, i + 1, tables.Count);

                try
                {
                    ExportSingleWatchTable(tables[i], options.OutputDirectory);
                    successCount++;
                }
                catch (EngineeringException ex)
                {
                    failureCount++;
                    Log.Warning(ex, "Failed to export watch table {Name}. Skipping.", tables[i].Name);
                }
            }
        }

        Log.Information("Watch table export completed for PLC {Name}: {Count} tables exported", plc.PlcName, successCount);
        return new ExportResult { ExportType = "watchtables", ExportTime = DateTime.UtcNow.ToString("O"), SuccessCount = successCount, FailureCount = failureCount };
    }

    private void ExportWatchTableGroupRecursive(PlcWatchAndForceTableGroup group, string currentPath, ref int successCount, ref int failureCount)
    {
        foreach (PlcWatchTable watchTable in group.WatchTables)
        {
            try
            {
                ExportSingleWatchTable(watchTable, currentPath);
                successCount++;
            }
            catch (EngineeringException ex)
            {
                failureCount++;
                Log.Warning(ex, "Failed to export watch table {Name}. Skipping.", watchTable.Name);
            }
        }

        foreach (PlcWatchAndForceTableUserGroup subGroup in group.Groups)
        {
            try
            {
                var subDir = Path.Combine(currentPath, FileNameSanitizer.Sanitize(subGroup.Name));
                Directory.CreateDirectory(subDir);
                ExportWatchTableUserGroupRecursive(subGroup, subDir, ref successCount, ref failureCount);
            }
            catch (EngineeringException ex)
            {
                Log.Warning(ex, "Failed to process watch table group {Name}. Skipping.", subGroup.Name);
            }
        }
    }

    private void ExportWatchTableUserGroupRecursive(PlcWatchAndForceTableUserGroup group, string currentPath, ref int successCount, ref int failureCount)
    {
        foreach (PlcWatchTable watchTable in group.WatchTables)
        {
            try
            {
                ExportSingleWatchTable(watchTable, currentPath);
                successCount++;
            }
            catch (EngineeringException ex)
            {
                failureCount++;
                Log.Warning(ex, "Failed to export watch table {Name}. Skipping.", watchTable.Name);
            }
        }

        foreach (PlcWatchAndForceTableUserGroup subGroup in group.Groups)
        {
            try
            {
                var subDir = Path.Combine(currentPath, FileNameSanitizer.Sanitize(subGroup.Name));
                Directory.CreateDirectory(subDir);
                ExportWatchTableUserGroupRecursive(subGroup, subDir, ref successCount, ref failureCount);
            }
            catch (EngineeringException ex)
            {
                Log.Warning(ex, "Failed to process watch table group {Name}. Skipping.", subGroup.Name);
            }
        }
    }

    private List<PlcWatchTable> CollectAllWatchTables(PlcWatchAndForceTableGroup group)
    {
        var tables = new List<PlcWatchTable>();
        foreach (PlcWatchTable watchTable in group.WatchTables)
            tables.Add(watchTable);
        foreach (PlcWatchAndForceTableUserGroup subGroup in group.Groups)
            CollectAllWatchTablesFromUserGroup(subGroup, tables);
        return tables;
    }

    private static void CollectAllWatchTablesFromUserGroup(PlcWatchAndForceTableUserGroup group, List<PlcWatchTable> tables)
    {
        foreach (PlcWatchTable watchTable in group.WatchTables)
            tables.Add(watchTable);
        foreach (PlcWatchAndForceTableUserGroup subGroup in group.Groups)
            CollectAllWatchTablesFromUserGroup(subGroup, tables);
    }

    private void ExportSingleWatchTable(PlcWatchTable watchTable, string outputDirectory)
    {
        var fileName = $"{FileNameSanitizer.Sanitize(watchTable.Name)}.xml";
        var filePath = Path.Combine(outputDirectory, fileName);

        Log.Debug("Exporting watch table {Name} to {Path}", watchTable.Name, filePath);
        watchTable.Export(new FileInfo(filePath), SiemensExportOptions.WithDefaults);
    }
}
