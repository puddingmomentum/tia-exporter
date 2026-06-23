using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Serilog;
using Siemens.Engineering;
using Siemens.Engineering.SW;
using Siemens.Engineering.SW.Blocks;
using Siemens.Engineering.SW.ExternalSources;
using TiaExporter.Core.Interfaces;
using TiaExporter.Core.Models;
using TiaExporter.Openness.Access;
using TiaExporter.Openness.Helpers;

using SiemensExportOptions = Siemens.Engineering.ExportOptions;

namespace TiaExporter.Openness.Exporters;

/// <summary>
/// Exports PLC blocks (OB, FB, FC, DB, Safety) using the TIA Portal Openness API.
/// Supports three export formats: SimaticML (.xml), ExternalSource (.scl/.stl/.db), SimaticSD (.s7dcl/.s7res).
///
/// When KeepFolderStructure=false (default):
///   blocks/
///     Organization_Block/  (*.xml, *.scl, *.stl, *.db, *.s7dcl, *.s7res)
///     Function_Block/
///     Function/
///     Data_Block/
///
/// When KeepFolderStructure=true:
///   blocks/
///     <TIA group name>/  (nested directories mirroring the PLC block group tree)
/// </summary>
public sealed class BlockExporter : IBlockExporter
{
    private readonly PlcSoftwareHolder _plcHolder;

    public BlockExporter(PlcSoftwareHolder plcHolder)
    {
        _plcHolder = plcHolder ?? throw new ArgumentNullException(nameof(plcHolder));
    }

    public ExportResult Export(PlcContext plc, BlockExportOptions options)
    {
        if (_plcHolder.PlcSoftware == null)
            throw new InvalidOperationException("No PlcSoftware available. Ensure ProjectExporter has set the PlcSoftwareHolder.");

        var plcSoftware = (PlcSoftware)_plcHolder.PlcSoftware;
        var blockGroup = plcSoftware.BlockGroup;

        Log.Information("Exporting blocks for PLC {Name}", plc.PlcName);

        ExportResult result;
        if (options.KeepFolderStructure)
        {
            result = ExportWithFolderStructure(blockGroup, plcSoftware, options);
        }
        else
        {
            result = ExportWithFlatStructure(blockGroup, plcSoftware, options);
        }

        Log.Information("Block export completed for PLC {Name}", plc.PlcName);
        return result;
    }

    /// <summary>
    /// Preserve TIA Portal block group hierarchy as nested directories.
    /// </summary>
    private ExportResult ExportWithFolderStructure(PlcBlockGroup blockGroup, PlcSoftware plcSoftware, BlockExportOptions options)
    {
        Directory.CreateDirectory(options.OutputDirectory);

        var externalSourceBlocks = new List<(PlcBlock Block, BlockCategory Category, string OutputDir)>();
        var successCount = 0;
        var failureCount = 0;

        ExportBlockGroupRecursive(blockGroup, options.OutputDirectory, options, externalSourceBlocks, ref successCount, ref failureCount);

        // Batch export ExternalSource format
        if (externalSourceBlocks.Count > 0)
        {
            ExportBlocksAsExternalSource(plcSoftware, externalSourceBlocks);
        }

        Log.Information("Exported {Count} block(s) for PLC {Name} (folder structure preserved)", successCount, plcSoftware.Name);
        return new ExportResult { ExportType = "blocks", ExportTime = DateTime.UtcNow.ToString("O"), SuccessCount = successCount, FailureCount = failureCount };
    }

    private void ExportBlockGroupRecursive(
        PlcBlockGroup group,
        string currentPath,
        BlockExportOptions options,
        List<(PlcBlock Block, BlockCategory Category, string OutputDir)> externalSourceBlocks,
        ref int successCount,
        ref int failureCount)
    {
        // Export blocks in this group
        foreach (PlcBlock block in group.Blocks)
        {
            try
            {
                if (block.IsKnowHowProtected)
                {
                    Log.Warning("Skipping know-how protected block: {Name}", block.Name);
                    continue;
                }

                var category = BlockTypeClassifier.Classify(block);
                var format = ResolveFormatForBlock(block, options);

                switch (format)
                {
                    case ExportFormat.SimaticML:
                        ExportAsSimaticML(block, currentPath);
                        successCount++;
                        break;

                    case ExportFormat.ExternalSource:
                        externalSourceBlocks.Add((block, category, currentPath));
                        successCount++;
                        break;

                    case ExportFormat.SimaticSD:
                        ExportAsSimaticSD(block, currentPath);
                        successCount++;
                        break;
                }
            }
            catch (EngineeringException ex)
            {
                failureCount++;
                Log.Warning(ex, "Failed to export block {Name}. Skipping.", block.Name);
            }
            catch (Exception ex)
            {
                failureCount++;
                Log.Warning(ex, "Unexpected error exporting block {Name}. Skipping.", block.Name);
            }
        }

        // Recurse into sub-groups
        foreach (PlcBlockGroup subGroup in group.Groups)
        {
            try
            {
                var subDir = Path.Combine(currentPath, FileNameSanitizer.Sanitize(subGroup.Name));
                Directory.CreateDirectory(subDir);
                ExportBlockGroupRecursive(subGroup, subDir, options, externalSourceBlocks, ref successCount, ref failureCount);
            }
            catch (EngineeringException ex)
            {
                Log.Warning(ex, "Failed to process block group {Name}. Skipping.", subGroup.Name);
            }
        }
    }

