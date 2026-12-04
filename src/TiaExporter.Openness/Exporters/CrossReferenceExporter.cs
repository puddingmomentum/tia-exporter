using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Serilog;
using Siemens.Engineering;
using Siemens.Engineering.CrossReference;
using Siemens.Engineering.SW;
using Siemens.Engineering.SW.Blocks;
using Siemens.Engineering.SW.Types;
using TiaExporter.Core.Helpers;
using TiaExporter.Core.Interfaces;
using TiaExporter.Core.Models;
using TiaExporter.Openness.Access;
using TiaExporter.Openness.Helpers;

namespace TiaExporter.Openness.Exporters;

/// <summary>
/// Exports PLC cross-reference information as individual JSON files.
/// For each queried block/UDT (callee), a separate JSON file is written containing
/// all ReferenceObjects that reference it, filtered by:
///   1. ReferenceObject.UnderlyingObject != null (user-defined objects only)
///   2. At least one Location has ReferenceType matching IsUse()
/// Per TIA Portal Openness API, CrossReferenceService must be obtained per-block/UDT.
/// All Openness API access is single-threaded as required by the COM-based API.
/// </summary>
public sealed class CrossReferenceExporter : ICrossReferenceExporter
{
    private readonly PlcSoftwareHolder _plcHolder;

    public CrossReferenceExporter(PlcSoftwareHolder plcHolder)
    {
        _plcHolder = plcHolder ?? throw new ArgumentNullException(nameof(plcHolder));
    }

    /// <summary>
    /// Items that take at least this long to cross-reference are logged at Information level.
    /// </summary>
    private static readonly TimeSpan SlowItemThreshold = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Number of slowest items listed at the end of each PLC's cross reference export.
    /// </summary>
    private const int SlowestItemCount = 5;

    public ExportResult Export(PlcContext plc, string outputDirectory, NameFilter? skipFilter = null)
    {
        if (_plcHolder.PlcSoftware == null)
            throw new InvalidOperationException("No PlcSoftware available.");

        var plcSoftware = (PlcSoftware)_plcHolder.PlcSoftware;

        Log.Information("Exporting cross references for PLC {Name}", plc.PlcName);
        Directory.CreateDirectory(outputDirectory);

        // 1. Collect all blocks and UDTs upfront (sequential — COM objects must be accessed single-threaded)
        var blocks = CollectAllBlocks(plcSoftware.BlockGroup);
        var types = CollectAllTypes(plcSoftware.TypeGroup);

        Log.Information("Collecting {BlockCount} blocks and {TypeCount} UDTs for cross reference",
            blocks.Count, types.Count);

        // Leave out blocks/UDTs matching --reference-skip
        if (skipFilter != null)
        {
            var skippedBlocks = blocks.RemoveAll(b => skipFilter.IsMatch(SafeGetString(() => b.Name)));
            var skippedTypes = types.RemoveAll(t => skipFilter.IsMatch(SafeGetString(() => t.Name)));
            Log.Information("Cross references skipped for PLC {Name}: {BlockCount} blocks and {TypeCount} UDTs match '{Pattern}'",
                plc.PlcName, skippedBlocks, skippedTypes, skipFilter.Pattern);
        }

        // 2. Query cross references from each block/UDT and write individual JSON files
        var items = blocks
            .Select(b => (Name: SafeGetString(() => b.Name), Kind: "block", Process: (Func<bool>)(() => ProcessAndWriteBlock(b, outputDirectory))))
            .Concat(types
                .Select(t => (Name: SafeGetString(() => t.Name), Kind: "type", Process: (Func<bool>)(() => ProcessAndWriteType(t, outputDirectory)))))
            .ToList();

        var totalItems = items.Count;
        var processedCount = 0;
        var successCount = 0;
        var failureCount = 0;
        var durations = new List<(string Name, TimeSpan Duration)>();

        foreach (var item in items)
        {
            processedCount++;
            var pct = processedCount * 100 / totalItems;
            var lastPct = (processedCount - 1) * 100 / totalItems;
            if (pct / 10 > lastPct / 10)
                Log.Information("Cross reference for PLC {Name}: {Pct}% ({Current}/{Total})",
                    plc.PlcName, pct, processedCount, totalItems);

            var name = item.Name ?? "<unknown>";
            var sw = Stopwatch.StartNew();
            try
            {
                if (item.Process())
                    successCount++;
            }
            catch (Exception ex)
            {
                failureCount++;
                Log.Debug(ex, "Failed to process cross references for {Kind} {Name}. Skipping.", item.Kind, name);
            }
            sw.Stop();

            durations.Add((name, sw.Elapsed));
            if (sw.Elapsed >= SlowItemThreshold)
                Log.Information("Cross reference for {Kind} {Name} took {Seconds:F1} s", item.Kind, name, sw.Elapsed.TotalSeconds);
            else
                Log.Debug("Cross reference for {Kind} {Name} took {Seconds:F1} s", item.Kind, name, sw.Elapsed.TotalSeconds);
        }

        if (durations.Count > 0)
        {
            var slowest = durations
                .OrderByDescending(d => d.Duration)
                .Take(SlowestItemCount)
                .Select(d => $"{d.Name} ({d.Duration.TotalSeconds:F1} s)");
            Log.Information("Slowest cross references for PLC {Name}: {Slowest}",
                plc.PlcName, string.Join(", ", slowest));
        }

        Log.Information("Cross reference export completed for PLC {Name}: {Written} callees written",
            plc.PlcName, successCount);
        return new ExportResult { ExportType = "references", ExportTime = DateTime.UtcNow.ToString("O"), SuccessCount = successCount, FailureCount = failureCount };
    }

