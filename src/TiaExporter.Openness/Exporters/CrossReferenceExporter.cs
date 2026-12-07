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
using Siemens.Engineering.SW.Tags;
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

    /// <summary>A progress line with the time left is logged at least this often.</summary>
    private static readonly TimeSpan ProgressInterval = TimeSpan.FromSeconds(30);

    public ExportResult Export(PlcContext plc, string outputDirectory, NameFilter? skipFilter = null, PreviousReferenceExport? previous = null)
    {
        if (_plcHolder.PlcSoftware == null)
            throw new InvalidOperationException("No PlcSoftware available.");

        var plcSoftware = (PlcSoftware)_plcHolder.PlcSoftware;

        Log.Information("Exporting cross references for PLC {Name}", plc.PlcName);
        Directory.CreateDirectory(outputDirectory);

        // 1. Collect all blocks and UDTs upfront (sequential — COM objects must be accessed single-threaded).
        //    Every block, UDT and tag table is also fingerprinted for incremental exports.
        var tracked = new List<TrackedObject>();
        var blocks = CollectAllBlocks(plcSoftware.BlockGroup, tracked);
        var types = CollectAllTypes(plcSoftware.TypeGroup, tracked);
        CollectTagTables(plcSoftware.TagTableGroup, "", tracked);

        Log.Information("Collecting {BlockCount} blocks and {TypeCount} UDTs for cross reference",
            blocks.Count, types.Count);

        // Leave out blocks/UDTs matching --reference-skip
        if (skipFilter != null)
        {
            var skippedBlocks = blocks.RemoveAll(b => skipFilter.IsMatch(b.Name));
            var skippedTypes = types.RemoveAll(t => skipFilter.IsMatch(t.Name));
            Log.Information("Cross references skipped for PLC {Name}: {BlockCount} blocks and {TypeCount} UDTs match '{Pattern}'",
                plc.PlcName, skippedBlocks, skippedTypes, skipFilter.Pattern);
        }

        var callees = blocks
            .Select(b => (Kind: TrackedObjectKind.Block, b.Name, Process: (Func<string?>)(() => ProcessAndWriteBlock(b.Block, b.Name, outputDirectory))))
            .Concat(types
                .Select(t => (Kind: TrackedObjectKind.Type, t.Name, Process: (Func<string?>)(() => ProcessAndWriteType(t.Type, t.Name, outputDirectory)))))
            .ToList();

        // 2. With a previous export, find the callees whose earlier file is still valid
        var plan = previous != null
            ? PlanIncremental(plc.PlcName, tracked, callees.Select(c => (c.Kind, c.Name)).ToList(), previous)
            : null;

        var index = new ReferenceIndex
        {
            PlcName = plc.PlcName,
            ExportTime = DateTime.UtcNow.ToString("O"),
            Objects = tracked
        };

        var copiedCount = 0;
        var successCount = 0;
        var failureCount = 0;

        var toQuery = new List<(string Kind, string Name, Func<string?> Process)>();
        foreach (var callee in callees)
        {
            var key = IncrementalReferencePlanner.Key(callee.Kind, callee.Name);
            if (plan != null && plan.Reuse.TryGetValue(key, out var earlier))
            {
                if (earlier.File != null)
                {
                    var source = Path.Combine(previous!.ReferenceDirectory, earlier.File);
                    var target = Path.Combine(outputDirectory, earlier.File);
                    if (!string.Equals(Path.GetFullPath(source), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase))
                        File.Copy(source, target, overwrite: true);
                    copiedCount++;
                    successCount++;
                }
                index.Callees.Add(new ReferenceIndexEntry { Kind = callee.Kind, Name = callee.Name, File = earlier.File });
                continue;
            }

            if (plan != null && plan.Reasons.TryGetValue(key, out var reason))
                Log.Debug("Cross reference for {Kind} {Name} is queried again: {Reason}", callee.Kind, callee.Name, reason);
            toQuery.Add(callee);
        }

        if (plan != null)
            Log.Information("Incremental cross references for PLC {Name}: {Query} of {Total} blocks/UDTs queried again, {Copied} files copied from the previous export",
                plc.PlcName, toQuery.Count, callees.Count, copiedCount);

        // 3. Query cross references from each remaining block/UDT and write individual JSON files
        var totalItems = toQuery.Count;
        var processedCount = 0;
        var durations = new List<(string Name, TimeSpan Duration)>();

        var total = Stopwatch.StartNew();
        var sinceProgress = Stopwatch.StartNew();

        foreach (var item in toQuery)
        {
            var name = item.Name;
            var entry = new ReferenceIndexEntry { Kind = item.Kind, Name = name };
            var sw = Stopwatch.StartNew();
            try
            {
                entry.File = item.Process();
                if (entry.File != null)
                    successCount++;
            }
            catch (Exception ex)
            {
                failureCount++;
                entry.Failed = true;
                Log.Debug(ex, "Failed to process cross references for {Kind} {Name}. Skipping.", item.Kind, name);
            }
            sw.Stop();
            index.Callees.Add(entry);

            durations.Add((name, sw.Elapsed));
            if (sw.Elapsed >= SlowItemThreshold)
                Log.Information("Cross reference for {Kind} {Name} took {Seconds:F1} s", item.Kind, name, sw.Elapsed.TotalSeconds);
            else
                Log.Debug("Cross reference for {Kind} {Name} took {Seconds:F1} s", item.Kind, name, sw.Elapsed.TotalSeconds);

            // Progress with time left: every 10 %, and at least every ProgressInterval
            processedCount++;
            var pct = processedCount * 100 / totalItems;
            var lastPct = (processedCount - 1) * 100 / totalItems;
            if (pct / 10 > lastPct / 10 || sinceProgress.Elapsed >= ProgressInterval)
            {
                var left = TimeLeftEstimator.Estimate(total.Elapsed, processedCount, totalItems);
                Log.Information("Cross reference for PLC {Name}: {Pct}% ({Current}/{Total}), {TimeLeft}",
                    plc.PlcName, pct, processedCount, totalItems,
                    processedCount == totalItems ? "done" : TimeLeftEstimator.Format(left));
                sinceProgress.Restart();
            }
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

        // 4. Record what was exported, for the next incremental export
        var indexPath = Path.Combine(plc.OutputDirectory, ReferenceIndex.FileName);
        try
        {
            File.WriteAllText(indexPath, JsonConvert.SerializeObject(index, Formatting.Indented));
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Could not write {Path}; the next incremental export of PLC {Name} will be a full one", indexPath, plc.PlcName);
        }

        Log.Information("Cross reference export completed for PLC {Name}: {Written} callees written",
            plc.PlcName, successCount);
        return new ExportResult
        {
            ExportType = "references",
            ExportTime = DateTime.UtcNow.ToString("O"),
            SuccessCount = successCount,
            FailureCount = failureCount,
            Note = plan != null ? $"incremental: {toQuery.Count} queried, {copiedCount} copied" : null
        };
    }

    /// <summary>
    /// Reads the previous index and plans which callees to query again.
    /// Returns null (full export) when there is no usable previous index.
    /// </summary>
    private static ReferencePlan? PlanIncremental(
        string plcName,
        List<TrackedObject> tracked,
        List<(string Kind, string Name)> callees,
        PreviousReferenceExport previous)
    {
        ReferenceIndex? earlier = null;
        try
        {
            if (File.Exists(previous.IndexPath))
                earlier = JsonConvert.DeserializeObject<ReferenceIndex>(File.ReadAllText(previous.IndexPath));
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Could not read {Path}", previous.IndexPath);
        }

        if (earlier == null || earlier.Version != ReferenceIndex.CurrentVersion || !Directory.Exists(previous.ReferenceDirectory))
        {
            Log.Information("No usable previous cross reference index for PLC {Name} at {Path}: exporting all cross references",
                plcName, previous.IndexPath);
            return null;
        }

        var plan = IncrementalReferencePlanner.Plan(tracked, callees, earlier, entry =>
        {
            try
            {
                var path = Path.Combine(previous.ReferenceDirectory, entry.File!);
                if (!File.Exists(path)) return null;
                var callRef = JsonConvert.DeserializeObject<CallReference>(File.ReadAllText(path));
                return callRef?.References.Select(r => r.Name).Where(n => n != null).Select(n => n!).ToList();
            }
            catch (Exception)
            {
                return null;
            }
        });

        Log.Information("Previous export of PLC {Name} is from {Time}: {Changed} blocks, UDTs or tag tables changed since{TagNote}",
            plcName, earlier.ExportTime, plan.ChangedObjectCount, plan.TagTablesChanged ? " (tag tables included)" : "");
        return plan;
    }

    // --- Collect blocks/UDTs (sequential — COM objects must be single-threaded) ---

    private static List<(PlcBlock Block, string Name)> CollectAllBlocks(PlcBlockGroup group, List<TrackedObject> tracked)
    {
        var blocks = new List<(PlcBlock, string)>();
        CollectAllBlocks(group, "", blocks, tracked);
        return blocks;
    }

    private static void CollectAllBlocks(PlcBlockGroup group, string groupPath, List<(PlcBlock, string)> blocks, List<TrackedObject> tracked)
    {
        foreach (PlcBlock block in group.Blocks)
        {
            var name = SafeGetString(() => block.Name);
            if (name == null) continue;

            tracked.Add(new TrackedObject(TrackedObjectKind.Block, name,
                Fingerprint(() => block.ModifiedDate, groupPath, () => block.Number.ToString())));

            if (ShouldBlockReference(block))
                blocks.Add((block, name));
        }

        foreach (PlcBlockGroup subGroup in group.Groups)
            CollectAllBlocks(subGroup, groupPath + "/" + SafeGetString(() => subGroup.Name), blocks, tracked);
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

    private static List<(PlcType Type, string Name)> CollectAllTypes(PlcTypeGroup group, List<TrackedObject> tracked)
    {
        var types = new List<(PlcType, string)>();
        CollectAllTypes(group, "", types, tracked);
        return types;
    }

    private static void CollectAllTypes(PlcTypeGroup group, string groupPath, List<(PlcType, string)> types, List<TrackedObject> tracked)
    {
        foreach (PlcType plcType in group.Types)
        {
            var name = SafeGetString(() => plcType.Name);
            if (name == null) continue;

            tracked.Add(new TrackedObject(TrackedObjectKind.Type, name,
                Fingerprint(() => plcType.ModifiedDate, groupPath, () => "")));
            types.Add((plcType, name));
        }
        foreach (PlcTypeGroup subGroup in group.Groups)
            CollectAllTypes(subGroup, groupPath + "/" + SafeGetString(() => subGroup.Name), types, tracked);
    }

    /// <summary>Tag tables are only fingerprinted: tags are not cross-referenced, but blocks list the tags they use.</summary>
    private static void CollectTagTables(PlcTagTableGroup group, string groupPath, List<TrackedObject> tracked)
    {
        try
        {
            foreach (PlcTagTable table in group.TagTables)
            {
                var name = SafeGetString(() => table.Name);
                if (name == null) continue;
                tracked.Add(new TrackedObject(TrackedObjectKind.TagTable, name,
                    Fingerprint(() => table.ModifiedTimeStamp, groupPath, () => "")));
            }
            foreach (PlcTagTableUserGroup subGroup in group.Groups)
                CollectTagTables(subGroup, groupPath + "/" + SafeGetString(() => subGroup.Name), tracked);
        }
        catch (Exception ex)
        {
            Log.Debug(ex, "Could not read tag tables of group {Path}", groupPath);
        }
    }

    /// <summary>
    /// Modified date, folder and number of an object. Null when the modified date cannot be read,
    /// so the object always counts as changed.
    /// </summary>
    private static string? Fingerprint(Func<DateTime> modified, string groupPath, Func<string> number)
    {
        try
        {
            return $"{modified().ToUniversalTime():O}|{groupPath}|{number()}";
        }
        catch (Exception)
        {
            return null;
        }
    }

    // --- Cross reference processing: per-block/UDT write ---

    /// <summary>
    /// Queries cross references for a block and writes the result to an individual JSON file.
    /// Returns the file name written, or null when the block has no references.
    /// Throws when the query fails.
    /// </summary>
    private string? ProcessAndWriteBlock(PlcBlock block, string blockName, string outputDirectory)
    {
        var svc = block.GetService<CrossReferenceService>()
            ?? throw new InvalidOperationException($"No CrossReferenceService for block {blockName}");

        var result = svc.GetCrossReferences(CrossReferenceFilter.AllObjects);

        // Early exit: no sources means no references
        if (result.Sources == null || !result.Sources.Any())
            return null;

        return ProcessResultAndWrite(result, blockName, outputDirectory);
    }

    /// <summary>
    /// Queries cross references for a UDT and writes the result to an individual JSON file.
    /// Returns the file name written, or null when the UDT has no references.
    /// Throws when the query fails.
    /// </summary>
    private string? ProcessAndWriteType(PlcType plcType, string typeName, string outputDirectory)
    {
        var svc = plcType.GetService<CrossReferenceService>()
            ?? throw new InvalidOperationException($"No CrossReferenceService for type {typeName}");

        var result = svc.GetCrossReferences(CrossReferenceFilter.AllObjects);

        // Early exit: no sources means no references
        if (result.Sources == null || !result.Sources.Any())
            return null;

        return ProcessResultAndWrite(result, typeName, outputDirectory);
    }

    /// <summary>
    /// Processes a CrossReferenceResult and writes it to a JSON file if it contains references.
    /// Returns the file name written, or null when there were no references.
    /// </summary>
    private string? ProcessResultAndWrite(CrossReferenceResult result, string name, string outputDirectory)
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
            return null;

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

        var fileName = $"{FileNameSanitizer.Sanitize(name)}.json";
        var filePath = Path.Combine(outputDirectory, fileName);

        Log.Debug("Generating reference for {Name} to {Path}", name, filePath);

        File.WriteAllText(filePath, json);
        return fileName;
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