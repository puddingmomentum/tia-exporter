using TiaExporter.Core.Models;

namespace TiaExporter.Core.Interfaces;

public interface ITagTableExporter
{
    void Export(PlcContext plc, TagTableExportOptions options);
}