using TiaExporter.App.Export;
using Xunit;

namespace TiaExporter.Tests.App.Export;

public class DirectoryManagerTests
{
    [Fact]
    public void PrepareOutputDirectory_CreatesNewDirectory()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"TiaExportTest_{Guid.NewGuid()}");

        try
        {
            var manager = new DirectoryManager();
            manager.PrepareOutputDirectory(tempDir);

            Assert.True(Directory.Exists(tempDir));
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void PrepareOutputDirectory_DeletesAndRecreatesExisting()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"TiaExportTest_{Guid.NewGuid()}");
        Directory.CreateDirectory(tempDir);
        File.WriteAllText(Path.Combine(tempDir, "oldfile.txt"), "old");

        try
        {
            var manager = new DirectoryManager();
            manager.PrepareOutputDirectory(tempDir);

            Assert.True(Directory.Exists(tempDir));
            Assert.False(File.Exists(Path.Combine(tempDir, "oldfile.txt")));
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void EnsureSubDirectory_CreatesSubDirectory()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"TiaExportTest_{Guid.NewGuid()}");
        Directory.CreateDirectory(tempDir);

        try
        {
            var manager = new DirectoryManager();
            var result = manager.EnsureSubDirectory(tempDir, "blocks");

            Assert.True(Directory.Exists(result));
            Assert.Equal(Path.Combine(tempDir, "blocks"), result);
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }
}