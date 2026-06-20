using System.IO;
using System.Linq;

namespace TiaExporter.Openness.Helpers;

/// <summary>
/// Sanitizes TIA Portal object names for use as file system file/directory names.
/// Replaces invalid characters with underscores.
/// </summary>
internal static class FileNameSanitizer
{
    /// <summary>
    /// Replaces characters that are invalid in file/directory names with underscores.
    /// </summary>
    public static string Sanitize(string name)
    {
        if (string.IsNullOrEmpty(name))
            return "unnamed";

        var invalidChars = Path.GetInvalidFileNameChars();
        var result = new string(name.Select(c => invalidChars.Contains(c) ? '_' : c).ToArray());

        // Also trim leading/trailing spaces and dots (problematic on Windows)
        result = result.Trim().Trim('.');

        return string.IsNullOrEmpty(result) ? "unnamed" : result;
    }
}