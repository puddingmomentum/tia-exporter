using Newtonsoft.Json;
using TiaExporter.Core.Enums;
using TiaExporter.Core.Models;
using Xunit;

namespace TiaExporter.Tests.Core.Models;

public class WorkerInputOutputTests
{
    [Fact]
    public void WorkerInput_SerializesAndDeserializes()
    {
        var input = new WorkerInput
        {
            ProjectPath = @"D:\Test.ap20",
            OutputDirectory = @"D:\Output",
            Options = new ExportOptions
            {
                InputDirectory = @"D:\Projects",
                OutputDirectory = @"D:\Output",
                PortalMode = PortalMode.WithoutUserInterface,
                MaxWorkers = 4
            }
        };

        var json = JsonConvert.SerializeObject(input);
        var deserialized = JsonConvert.DeserializeObject<WorkerInput>(json);

        Assert.NotNull(deserialized);
        Assert.Equal(input.ProjectPath, deserialized!.ProjectPath);
        Assert.Equal(input.OutputDirectory, deserialized.OutputDirectory);
        Assert.Equal(input.Options.MaxWorkers, deserialized.Options.MaxWorkers);
    }

    [Fact]
    public void WorkerOutput_SerializesAndDeserializes()
    {
        var output = new WorkerOutput
        {
            Success = true,
            DurationMs = 12345,
            Warnings = ["Warning 1", "Warning 2"],
            ErrorMessage = null
        };

        var json = JsonConvert.SerializeObject(output);
        var deserialized = JsonConvert.DeserializeObject<WorkerOutput>(json);

        Assert.NotNull(deserialized);
        Assert.True(deserialized!.Success);
        Assert.Equal(12345, deserialized.DurationMs);
        Assert.Equal(2, deserialized.Warnings.Count);
        Assert.Null(deserialized.ErrorMessage);
    }
}