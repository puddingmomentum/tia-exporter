using TiaExporter.Core.Models;

namespace TiaExporter.Core.Interfaces;

public interface ITagTableExporter
{
    ExportResult Export(PlcContext plc, TagTableExportOptions options);
}