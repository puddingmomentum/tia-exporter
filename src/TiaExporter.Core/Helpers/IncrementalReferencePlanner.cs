using TiaExporter.Core.Models;

namespace TiaExporter.Core.Helpers;

/// <summary>
/// Decides which blocks and UDTs need a fresh cross reference query and which can reuse
/// the file from a previous export.
///
/// A references/*.json file for X lists the objects X uses, with their name, address,
/// type and folder. It can go stale when:
///   - X itself changed or is new, or its earlier query failed;
///   - an object listed in X's earlier file changed, was renamed or was deleted
///     (its address, type or folder may differ now);
///   - a tag table changed and X's earlier file lists an object that is not a block or UDT
///     (tags and constants live in tag tables, which are tracked per table, not per tag).
/// Everything else reuses the earlier file. Changes outside blocks, UDTs and PLC tag tables
/// (HMI tags, technology objects) are not tracked.
/// </summary>
public static class IncrementalReferencePlanner
{
    public static ReferencePlan Plan(
        IReadOnlyCollection<TrackedObject> current,
        IReadOnlyCollection<(string Kind, string Name)> callees,
        ReferenceIndex previous,
        Func<ReferenceIndexEntry, IReadOnlyCollection<string>?> readPreviousReferenceNames)
    {
        if (current == null) throw new ArgumentNullException(nameof(current));
        if (callees == null) throw new ArgumentNullException(nameof(callees));
        if (previous == null) throw new ArgumentNullException(nameof(previous));
        if (readPreviousReferenceNames == null) throw new ArgumentNullException(nameof(readPreviousReferenceNames));

        var comparer = StringComparer.OrdinalIgnoreCase;

        var previousObjects = new Dictionary<string, TrackedObject>(comparer);
        foreach (var o in previous.Objects)
            previousObjects[Key(o.Kind, o.Name)] = o;

        var currentKeys = new HashSet<string>(current.Select(o => Key(o.Kind, o.Name)), comparer);

        // Names of blocks and UDTs that changed, are new, or no longer exist
        var changedNames = new HashSet<string>(comparer);
        var changedKeys = new HashSet<string>(comparer);
        var tagTablesChanged = false;

        foreach (var o in current)
        {
            var key = Key(o.Kind, o.Name);
            var unchanged = o.Fingerprint != null
                && previousObjects.TryGetValue(key, out var p)
                && p.Fingerprint == o.Fingerprint;
            if (unchanged) continue;

            changedKeys.Add(key);
            if (o.Kind == TrackedObjectKind.TagTable) tagTablesChanged = true;
            else changedNames.Add(o.Name);
        }

        foreach (var p in previous.Objects)
        {
            if (currentKeys.Contains(Key(p.Kind, p.Name))) continue;
            if (p.Kind == TrackedObjectKind.TagTable) tagTablesChanged = true;
            else changedNames.Add(p.Name);
        }

        // Every block/UDT name known now or before: other referenced names are tags, constants, HMI objects...
        var blockAndTypeNames = new HashSet<string>(
            current.Concat(previous.Objects)
                .Where(o => o.Kind != TrackedObjectKind.TagTable)
                .Select(o => o.Name),
            comparer);

        var previousCallees = new Dictionary<string, ReferenceIndexEntry>(comparer);
        foreach (var c in previous.Callees)
            previousCallees[Key(c.Kind, c.Name)] = c;

        var plan = new ReferencePlan { TagTablesChanged = tagTablesChanged, ChangedObjectCount = changedKeys.Count };

        foreach (var (kind, name) in callees)
        {
            var key = Key(kind, name);
            var reason = GetReason(key, name);
            if (reason == null)
                plan.Reuse[key] = previousCallees[key];
            else
            {
                plan.Query.Add(key);
                plan.Reasons[key] = reason;
            }
        }

        return plan;

        string? GetReason(string key, string name)
        {
            if (!previousCallees.TryGetValue(key, out var entry)) return "new";
            if (entry.Failed) return "failed before";
            if (changedKeys.Contains(key)) return "changed";
            if (entry.File == null) return null; // unchanged and had no references

            var names = readPreviousReferenceNames(entry);
            if (names == null) return "earlier file missing";

            foreach (var n in names)
            {
                if (changedNames.Contains(n)) return $"uses changed object {n}";
                if (tagTablesChanged && !blockAndTypeNames.Contains(n)) return $"uses tag {n}";
            }
            return null;
        }
    }

    public static string Key(string kind, string name) => kind + ":" + name;
}

public sealed class ReferencePlan
{
    /// <summary>Keys (kind:name) of the callees to query again.</summary>
    public HashSet<string> Query { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Why each callee in <see cref="Query"/> is queried again.</summary>
    public Dictionary<string, string> Reasons { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Callees whose earlier result is still valid, with their earlier index entry.</summary>
    public Dictionary<string, ReferenceIndexEntry> Reuse { get; } = new(StringComparer.OrdinalIgnoreCase);

    public bool TagTablesChanged { get; set; }

    /// <summary>Blocks, UDTs and tag tables that changed or are new.</summary>
    public int ChangedObjectCount { get; set; }
}
