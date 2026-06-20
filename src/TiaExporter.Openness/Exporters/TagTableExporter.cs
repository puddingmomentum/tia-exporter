using System;
using System.Collections.Generic;
using System.IO;
using Serilog;
using Siemens.Engineering;
using Siemens.Engineering.SW;
using Siemens.Engineering.SW.Tags;
using TiaExporter.Core.Interfaces;
using TiaExporter.Core.Models;
using TiaExporter.Openness.Access;
using TiaExporter.Openness.Helpers;

using SiemensExportOptions = Siemens.Engineering.ExportOptions;

namespace TiaExporter.Openness.Exporters;

/// <summary>
/// Exports PLC tag tables as SimaticML XML files using the TIA Portal Openness API.
/// Each tag table is exported as a separate .xml file via PlcTagTable.Export().
/// User/System Constants groups are skipped — only actual tag tables are exported.
///
/// Note: The TIA Portal API uses two different types for the tag table group hierarchy:
///   - PlcTagTableGroup (root group from PlcSoftware.TagTableGroup)
///   - PlcTagTableUserGroup (sub-groups accessed via .Groups)
/// Both types have .TagTables and .Groups properties, but PlcTagTableGroup.Groups
/// returns PlcTagTableUserGroup items, NOT PlcTagTableGroup items.
///
/// When KeepFolderStructure=true: preserves TIA Portal tag table group hierarchy as nested directories.
/// When KeepFolderStructure=false (default): exports all tag tables flat into the output directory.
/// </summary>
public sealed class TagTableExporter : ITagTableExporter
{
    private readonly PlcSoftwareHolder _plcHolder;

    public TagTableExporter(PlcSoftwareHolder plcHolder)
    {
        _plcHolder = plcHolder ?? throw new ArgumentNullException(nameof(plcHolder));
    }

    public void Export(PlcContext plc, TagTableExportOptions options)
    {
        if (_plcHolder.PlcSoftware == null)
            throw new InvalidOperationException("No PlcSoftware available.");

        var plcSoftware = (PlcSoftware)_plcHolder.PlcSoftware;
        var tagTableGroup = plcSoftware.TagTableGroup;

        Log.Information("Exporting tag tables for PLC {Name}", plc.PlcName);
        Directory.CreateDirectory(options.OutputDirectory);

        var exportedCount = 0;

        if (options.KeepFolderStructure)
        {
            ExportTagTableGroup(tagTableGroup, options.OutputDirectory, ref exportedCount);
        }
        else
        {
            var tables = CollectAllTagTables(tagTableGroup);
            Log.Information("Found {Count} tag table(s) in PLC {Name}", tables.Count, plc.PlcName);

            for (int i = 0; i < tables.Count; i++)
            {
                var pct = (i + 1) * 100 / tables.Count;
                var lastPct = i * 100 / tables.Count;
                if (pct / 10 > lastPct / 10)
                    Log.Information("Exporting tag tables for PLC {Name}: {Pct}% ({Current}/{Total})",
                        plc.PlcName, pct, i + 1, tables.Count);

                try
                {
                    ExportSingleTagTable(tables[i], options.OutputDirectory);
                    exportedCount++;
                }
                catch (EngineeringException ex)
                {
                    Log.Warning(ex, "Failed to export tag table {Name}. Skipping.", tables[i].Name);
                }
            }
        }

        Log.Information("Tag table export completed for PLC {Name}: {Count} tables exported", plc.PlcName, exportedCount);
    }

    /// <summary>
    /// Exports tag tables from the root PlcTagTableGroup, preserving group hierarchy.
    /// The root group's .Groups returns PlcTagTableUserGroup items.
    /// </summary>
    private void ExportTagTableGroup(PlcTagTableGroup group, string outputDirectory, ref int exportedCount)
    {
        // Export tables in this group
        foreach (PlcTagTable tagTable in group.TagTables)
        {
            try
            {
                ExportSingleTagTable(tagTable, outputDirectory);
                exportedCount++;
            }
            catch (EngineeringException ex)
            {
                Log.Warning(ex, "Failed to export tag table {Name}. Skipping.", tagTable.Name);
            }
        }

        // Recurse into sub-groups (PlcTagTableUserGroup items)
        foreach (PlcTagTableUserGroup subGroup in group.Groups)
        {
            try
            {
                // Skip User_Constants and System_Constants groups
                // if (IsConstantsGroup(subGroup.Name))
                // {
                //     Log.Debug("Skipping constants group: {Name}", subGroup.Name);
                //     continue;
                // }

                var subDir = Path.Combine(outputDirectory, FileNameSanitizer.Sanitize(subGroup.Name));
                Directory.CreateDirectory(subDir);
                ExportTagTableUserGroup(subGroup, subDir, ref exportedCount);
            }
            catch (EngineeringException ex)
            {
                Log.Warning(ex, "Failed to process tag table group {Name}. Skipping.", subGroup.Name);
            }
        }
    }

