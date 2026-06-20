using System;
using Microsoft.VisualBasic.Devices;

namespace TiaExporter.App.Helpers;

public static class SystemInfo
{
    public static int GetLogicalCoreCount()
    {
        return Environment.ProcessorCount;
    }

    public static long GetAvailableMemoryBytes()
    {
        try
        {
            var computerInfo = new ComputerInfo();
            return (long)computerInfo.AvailablePhysicalMemory;
        }
        catch
        {
            // Fallback: assume 8GB
            return 8L * 1024 * 1024 * 1024;
        }
    }

    public static double GetAvailableMemoryGb()
    {
        return GetAvailableMemoryBytes() / (1024.0 * 1024.0 * 1024.0);
    }
}