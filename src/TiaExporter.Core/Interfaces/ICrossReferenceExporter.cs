using TiaExporter.Core.Helpers;
using TiaExporter.Core.Models;

namespace TiaExporter.Core.Interfaces;

public interface ICrossReferenceExporter
{
    /// <summary>
    /// Exports cross references for every block and UDT of the PLC, and writes
    /// <see cref="ReferenceIndex.FileName"/> into <see cref="PlcContext.OutputDirectory"/>.
    /// Blocks and UDTs whose name matches <paramref name="skipFilter"/> are not cross-referenced.
    /// With <paramref name="previous"/>, only blocks and UDTs whose references may have changed
    /// are queried; the others are copied from the previous export.
    /// </summary>
    ExportResult Export(PlcContext plc, string outputDirectory, NameFilter? skipFilter = null, PreviousReferenceExport? previous = null);
}

/// <summary>Where a previous export of the same PLC keeps its cross references.</summary>
public sealed class PreviousReferenceExport
{
    /// <summary>The previous references/ folder.</summary>
    public string ReferenceDirectory { get; }

    /// <summary>The previous references-index.json.</summary>
    public string IndexPath { get; }

    public PreviousReferenceExport(string referenceDirectory, string indexPath)
    {
        ReferenceDirectory = referenceDirectory ?? throw new ArgumentNullException(nameof(referenceDirectory));
        IndexPath = indexPath ?? throw new ArgumentNullException(nameof(indexPath));
    }
}
