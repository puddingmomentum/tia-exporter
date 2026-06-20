using TiaExporter.Core.Enums;
using TiaExporter.Core.Models;

namespace TiaExporter.Core.Interfaces;

public interface IPortalAssemblyLoader
{
    PortalRuntime Load(TiaVersion version);
}