    /// <summary>
    /// Flat structure: sort blocks into type-based directories.
    /// </summary>
    private ExportResult ExportWithFlatStructure(PlcBlockGroup blockGroup, PlcSoftware plcSoftware, BlockExportOptions options)
    {
        var subdirs = new[] { "Organization_Block", "Function_Block", "Function", "Data_Block" };
        foreach (var dir in subdirs)
        {
            Directory.CreateDirectory(Path.Combine(options.OutputDirectory, dir));
        }

        var blocks = CollectAllBlocks(blockGroup);
        Log.Information("Found {Count} block(s) in PLC {Name}", blocks.Count, plcSoftware.Name);

        var externalSourceBlocks = new List<(PlcBlock Block, BlockCategory Category, string OutputDir)>();
        var successCount = 0;
        var failureCount = 0;

        for (int i = 0; i < blocks.Count; i++)
        {
            var block = blocks[i];
            var pct = (i + 1) * 100 / blocks.Count;
            var lastPct = i * 100 / blocks.Count;
            if (pct / 10 > lastPct / 10)
                Log.Information("Exporting blocks for PLC {Name}: {Pct}% ({Current}/{Total})",
                    plcSoftware.Name, pct, i + 1, blocks.Count);

            try
            {
                if (block.IsKnowHowProtected)
                {
                    Log.Warning("Skipping know-how protected block: {Name}", block.Name);
                    continue;
                }

                var category = BlockTypeClassifier.Classify(block);
                var subDir = GetSimplifiedSubDir(category);
                var format = ResolveFormatForBlock(block, options);
                var outputDir = Path.Combine(options.OutputDirectory, subDir);

                switch (format)
                {
                    case ExportFormat.SimaticML:
                        ExportAsSimaticML(block, outputDir);
                        break;

                    case ExportFormat.ExternalSource:
                        externalSourceBlocks.Add((block, category, outputDir));
                        break;

                    case ExportFormat.SimaticSD:
                        ExportAsSimaticSD(block, outputDir);
                        break;
                }

                successCount++;
            }
            catch (EngineeringException ex)
            {
                failureCount++;
                Log.Warning(ex, "Failed to export block {Name}. Skipping.", block.Name);
            }
            catch (Exception ex)
            {
                failureCount++;
                Log.Warning(ex, "Unexpected error exporting block {Name}. Skipping.", block.Name);
            }
        }

        // Batch export ExternalSource format
        if (externalSourceBlocks.Count > 0)
        {
            ExportBlocksAsExternalSource(plcSoftware, externalSourceBlocks);
        }

        return new ExportResult { ExportType = "blocks", ExportTime = DateTime.UtcNow.ToString("O"), SuccessCount = successCount, FailureCount = failureCount };
    }

    /// <summary>
    /// Maps safety categories to their simplified (non-safety) folder equivalents
    /// when KeepFolderStructure is false.
    /// </summary>
    private static string GetSimplifiedSubDir(BlockCategory category) => category switch
    {
        BlockCategory.Ob => "Organization_Block",
        BlockCategory.Fb => "Function_Block",
        BlockCategory.Fc => "Function",
        BlockCategory.Db => "Data_Block",
        BlockCategory.InstanceDb => "Data_Block",
        BlockCategory.SafetyOb => "Organization_Block",
        BlockCategory.SafetyFb => "Function_Block",
        BlockCategory.SafetyFc => "Function",
        BlockCategory.SafetyDb => "Data_Block",
        _ => "other"
    };

