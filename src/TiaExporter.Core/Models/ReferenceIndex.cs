namespace TiaExporter.Core.Models;

/// <summary>
/// Written next to a PLC's references/ folder as references-index.json.
/// Records the state of every block, UDT and tag table when the cross references
/// were exported, so a later export with --previous-export can re-query only
/// the blocks and UDTs whose references may have changed.
/// </summary>
public sealed class ReferenceIndex
{
    public const int CurrentVersion = 1;

    /// <summary>File name of the index, in the PLC folder next to references/.</summary>
    public const string FileName = "references-index.json";

    public int Version { get; set; } = CurrentVersion;
    public string PlcName { get; set; } = string.Empty;
    public string ExportTime { get; set; } = string.Empty;

    /// <summary>Every block, UDT and tag table of the PLC with its fingerprint.</summary>
    public List<TrackedObject> Objects { get; set; } = new();

    /// <summary>Every block and UDT that was cross-referenced, and the file written for it.</summary>
    public List<ReferenceIndexEntry> Callees { get; set; } = new();
}

/// <summary>Object kinds recorded in a <see cref="ReferenceIndex"/>.</summary>
public static class TrackedObjectKind
{
    public const string Block = "block";
    public const string Type = "type";
    public const string TagTable = "tagtable";
}

/// <summary>
/// A block, UDT or tag table and a fingerprint of its state (modified date, folder, number).
/// A different fingerprint means the object changed.
/// </summary>
public sealed class TrackedObject
{
    public string Kind { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    /// <summary>Null when the state could not be read; such an object always counts as changed.</summary>
    public string? Fingerprint { get; set; }

    public TrackedObject() { }

    public TrackedObject(string kind, string name, string? fingerprint)
    {
        Kind = kind;
        Name = name;
        Fingerprint = fingerprint;
    }
}

/// <summary>A cross-referenced block or UDT and the outcome of its export.</summary>
public sealed class ReferenceIndexEntry
{
    public string Kind { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    /// <summary>File name inside references/, or null when the object had no references.</summary>
    public string? File { get; set; }

    /// <summary>True when the cross reference query failed; the object is queried again next time.</summary>
    public bool Failed { get; set; }
}
