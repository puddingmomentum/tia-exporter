using System;
using System.IO;
using System.Reflection;
using Serilog;
using Siemens.Collaboration.Net;
using TiaExporter.Core;
using TiaExporter.Core.Enums;
using TiaExporter.Core.Exceptions;
using TiaExporter.Core.Interfaces;
using TiaExporter.Core.Models;

namespace TiaExporter.Loader;

/// <summary>
/// Loads the Siemens.Engineering.dll using the official Siemens TIA Portal Openness Resolver
/// NuGet package. The resolver handles automatic assembly resolution, while we discover
/// the installation path via registry scanning and explicitly load the assembly.
///
/// The resolver's Initialize method registers an AssemblyResolve handler so that when
/// Siemens.Engineering types are first accessed, the correct DLL is found and loaded.
/// We also explicitly load the DLL from the discovered path for direct access.
///
/// This implementation is thread-safe and ensures initialization happens only once.
/// </summary>
public sealed class PortalAssemblyLoader : IPortalAssemblyLoader
{
    private readonly PortalDiscovery _discovery;
    private static Assembly? _loadedAssembly;
    private static string? _installPath;
    private static TiaVersion? _loadedVersion;
    private static readonly object _lock = new();
    private static bool _initialized;

    public PortalAssemblyLoader(PortalDiscovery discovery)
    {
        _discovery = discovery ?? throw new ArgumentNullException(nameof(discovery));
    }

    public PortalRuntime Load(TiaVersion version)
    {
        var versionNumber = (int)version;

        lock (_lock)
        {
            if (_initialized && _loadedVersion == version)
            {
                Log.Debug("Siemens.Engineering.dll for TIA V{Version} already initialized", versionNumber);
                return new PortalRuntime(version, _installPath!, _loadedAssembly!);
            }

            if (_initialized && _loadedVersion != version)
            {
                // Different version requested after initialization — not supported
                throw new ExportException(ExitCodes.SiemensEngineeringLoadFailed,
                    $"Cannot load TIA Portal V{versionNumber}: V{(int)_loadedVersion!} is already loaded. " +
                    "Only one TIA Portal version can be loaded per application session.");
            }

            // 1. Initialize the Siemens resolver (registers AssemblyResolve handler)
            Log.Information("Initializing Siemens TIA Portal Openness Resolver for V{Version}", versionNumber);
            try
            {
                Api.Global.Openness().Initialize(tiaMajorVersion: versionNumber);
            }
            catch (Exception ex)
            {
                throw new ExportException(ExitCodes.SiemensEngineeringLoadFailed,
                    $"Failed to initialize Siemens TIA Portal Openness Resolver for V{versionNumber}: {ex.Message}", ex);
            }

            // 2. Discover installation path from registry
            _installPath = _discovery.DiscoverInstallPath(version);
            if (_installPath == null)
            {
                throw new ExportException(ExitCodes.PortalNotFound,
                    $"TIA Portal V{versionNumber} is not installed. " +
                    "Install TIA Portal to enable project export.");
            }
            Log.Information("Found TIA Portal V{Version} at {Path}", versionNumber, _installPath);

            // 3. Load the primary assembly — the resolver's AssemblyResolve handler
            //    takes care of Siemens dependency resolution automatically
            var dllPath = Path.Combine(_installPath, "PublicAPI", $"V{versionNumber}", "Siemens.Engineering.dll");
            if (!File.Exists(dllPath))
            {
                throw new ExportException(ExitCodes.SiemensEngineeringLoadFailed,
                    $"Siemens.Engineering.dll not found at {dllPath}. " +
                    "Verify the TIA Portal installation is complete.");
            }

            Log.Information("Loading Siemens.Engineering.dll from {Path}", dllPath);
            _loadedAssembly = Assembly.LoadFrom(dllPath);
            Log.Information("Loaded Siemens.Engineering.dll v{Version}", _loadedAssembly.GetName().Version);

            _initialized = true;
            _loadedVersion = version;

            return new PortalRuntime(version, _installPath, _loadedAssembly);
        }
    }
}