    private ExportFormat ResolveFormatForBlock(PlcBlock block, BlockExportOptions options)
    {
        return block.ProgrammingLanguage switch
        {
            ProgrammingLanguage.DB => BlockFormatResolver.ResolveDbFormat(options.DbFormat),
            ProgrammingLanguage.STL => BlockFormatResolver.ResolveStlFormat(options.StlFormat),
            ProgrammingLanguage.SCL => BlockFormatResolver.ResolveSclFormat(options.SclFormat),
            ProgrammingLanguage.LAD => BlockFormatResolver.ResolveLadFormat(options.LadFormat),
            ProgrammingLanguage.F_LAD => ExportFormat.SimaticML,
            ProgrammingLanguage.F_FBD => ExportFormat.SimaticML,
            ProgrammingLanguage.F_STL => ExportFormat.SimaticML,
            ProgrammingLanguage.F_DB => ExportFormat.SimaticML,
            _ => ExportFormat.SimaticML
        };
    }

    private void ExportAsSimaticML(PlcBlock block, string outputDir)
    {
        var fileName = $"{FileNameSanitizer.Sanitize(block.Name)}.xml";
        var filePath = Path.Combine(outputDir, fileName);
        Log.Debug("Exporting block {Name} as SimaticML to {Path}", block.Name, filePath);
        block.Export(new FileInfo(filePath), SiemensExportOptions.WithDefaults);
    }

    private void ExportAsSimaticSD(PlcBlock block, string outputDir)
    {
        try
        {
            var dirInfo = new DirectoryInfo(outputDir);
            var fileName = FileNameSanitizer.Sanitize(block.Name);
            Log.Debug("Exporting block {Name} as SimaticSD to {Path}", block.Name, outputDir);
            block.ExportAsDocuments(dirInfo, fileName);
        }
        catch (EngineeringException ex)
        {
            Log.Warning(ex, "SimaticSD export failed for block {Name}. Falling back to SimaticML.", block.Name);
            ExportAsSimaticML(block, outputDir);
        }
    }

    private void ExportBlocksAsExternalSource(
        PlcSoftware plcSoftware,
        List<(PlcBlock Block, BlockCategory Category, string OutputDir)> blocks)
    {
        var externalSourceGroup = plcSoftware.ExternalSourceGroup;

        foreach (var (block, category, outputDir) in blocks)
        {
            var blockName = block.Name;

            try
            {
                if (block is not IGenerateSource generateSource)
                {
                    // Fallback: export as SimaticML if the block doesn't support IGenerateSource
                    Directory.CreateDirectory(outputDir);
                    ExportAsSimaticML(block, outputDir);
                    continue;
                }

                Directory.CreateDirectory(outputDir);

                // Determine the source file extension based on block type and programming language
                var sourceExtension = GetExternalSourceExtension(category, block);
                var sourceFileName = $"{FileNameSanitizer.Sanitize(blockName)}{sourceExtension}";
                var sourceFilePath = Path.Combine(outputDir, sourceFileName);

                Log.Debug("Generating external source for block {Name} to {Path}", blockName, sourceFilePath);

                externalSourceGroup.GenerateSource(
                    new[] { generateSource },
                    new FileInfo(sourceFilePath));
            }
            catch (EngineeringException ex)
            {
                Log.Warning(ex, "Failed to generate external source for block {Name}. Falling back to SimaticML.",
                    block.Name);
                Directory.CreateDirectory(outputDir);
                ExportAsSimaticML(block, outputDir);
            }
        }
    }

    /// <summary>
    /// Determines the ExternalSource file extension based on block category and programming language.
    /// </summary>
    private static string GetExternalSourceExtension(BlockCategory category, PlcBlock block)
    {
        var lang = block.ProgrammingLanguage;
        if (lang == ProgrammingLanguage.STL || lang == ProgrammingLanguage.F_STL)
            return ".awl";

        return category switch
        {
            BlockCategory.Db => ".db",
            BlockCategory.SafetyDb => ".db",
            BlockCategory.InstanceDb => ".db",
            _ => ".scl"
        };
    }

    private List<PlcBlock> CollectAllBlocks(PlcBlockGroup group)
    {
        var blocks = new List<PlcBlock>();
        CollectAllBlocks(group, blocks);
        return blocks;
    }

    private static void CollectAllBlocks(PlcBlockGroup group, List<PlcBlock> blocks)
    {
        foreach (PlcBlock block in group.Blocks)
            blocks.Add(block);

        foreach (PlcBlockGroup subGroup in group.Groups)
            CollectAllBlocks(subGroup, blocks);
    }
}