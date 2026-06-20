using System;
using System.Collections.Generic;
using Siemens.Engineering.HW;
using Siemens.Engineering.HW.Features;
using Siemens.Engineering.SW;

namespace TiaExporter.Openness.Access;

/// <summary>
/// Discovers PlcSoftware instances from a TIA Project.
///
/// Uses the standard Siemens Openness API pattern:
/// Iterate DeviceItems and use GetService&lt;SoftwareContainer&gt;()
/// to find PlcSoftware on CPU modules.
/// </summary>
internal sealed class PlcDiscoverer
{
    public IReadOnlyList<(string Name, PlcSoftware Software)> DiscoverPlcs(
        Siemens.Engineering.Project project)
    {
        var results = new List<(string Name, PlcSoftware Software)>();

        foreach (Device device in project.Devices)
        {
            var plc = FindPlcSoftware(device.DeviceItems);
            if (plc != null)
            {
                results.Add((plc.Name, plc));
            }
        }

        return results;
    }

    private PlcSoftware? FindPlcSoftware(DeviceItemComposition items)
    {
        foreach (DeviceItem item in items)
        {
            // Standard Siemens Openness pattern:
            // Use GetService<SoftwareContainer>() on DeviceItem to access
            // the SoftwareContainer feature. From there, get PlcSoftware.
            // This throws NotSupportedException if the feature is not available.
            try
            {
                var softwareContainer = item.GetService<SoftwareContainer>();
                if (softwareContainer != null && softwareContainer.Software != null)
                {
                    if (softwareContainer.Software is PlcSoftware plcSoftware)
                        return plcSoftware;
                }
            }
            catch
            {
                // GetService throws if the service type is not available for this device item
            }

            // Recurse into child device items
            var found = FindPlcSoftware(item.DeviceItems);
            if (found != null)
                return found;
        }

        return null;
    }
}