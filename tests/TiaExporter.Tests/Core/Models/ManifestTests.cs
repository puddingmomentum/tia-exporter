using Newtonsoft.Json;
using TiaExporter.Core.Models;
using Xunit;

namespace TiaExporter.Tests.Core.Models;

public class ManifestTests
{
    [Fact]
    public void Manifest_SerializesAndDeserializes()
    {
        var manifest = new Manifest
        {
            ProjectName = "TestProject",
            TiaVersion = "V20",
            ExportTime = "2026-06-14T12:00:00Z",
            ExporterVersion = "1.0.0",
            Plcs = ["PLC_1516", "PLC_1215"]
        };

        var json = JsonConvert.SerializeObject(manifest);
        var deserialized = JsonConvert.DeserializeObject<Manifest>(json);

        Assert.NotNull(deserialized);
        Assert.Equal("TestProject", deserialized!.ProjectName);
        Assert.Equal("V20", deserialized.TiaVersion);
        Assert.Equal(2, deserialized.Plcs.Count);
    }
}