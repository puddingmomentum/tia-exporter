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
            manager.PrepareOutputDirectory(tempDir, ["ProjectA"], incrementalUpdate: false);

            Assert.True(Directory.Exists(tempDir));
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void PrepareOutputDirectory_DefaultDeletesOnlyMatchingProjectFolders()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"TiaExportTest_{Guid.NewGuid()}");
        Directory.CreateDirectory(tempDir);
        Directory.CreateDirectory(Path.Combine(tempDir, "ProjectA"));
        Directory.CreateDirectory(Path.Combine(tempDir, "OtherProject"));
        File.WriteAllText(Path.Combine(tempDir, "unrelated.txt"), "keep");

        try
        {
            var manager = new DirectoryManager();
            manager.PrepareOutputDirectory(tempDir, ["ProjectA"], incrementalUpdate: false);

            Assert.True(Directory.Exists(tempDir));
            Assert.False(Directory.Exists(Path.Combine(tempDir, "ProjectA")));
            Assert.True(Directory.Exists(Path.Combine(tempDir, "OtherProject")));
            Assert.True(File.Exists(Path.Combine(tempDir, "unrelated.txt")));
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void PrepareOutputDirectory_IncrementalUpdate_DoesNotDeleteAnything()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"TiaExportTest_{Guid.NewGuid()}");
        Directory.CreateDirectory(tempDir);
        Directory.CreateDirectory(Path.Combine(tempDir, "ProjectA"));
        Directory.CreateDirectory(Path.Combine(tempDir, "OtherProject"));
        File.WriteAllText(Path.Combine(tempDir, "existing.txt"), "keep");

        try
        {
            var manager = new DirectoryManager();
            manager.PrepareOutputDirectory(tempDir, ["ProjectA"], incrementalUpdate: true);

            Assert.True(Directory.Exists(tempDir));
            Assert.True(Directory.Exists(Path.Combine(tempDir, "ProjectA")));
            Assert.True(Directory.Exists(Path.Combine(tempDir, "OtherProject")));
            Assert.True(File.Exists(Path.Combine(tempDir, "existing.txt")));
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void PrepareOutputDirectory_EmptyProjectList_DoesNotDeleteAnything()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"TiaExportTest_{Guid.NewGuid()}");
        Directory.CreateDirectory(tempDir);
        Directory.CreateDirectory(Path.Combine(tempDir, "SomeProject"));

        try
        {
            var manager = new DirectoryManager();
            manager.PrepareOutputDirectory(tempDir, [], incrementalUpdate: false);

            Assert.True(Directory.Exists(tempDir));
            Assert.True(Directory.Exists(Path.Combine(tempDir, "SomeProject")));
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