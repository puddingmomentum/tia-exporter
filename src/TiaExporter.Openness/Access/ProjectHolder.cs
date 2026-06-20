namespace TiaExporter.Openness.Access;

/// <summary>
/// Holds the current Siemens.Engineering.Project reference
/// for the executing export. Used by HardwareExporter which needs
/// project-level access for CAX export.
/// Uses object type so Core layer doesn't need Siemens references.
/// </summary>
public sealed class ProjectHolder
{
    public object? Project { get; set; }
}