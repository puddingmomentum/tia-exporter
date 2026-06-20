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

/// <summary>
/// Exports PLC watch tables as SimaticML XML files using the TIA Portal Openness API.
/// Each watch table is exported as a separate .xml file via PlcWatchTable.Export().
///
/// When KeepFolderStructure=true: preserves TIA Portal watch table group hierarchy as nested directories.
/// When KeepFolderStructure=false (default): exports all watch tables flat into the output directory.
/// </summary>
public sealed class WatchTableExporter : IWatchTableExporter
{
    private readonly PlcSoftwareHolder _plcHolder;

    public WatchTableExporter(PlcSoftwareHolder plcHolder)
    {
        _plcHolder = plcHolder ?? throw new ArgumentNullException(nameof(plcHolder));
    }

    public void Export(PlcContext plc, WatchTableExportOptions options)
    {
        if (_plcHolder.PlcSoftware == null)
            throw new InvalidOperationException("No PlcSoftware available.");

        var plcSoftware = (PlcSoftware)_plcHolder.PlcSoftware;
        var watchGroup = plcSoftware.WatchAndForceTableGroup;

        Log.Information("Exporting watch tables for PLC {Name}", plc.PlcName);
        Directory.CreateDirectory(options.OutputDirectory);

        var exportedCount = 0;

        if (options.KeepFolderStructure)
        {
            ExportWatchTableGroupRecursive(watchGroup, options.OutputDirectory, ref exportedCount);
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
                    exportedCount++;
                }
                catch (EngineeringException ex)
                {
                    Log.Warning(ex, "Failed to export watch table {Name}. Skipping.", tables[i].Name);
                }
            }
        }

        Log.Information("Watch table export completed for PLC {Name}: {Count} tables exported", plc.PlcName, exportedCount);
    }

    /// <summary>
    /// Recursively exports watch tables preserving the TIA Portal group hierarchy as nested directories.
    /// Uses PlcWatchAndForceTableGroup as root and PlcWatchAndForceTableUserGroup for sub-groups.
    /// </summary>
    private void ExportWatchTableGroupRecursive(PlcWatchAndForceTableGroup group, string currentPath, ref int exportedCount)
    {
        // Export watch tables in this group
        foreach (PlcWatchTable watchTable in group.WatchTables)
        {
            try
            {
                ExportSingleWatchTable(watchTable, currentPath);
                exportedCount++;
            }
            catch (EngineeringException ex)
            {
                Log.Warning(ex, "Failed to export watch table {Name}. Skipping.", watchTable.Name);
            }
        }

        // Recurse into sub-groups
        foreach (PlcWatchAndForceTableUserGroup subGroup in group.Groups)
        {
            try
            {
                var subDir = Path.Combine(currentPath, FileNameSanitizer.Sanitize(subGroup.Name));
                Directory.CreateDirectory(subDir);
                ExportWatchTableUserGroupRecursive(subGroup, subDir, ref exportedCount);
            }
            catch (EngineeringException ex)
            {
                Log.Warning(ex, "Failed to process watch table group {Name}. Skipping.", subGroup.Name);
            }
        }
    }

    /// <summary>
    /// Recursively exports watch tables from user groups (PlcWatchAndForceTableUserGroup),
    /// which can contain nested user groups.
    /// </summary>
    private void ExportWatchTableUserGroupRecursive(PlcWatchAndForceTableUserGroup group, string currentPath, ref int exportedCount)
    {
        // Export watch tables in this user group
        foreach (PlcWatchTable watchTable in group.WatchTables)
        {
            try
            {
                ExportSingleWatchTable(watchTable, currentPath);
                exportedCount++;
            }
            catch (EngineeringException ex)
            {
                Log.Warning(ex, "Failed to export watch table {Name}. Skipping.", watchTable.Name);
            }
        }

        // Recurse into nested user groups
        foreach (PlcWatchAndForceTableUserGroup subGroup in group.Groups)
        {
            try
            {
                var subDir = Path.Combine(currentPath, FileNameSanitizer.Sanitize(subGroup.Name));
                Directory.CreateDirectory(subDir);
                ExportWatchTableUserGroupRecursive(subGroup, subDir, ref exportedCount);
            }
            catch (EngineeringException ex)
            {
                Log.Warning(ex, "Failed to process watch table group {Name}. Skipping.", subGroup.Name);
            }
        }
    }

    /// <summary>
    /// Collects all watch tables from the root group and all nested user groups (flat mode).
    /// All tables will be exported into a single directory.
    /// </summary>
    private List<PlcWatchTable> CollectAllWatchTables(PlcWatchAndForceTableGroup group)
    {
        var tables = new List<PlcWatchTable>();
        foreach (PlcWatchTable watchTable in group.WatchTables)
            tables.Add(watchTable);
        foreach (PlcWatchAndForceTableUserGroup subGroup in group.Groups)
            CollectAllWatchTablesFromUserGroup(subGroup, tables);
        return tables;
    }

    /// <summary>
    /// Recursively collects watch tables from a user group and its sub-groups.
    /// </summary>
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