    // --- Collect blocks/UDTs (sequential — COM objects must be single-threaded) ---

    private static List<PlcBlock> CollectAllBlocks(PlcBlockGroup group)
    {
        var blocks = new List<PlcBlock>();
        CollectAllBlocks(group, blocks);
        return blocks;
    }

    private static void CollectAllBlocks(PlcBlockGroup group, List<PlcBlock> blocks)
    {
        foreach (PlcBlock block in group.Blocks)
        {
            if (ShouldBlockReference(block))
            {
                blocks.Add(block);
            }
        }

        foreach (PlcBlockGroup subGroup in group.Groups)
            CollectAllBlocks(subGroup, blocks);
    }

    private static bool ShouldBlockReference(PlcBlock block)
    {
        if (block.ProgrammingLanguage != ProgrammingLanguage.DB) return true;
        if (block is GlobalDB) return true;
        if (block is InstanceDB)
        {
            try
            {
                if (block.GetAttribute("InstanceOfType").ToString() == "FB")
                {
                    return false;
                }
                return true;
            }
            catch (System.Exception)
            {
                return true;
            }
        }
        return false;
    }

    private static List<PlcType> CollectAllTypes(PlcTypeGroup group)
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

    // --- Cross reference processing: per-block/UDT write ---

    /// <summary>
    /// Queries cross references for a block and writes the result to an individual JSON file.
    /// Returns true if a file was written, false if skipped.
    /// </summary>
    private bool ProcessAndWriteBlock(PlcBlock block, string outputDirectory)
    {
        string? blockName;
        try { blockName = block.Name; }
        catch (Exception) { return false; }

        CrossReferenceService? svc;
        try { svc = block.GetService<CrossReferenceService>(); }
        catch (EngineeringException) { return false; }
        if (svc == null) return false;

        CrossReferenceResult result;
        try { result = svc.GetCrossReferences(CrossReferenceFilter.AllObjects); }
        catch (EngineeringException ex)
        {
            Log.Debug(ex, "Failed to get cross references for block {Name}", blockName);
            return false;
        }

        // Early exit: no sources means no references
        if (result.Sources == null || !result.Sources.Any())
            return false;

        return ProcessResultAndWrite(result, blockName, outputDirectory);
    }

    /// <summary>
    /// Queries cross references for a UDT and writes the result to an individual JSON file.
    /// Returns true if a file was written, false if skipped.
    /// </summary>
    private bool ProcessAndWriteType(PlcType plcType, string outputDirectory)
    {
        string? typeName;
        try { typeName = plcType.Name; }
        catch (Exception) { return false; }

        CrossReferenceService? svc;
        try { svc = plcType.GetService<CrossReferenceService>(); }
        catch (EngineeringException) { return false; }
        if (svc == null) return false;

        CrossReferenceResult result;
        try { result = svc.GetCrossReferences(CrossReferenceFilter.AllObjects); }
        catch (EngineeringException ex)
        {
            Log.Debug(ex, "Failed to get cross references for type {Name}", typeName);
            return false;
        }

        // Early exit: no sources means no references
        if (result.Sources == null || !result.Sources.Any())
            return false;

        return ProcessResultAndWrite(result, typeName, outputDirectory);
    }

    /// <summary>
    /// Processes a CrossReferenceResult and writes it to a JSON file if it contains references.
    /// Returns true if a file was written, false otherwise.
    /// </summary>
    private bool ProcessResultAndWrite(CrossReferenceResult result, string name, string outputDirectory)
    {
        // Collect SourceObject properties from the first source (the callee itself)
        string? address = null;
        string? device = null;
        string? path = null;
        string? typeName = null;

        try
        {
            var firstSource = result.Sources.FirstOrDefault();
            if (firstSource != null)
            {
                address = SafeGetString(() => firstSource.Address);
                device = SafeGetString(() => firstSource.Device);
                path = SafeGetString(() => firstSource.Path);
                typeName = SafeGetString(() => firstSource.TypeName);
            }
        }
        catch (Exception) { }

        // Collect all reference objects (sequential — COM objects)
        var references = new List<ReferenceObjectInfo>();
        foreach (SourceObject source in result.Sources)
            ProcessSource(source, references);

        if (references.Count == 0)
            return false;

        // Deduplicate references by Name, merging ReferenceTypes
        var deduplicated = references
            .GroupBy(r => r.Name ?? string.Empty)
            .Select(g =>
            {
                var first = g.First();
                first.ReferenceTypes = g
                    .SelectMany(r => r.ReferenceTypes)
                    .Distinct()
                    .OrderBy(t => t)
                    .ToList();
                return first;
            })
            .ToList();

        var callRef = new CallReference
        {
            Name = name,
            Address = address,
            Device = device,
            Path = path,
            TypeName = typeName,
            References = deduplicated
        };

        var json = JsonConvert.SerializeObject(callRef, Formatting.Indented, new JsonSerializerSettings
        {
            NullValueHandling = NullValueHandling.Include
        });

        var filePath = Path.Combine(outputDirectory, $"{FileNameSanitizer.Sanitize(name)}.json");

        Log.Debug("Generating reference for {Name} to {Path}", name, filePath);

        File.WriteAllText(filePath, json);
        return true;
    }

