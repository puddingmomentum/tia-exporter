using Newtonsoft.Json;
using TiaExporter.Core.Models;
using Xunit;

namespace TiaExporter.Tests.Core.Models;

public class TagEntryTests
{
    [Fact]
    public void TagEntry_SerializesAndDeserializes()
    {
        var tag = new TagEntry
        {
            Name = "Motor1_Start",
            DataType = "Bool",
            Address = "%I0.0",
            Comment = "Motor 1 start command"
        };

        var json = JsonConvert.SerializeObject(tag);
        var deserialized = JsonConvert.DeserializeObject<TagEntry>(json);

        Assert.NotNull(deserialized);
        Assert.Equal("Motor1_Start", deserialized!.Name);
        Assert.Equal("Bool", deserialized.DataType);
        Assert.Equal("%I0.0", deserialized.Address);
        Assert.Equal("Motor 1 start command", deserialized.Comment);
    }
}