using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Win32;
using Serilog;
using TiaExporter.Core.Enums;

namespace TiaExporter.Loader;

public sealed class PortalDiscovery
{
    private const string RegistryBasePath = @"SOFTWARE\Siemens\Automation\Openness";

    public string? DiscoverInstallPath(TiaVersion version)
    {
        var versionNumber = (int)version;
        var publicApiPath = $@"{RegistryBasePath}\{versionNumber}.0\PublicAPI";

        // Try 64-bit registry first
        var installPath = ScanRegistryPath(publicApiPath, versionNumber);
        if (installPath != null)
            return installPath;

        // Try WOW6432Node (32-bit registry on 64-bit OS)
        var wow64Path = publicApiPath.Replace(@"SOFTWARE\", @"SOFTWARE\Wow6432Node\");
        installPath = ScanRegistryPath(wow64Path, versionNumber);
        if (installPath != null)
            return installPath;

        // Fallback: check known installation path directly
        var knownPath = $@"C:\Program Files\Siemens\Automation\Portal V{versionNumber}";
        var dllPath = Path.Combine(knownPath, "PublicAPI", $"V{versionNumber}", "Siimens.Engineering.dll");
        if (File.Exists(dllPath))
        {
            Log.Information("Found TIA Portal V{Version} at known path {Path}", versionNumber, knownPath);
            return knownPath;
        }

        Log.Warning("TIA Portal V{Version} not found", versionNumber);
        return null;
    }

    private string? ScanRegistryPath(string registryPath, int versionNumber)
    {
        using var publicApiKey = Registry.LocalMachine.OpenSubKey(registryPath);
        if (publicApiKey == null)
            return null;

        // Look for subkeys like "20.0.0.0" under PublicAPI
        foreach (var subKeyName in publicApiKey.GetSubKeyNames())
        {
            using var subKey = publicApiKey.OpenSubKey(subKeyName);
            if (subKey == null) continue;

            var dllPath = subKey.GetValue("Siemens.Engineering") as string;
            if (!string.IsNullOrEmpty(dllPath) && File.Exists(dllPath))
            {
                // Derive install directory from DLL path
                // e.g. C:\Program Files\Siemens\Automation\Portal V20\PublicAPI\V20\Siemens.Engineering.dll
                // -> C:\Program Files\Siemens\Automation\Portal V20
                var installDir = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(dllPath)));
                if (installDir != null && Directory.Exists(installDir))
                {
                    Log.Information("Found TIA Portal V{Version} at {Path} (from registry)", versionNumber, installDir);
                    return installDir;
                }
            }
        }

        return null;
    }

    public IReadOnlyList<TiaVersion> DiscoverInstalledVersions()
    {
        var versions = new List<TiaVersion>();

        foreach (TiaVersion version in Enum.GetValues(typeof(TiaVersion)))
        {
            var installPath = DiscoverInstallPath(version);
            if (installPath != null)
            {
                versions.Add(version);
            }
        }

        if (versions.Count == 0)
        {
            Log.Warning("No TIA Portal installations found");
        }

        return versions;
    }
}