    /// <summary>
    /// Recursively traverses SourceObject tree (sequential — COM objects).
    /// For each SourceObject, examines its References (ReferenceObjects).
    /// A ReferenceObject is included only if:
    ///   1. UnderlyingObject != null (user-defined object, not Siemens internal)
    ///   2. At least one of its Locations has a ReferenceType matching IsUse()
    /// </summary>
    private void ProcessSource(SourceObject source, List<ReferenceObjectInfo> references)
    {
        // Process References of this SourceObject
        try
        {
            foreach (ReferenceObject reference in source.References)
            {
                try
                {
                    // Filter 1: UnderlyingObject must be non-null (user-defined)
                    var underlying = GetUnderlyingObject(reference);
                    if (underlying == null)
                        continue;

                    // Collect IsUse ReferenceType strings from locations
                    var useRefTypes = CollectUseReferenceTypes(reference);
                    if (useRefTypes.Count == 0)
                        continue;

                    references.Add(new ReferenceObjectInfo
                    {
                        Name = SafeGetString(() => reference.Name),
                        Address = SafeGetString(() => reference.Address),
                        TypeName = SafeGetString(() => reference.TypeName),
                        Device = SafeGetString(() => reference.Device),
                        Path = SafeGetString(() => reference.Path),
                        UnderlyingType = GetTypeName(underlying),
                        ReferenceTypes = useRefTypes
                    });
                }
                catch (Exception ex)
                {
                    Log.Debug(ex, "Failed to process a reference object. Skipping.");
                }
            }
        }
        catch (Exception) { }

        // Recurse into children
        try
        {
            foreach (SourceObject child in source.Children)
                ProcessSource(child, references);
        }
        catch (Exception) { }
    }

    /// <summary>
    /// Collects distinct ReferenceType strings from a ReferenceObject's Locations
    /// where the ReferenceType matches IsUse().
    /// </summary>
    private static List<string> CollectUseReferenceTypes(ReferenceObject reference)
    {
        var refTypes = new HashSet<string>();
        try
        {
            foreach (Location location in reference.Locations)
            {
                try
                {
                    ReferenceType? refType = null;
                    try { refType = location.ReferenceType; }
                    catch (Exception) { }

                    if (refType.HasValue && IsUse(refType.Value))
                        refTypes.Add(refType.Value.ToString());
                }
                catch (Exception) { }
            }
        }
        catch (Exception) { }

        return refTypes.ToList();
    }

    // --- Filter predicates ---

    /// <summary>
    /// IsUse: the queried object "uses" (references) something.
    /// These ReferenceType values indicate that the ReferenceObject is actively
    /// referencing/using the SourceObject (callee).
    /// </summary>
    private static bool IsUse(ReferenceType t)
    {
        return t switch
        {
            ReferenceType.Uses => true,
            ReferenceType.InstanceType => true,
            ReferenceType.Assigns => true,
            ReferenceType.MemberGroup => true,
            ReferenceType.Defines => true,
            ReferenceType.Scope => true,
            _ => false
        };
    }

    // --- Safe property accessors ---

    /// <summary>
    /// Safely reads UnderlyingObject from a ReferenceObject, treating exceptions as null.
    /// </summary>
    private static object? GetUnderlyingObject(ReferenceObject reference)
    {
        try { return reference.UnderlyingObject; }
        catch (Exception) { return null; }
    }

    /// <summary>
    /// Extracts a short type name from an UnderlyingObject (e.g. "DataBlock" → "DB").
    /// Returns null if underlying is null (should not happen if called after null check).
    /// </summary>
    private static string? GetTypeName(object? underlying)
    {
        if (underlying == null) return null;
        return underlying switch
        {
            OB => "OB",
            FB => "FB",
            FC => "FC",
            DataBlock => "DB",
            PlcType => "UDT",
            var obj => obj.GetType().Name
        };
    }

    /// <summary>
    /// Safely reads a string property that may throw on disposed/internal objects.
    /// Returns null instead of empty string when the property is inaccessible.
    /// </summary>
    private static string? SafeGetString(Func<string?> getter)
    {
        try { return getter(); }
        catch (Exception) { return null; }
    }
}