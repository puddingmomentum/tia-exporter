namespace TiaExporter.Core.Models;

/// <summary>
/// Groups all reference objects (callers) that reference a given block/UDT (callee).
/// CalleeName comes from the queried SourceObject; References are the
/// ReferenceObjects filtered by UnderlyingObject != null and IsUse().
/// </summary>
public sealed class CallReference
{
    public string Name { get; set; } = string.Empty;
    public string? Address { get; set; }
    public string? Device { get; set; }
    public string? Path { get; set; }
    public string? TypeName { get; set; }
    public List<ReferenceObjectInfo> References { get; set; } = new();
}