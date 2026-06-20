using TiaExporter.Core.Exceptions;
using Xunit;

namespace TiaExporter.Tests.Core;

public class ExportExceptionTests
{
    [Fact]
    public void Constructor_SetsExitCode()
    {
        var ex = new ExportException(6, "Export failed");

        Assert.Equal(6, ex.ExitCode);
        Assert.Equal("Export failed", ex.Message);
    }

    [Fact]
    public void Constructor_WithInnerException_PreservesInner()
    {
        var inner = new InvalidOperationException("Inner error");
        var ex = new ExportException(8, "Unexpected", inner);

        Assert.Equal(8, ex.ExitCode);
        Assert.Same(inner, ex.InnerException);
    }
}