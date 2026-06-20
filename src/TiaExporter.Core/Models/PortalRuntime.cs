using System.Reflection;
using TiaExporter.Core.Enums;

namespace TiaExporter.Core.Models;

public sealed class PortalRuntime
{
    public TiaVersion Version { get; }
    public string InstallPath { get; }
    public Assembly SiemensEngineeringAssembly { get; }

    public PortalRuntime(TiaVersion version, string installPath, Assembly siemensEngineeringAssembly)
    {
        Version = version;
        InstallPath = installPath ?? throw new ArgumentNullException(nameof(installPath));
        SiemensEngineeringAssembly = siemensEngineeringAssembly ?? throw new ArgumentNullException(nameof(siemensEngineeringAssembly));
    }
}