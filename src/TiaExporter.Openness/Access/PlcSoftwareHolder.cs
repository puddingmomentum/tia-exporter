namespace TiaExporter.Openness.Access;

/// <summary>
/// Holds the current Siemens.Engineering.SW.PlcSoftware reference
/// for the executing export. Set by ProjectExporter before invoking
/// sub-exporters, cast to strong type inside Openness code.
/// Uses object type so Core layer doesn't need Siemens references.
/// </summary>
public sealed class PlcSoftwareHolder
{
    public object? PlcSoftware { get; set; }
}