    /// <summary>
    /// Recursively exports tag tables from a PlcTagTableUserGroup,
    /// preserving the group hierarchy as nested directories.
    /// </summary>
    private void ExportTagTableUserGroup(PlcTagTableUserGroup group, string outputDirectory, ref int exportedCount)
    {
        // Export tables in this user group
        foreach (PlcTagTable tagTable in group.TagTables)
        {
            try
            {
                ExportSingleTagTable(tagTable, outputDirectory);
                exportedCount++;
            }
            catch (EngineeringException ex)
            {
                Log.Warning(ex, "Failed to export tag table {Name}. Skipping.", tagTable.Name);
            }
        }

        // Recurse into nested user groups
        foreach (PlcTagTableUserGroup subGroup in group.Groups)
        {
            try
            {
                // // Skip User_Constants and System_Constants groups
                // if (IsConstantsGroup(subGroup.Name))
                // {
                //     Log.Debug("Skipping constants group: {Name}", subGroup.Name);
                //     continue;
                // }

                var subDir = Path.Combine(outputDirectory, FileNameSanitizer.Sanitize(subGroup.Name));
                Directory.CreateDirectory(subDir);
                ExportTagTableUserGroup(subGroup, subDir, ref exportedCount);
            }
            catch (EngineeringException ex)
            {
                Log.Warning(ex, "Failed to process tag table group {Name}. Skipping.", subGroup.Name);
            }
        }
    }

    private List<PlcTagTable> CollectAllTagTables(PlcTagTableGroup group)
    {
        var tables = new List<PlcTagTable>();
        foreach (PlcTagTable tagTable in group.TagTables)
            tables.Add(tagTable);
        foreach (PlcTagTableUserGroup subGroup in group.Groups)
            CollectAllTagTablesFromUserGroup(subGroup, tables);
        return tables;
    }

    /// <summary>
    /// Recursively collects tag tables from a PlcTagTableUserGroup and its sub-groups.
    /// </summary>
    private static void CollectAllTagTablesFromUserGroup(PlcTagTableUserGroup group, List<PlcTagTable> tables)
    {
        foreach (PlcTagTable tagTable in group.TagTables)
            tables.Add(tagTable);
        foreach (PlcTagTableUserGroup subGroup in group.Groups)
            CollectAllTagTablesFromUserGroup(subGroup, tables);
    }

    /// <summary>
    /// Determines whether a tag table group name represents a constants group
    /// rather than a regular tag table group. Constants groups contain
    /// PlcUserConstant and PlcSystemConstant objects which should be excluded
    /// from tag table exports.
    /// </summary>
    private static bool IsConstantsGroup(string groupName)
    {
        if (string.IsNullOrEmpty(groupName))
            return false;

        // TIA Portal stores constants in groups named "User Constants" or "System Constants"
        // (localized names vary). Check for common patterns.
        var lower = groupName.ToLowerInvariant();
        return lower.Contains("user constant")
            || lower.Contains("system constant")
            || lower == "user_constants"
            || lower == "system_constants"
            || lower == "userconstants"
            || lower == "systemconstants";
    }

    private void ExportSingleTagTable(PlcTagTable tagTable, string outputDirectory)
    {
        var fileName = $"{FileNameSanitizer.Sanitize(tagTable.Name)}.xml";
        var filePath = Path.Combine(outputDirectory, fileName);

        Log.Debug("Exporting tag table {Name} to {Path}", tagTable.Name, filePath);
        tagTable.Export(new FileInfo(filePath), SiemensExportOptions.WithDefaults);
    }
}