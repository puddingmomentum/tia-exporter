using TiaExporter.App.Scanning;
using TiaExporter.Core.Enums;
using TiaExporter.Core.Exceptions;
using Xunit;

namespace TiaExporter.Tests.App.Scanning;

public class ProjectScannerTests
{
    [Fact]
    public void Scan_NonExistentDirectory_ThrowsExportException()
    {
        var scanner = new ProjectScanner();

        var ex = Assert.Throws<ExportException>(() =>
            scanner.Scan(@"D:\NonExistent\Path", null));

        Assert.Equal(2, ex.ExitCode);
    }

    [Fact]
    public void Scan_EmptyDirectory_ReturnsEmptyList()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"TiaExportTest_{Guid.NewGuid()}");
        Directory.CreateDirectory(tempDir);

        try
        {
            var scanner = new ProjectScanner();
            var result = scanner.Scan(tempDir, null);

            Assert.Empty(result);
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void Scan_WithAp20File_ReturnsProjectInfo()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"TiaExportTest_{Guid.NewGuid()}");
        Directory.CreateDirectory(tempDir);

        try
        {
            // Create a fake .ap20 file
            var filePath = Path.Combine(tempDir, "MyProject.ap20");
            File.WriteAllText(filePath, "");

            var scanner = new ProjectScanner();
            var result = scanner.Scan(tempDir, null);

            Assert.Single(result);
            Assert.Equal(TiaVersion.V20, result[0].Version);
            Assert.Equal("MyProject", result[0].ProjectName);
            Assert.Equal(filePath, result[0].FilePath);
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void Scan_WithProjectFilter_FiltersProjects()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"TiaExportTest_{Guid.NewGuid()}");
        Directory.CreateDirectory(tempDir);

        try
        {
            File.WriteAllText(Path.Combine(tempDir, "Important.ap20"), "");
            File.WriteAllText(Path.Combine(tempDir, "Other.ap20"), "");

            var scanner = new ProjectScanner();
            var result = scanner.Scan(tempDir, "Important");

            Assert.Single(result);
            Assert.Equal("Important", result[0].ProjectName);
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void Scan_InvalidRegex_ThrowsExportException()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"TiaExportTest_{Guid.NewGuid()}");
        Directory.CreateDirectory(tempDir);

        try
        {
            File.WriteAllText(Path.Combine(tempDir, "Test.ap20"), "");

            var scanner = new ProjectScanner();

            var ex = Assert.Throws<ExportException>(() =>
                scanner.Scan(tempDir, "[invalid"));

            Assert.Equal(1, ex.ExitCode);
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Theory]
    [InlineData(".ap17", TiaVersion.V17)]
    [InlineData(".zap17", TiaVersion.V17)]
    [InlineData(".ap18", TiaVersion.V18)]
    [InlineData(".zap18", TiaVersion.V18)]
    [InlineData(".ap19", TiaVersion.V19)]
    [InlineData(".zap19", TiaVersion.V19)]
    [InlineData(".ap20", TiaVersion.V20)]
    [InlineData(".zap20", TiaVersion.V20)]
    public void Scan_DetectsCorrectVersion(string extension, TiaVersion expectedVersion)
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"TiaExportTest_{Guid.NewGuid()}");
        Directory.CreateDirectory(tempDir);

        try
        {
            var fileName = $"Project{extension}";
            File.WriteAllText(Path.Combine(tempDir, fileName), "");

            var scanner = new ProjectScanner();
            var result = scanner.Scan(tempDir, null);

            Assert.Single(result);
            Assert.Equal(expectedVersion, result[0].Version);
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void Scan_SearchesSubdirectoriesRecursively()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"TiaExportTest_{Guid.NewGuid()}");
        Directory.CreateDirectory(tempDir);

        try
        {
            // Create a .ap20 file in a nested subdirectory
            var subDir = Path.Combine(tempDir, "SubFolder", "DeepFolder");
            Directory.CreateDirectory(subDir);
            File.WriteAllText(Path.Combine(subDir, "DeepProject.ap20"), "");
            File.WriteAllText(Path.Combine(tempDir, "TopProject.ap20"), "");

            var scanner = new ProjectScanner();
            var result = scanner.Scan(tempDir, null);

            Assert.Equal(2, result.Count);
            Assert.Contains(result, r => r.ProjectName == "TopProject");
            Assert.Contains(result, r => r.ProjectName == "DeepProject");
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void Scan_DefaultFilterMatchesAll()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"TiaExportTest_{Guid.NewGuid()}");
        Directory.CreateDirectory(tempDir);

        try
        {
            File.WriteAllText(Path.Combine(tempDir, "ProjectA.ap20"), "");
            File.WriteAllText(Path.Combine(tempDir, "ProjectB.ap20"), "");

            var scanner = new ProjectScanner();
            // null filter = no filtering, all projects included
            var result = scanner.Scan(tempDir, null);

            Assert.Equal(2, result.Count);
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }
}