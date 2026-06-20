using System;

namespace TiaExporter.Core.Exceptions;

public sealed class ExportException : Exception
{
    public int ExitCode { get; }

    public ExportException(int exitCode, string message)
        : base(message)
    {
        ExitCode = exitCode;
    }

    public ExportException(int exitCode, string message, Exception innerException)
        : base(message, innerException)
    {
        ExitCode = exitCode;
    }
}