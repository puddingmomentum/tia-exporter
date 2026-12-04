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

    [Fact]
    public void Manifest_SerializesHmiExports()
    {
        var manifest = new Manifest
        {
            ProjectName = "TestProject",
            Hmis = ["HMI_1"],
            HmiExports =
            [
                new HmiExport
                {
                    HmiName = "HMI_1",
                    DeviceName = "HMI_RT_1",
                    Results =
                    [
                        new ExportResult { ExportType = "screens", SuccessCount = 12 },
                        new ExportResult { ExportType = "alarms", Note = "Not exportable through Openness" }
                    ]
                }
            ]
        };

        var json = JsonConvert.SerializeObject(manifest);
        var deserialized = JsonConvert.DeserializeObject<Manifest>(json);

        Assert.NotNull(deserialized);
        Assert.Single(deserialized!.HmiExports);
        Assert.Equal("HMI_RT_1", deserialized.HmiExports[0].DeviceName);
        Assert.Equal(12, deserialized.HmiExports[0].Results[0].SuccessCount);
        Assert.Equal("Not exportable through Openness", deserialized.HmiExports[0].Results[1].Note);
    }

    [Fact]
    public void ExportResult_OmitsNullNote()
    {
        var json = JsonConvert.SerializeObject(new ExportResult { ExportType = "blocks" });

        Assert.DoesNotContain("Note", json);
    }
}