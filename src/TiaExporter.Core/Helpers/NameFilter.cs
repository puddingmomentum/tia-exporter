using System.Text.RegularExpressions;

namespace TiaExporter.Core.Helpers;

/// <summary>
/// Case-insensitive regex filter on object names, e.g. for --reference-skip.
/// </summary>
public sealed class NameFilter
{
    private readonly Regex _regex;

    public string Pattern { get; }

    public NameFilter(string pattern)
    {
        Pattern = pattern ?? throw new ArgumentNullException(nameof(pattern));
        _regex = new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    /// <summary>
    /// Returns a filter for the pattern, or null when the pattern is null or empty.
    /// </summary>
    public static NameFilter? Create(string? pattern)
    {
        return string.IsNullOrEmpty(pattern) ? null : new NameFilter(pattern!);
    }

    /// <summary>
    /// Checks that the pattern is a valid regex. A null or empty pattern is valid (no filter).
    /// </summary>
    public static bool TryValidate(string? pattern, out string? error)
    {
        error = null;
        if (string.IsNullOrEmpty(pattern))
            return true;

        try
        {
            _ = new Regex(pattern!);
            return true;
        }
        catch (ArgumentException ex)
        {
            error = ex.Message;
            return false;
        }
    }

    /// <summary>
    /// True when the name matches the pattern. A null name never matches.
    /// </summary>
    public bool IsMatch(string? name)
    {
        return name != null && _regex.IsMatch(name);
    }
}
