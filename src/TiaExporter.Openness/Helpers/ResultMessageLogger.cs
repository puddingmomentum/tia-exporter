using Serilog;
using Serilog.Events;
using Siemens.Engineering;
using Siemens.Engineering.Cax;
using Siemens.Engineering.Compiler;

namespace TiaExporter.Openness.Helpers;

/// <summary>
/// Logs the nested message trees of TIA Portal transfer results (CAx export)
/// and compiler results, each message at its own level.
///
/// TIA's final summary line (the last top-level message, or one that holds nested messages)
/// is logged at Information, even when TIA marks the summary as an error. Per-object
/// progress lines ("X is being exported", "The export is being processed") and nested
/// messages that only group other messages are logged at Debug. All other messages are
/// logged by their state: Error as Error, Warning as Warning, anything else as Debug.
///
/// Compiler messages carry the path of the objects above them, e.g.
/// "fcRunHours > Network 1: ...", leaving out levels without a path.
/// </summary>
internal static class ResultMessageLogger
{
    /// <summary>
    /// Logs every message of a CAx transfer result, recursively.
    /// </summary>
    public static void LogTransferResult(TransferResult result, string prefix)
    {
        var messages = result.Messages.Cast<TransferResultMessage>().ToList();
        for (int i = 0; i < messages.Count; i++)
            LogTransferMessage(messages[i], prefix, depth: 0, isLast: i == messages.Count - 1);
    }

    private static void LogTransferMessage(TransferResultMessage message, string prefix, int depth, bool isLast)
    {
        var children = message.Messages;
        var hasChildren = children != null && children.Count > 0;
        var level = LevelFor(StateLevel(message.State), depth, hasChildren, isLast);

        Log.Write(level, "{Prefix}: {Message}", prefix, message.Message);

        if (!hasChildren) return;
        foreach (TransferResultMessage child in children!)
            LogTransferMessage(child, prefix, depth + 1, isLast: false);
    }

    /// <summary>
    /// Logs every message of a compiler result, recursively.
    /// </summary>
    public static void LogCompilerResult(CompilerResult result, string prefix)
    {
        var messages = result.Messages.Cast<CompilerResultMessage>().ToList();
        for (int i = 0; i < messages.Count; i++)
            LogCompilerMessage(messages[i], prefix, parentPath: null, depth: 0, isLast: i == messages.Count - 1);
    }

    private static void LogCompilerMessage(CompilerResultMessage message, string prefix, string? parentPath, int depth, bool isLast)
    {
        var children = message.Messages;
        var hasChildren = children != null && children.Count > 0;
        var level = LevelFor(StateLevel(message.State), depth, hasChildren, isLast);

        var path = JoinPath(parentPath, message.Path);
        if (path == null)
            Log.Write(level, "{Prefix}: {Description}", prefix, message.Description);
        else
            Log.Write(level, "{Prefix}: {Path}: {Description}", prefix, path, message.Description);

        if (!hasChildren) return;
        foreach (CompilerResultMessage child in children!)
            LogCompilerMessage(child, prefix, path, depth + 1, isLast: false);
    }

    private static LogEventLevel LevelFor(LogEventLevel stateLevel, int depth, bool hasChildren, bool isLast)
    {
        if (depth == 0)
        {
            if (isLast || hasChildren) return LogEventLevel.Information;    // TIA's summary line
            return stateLevel;    // progress line: Debug unless TIA marks it as an error or warning
        }
        if (hasChildren) return LogEventLevel.Debug;    // groups the messages below it
        return stateLevel;
    }

    /// <summary>
    /// Appends a path level with " > ", skipping empty or missing levels.
    /// Returns null when neither part has a path.
    /// </summary>
    private static string? JoinPath(string? parentPath, string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return parentPath;
        if (parentPath == null) return path!.Trim();
        return parentPath + " > " + path!.Trim();
    }

    private static LogEventLevel StateLevel(TransferResultState state) => state switch
    {
        TransferResultState.Error => LogEventLevel.Error,
        TransferResultState.Warning => LogEventLevel.Warning,
        _ => LogEventLevel.Debug
    };

    private static LogEventLevel StateLevel(CompilerResultState state) => state switch
    {
        CompilerResultState.Error => LogEventLevel.Error,
        CompilerResultState.Warning => LogEventLevel.Warning,
        _ => LogEventLevel.Debug
    };
}
