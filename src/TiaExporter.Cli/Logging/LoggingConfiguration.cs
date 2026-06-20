using Serilog;
using Serilog.Events;

namespace TiaExporter.Cli.Logging;

public static class LoggingConfiguration
{
    public static ILogger CreateDefaultLogger()
    {
        return new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss}] {Level:u3} {Message:lj}{NewLine}{Exception}")
            .CreateLogger();
    }

    public static ILogger CreateLogger(string? logFilePath, string? loglevel)
    {
        var config = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss}] {Level:u3} {Message:lj}{NewLine}{Exception}");

        if (!string.IsNullOrEmpty(logFilePath))
        {
            config = config.WriteTo.File(
                logFilePath!,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {Message:lj}{NewLine}{Exception}",
                rollingInterval: RollingInterval.Day);
        }
        if (!string.IsNullOrEmpty(loglevel))
        {
            switch (loglevel!.ToLowerInvariant())
            {
                case "debug":
                    config = config.MinimumLevel.Debug();
                    break;
                case "info":
                    config = config.MinimumLevel.Information();
                    break;
                case "warn":
                    config = config.MinimumLevel.Warning();
                    break;
                case "error":
                    config = config.MinimumLevel.Error();
                    break;
            }
        }
        return config.CreateLogger();
    }
}