namespace TiaExporter.Core.Models;

/// <summary>
/// Represents a reference from a caller (ReferenceObject) to the block/UDT being queried.
/// Directly mirrors TIA Portal Openness ReferenceObject properties, with null for empty values.
/// References are deduplicated by Name; ReferenceTypes is the union of IsUse location types.
/// </summary>
public sealed class ReferenceObjectInfo
{
    public string? Name { get; set; }
    public string? Address { get; set; }
    public string? TypeName { get; set; }
    public string? Device { get; set; }
    public string? Path { get; set; }
    /// <summary>
    /// Short type derived from UnderlyingObject: OB, FB, FC, DB, UDT, etc.
    /// Null if UnderlyingObject is null (Siemens internal / member-level reference).
    /// </summary>
    public string? UnderlyingType { get; set; }
    /// <summary>
    /// Distinct ReferenceType strings from locations where IsUse() is true.
    /// E.g. ["Uses", "Assigns", "Defines"].
    /// </summary>
    public List<string> ReferenceTypes { get; set; } = new();
}