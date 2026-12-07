using System.Linq;
using TiaExporter.Core.Helpers;
using TiaExporter.Core.Models;
using Xunit;

namespace TiaExporter.Tests.Core.Helpers;

public class IncrementalReferencePlannerTests
{
    private const string Block = TrackedObjectKind.Block;
    private const string Type = TrackedObjectKind.Type;
    private const string TagTable = TrackedObjectKind.TagTable;

    private static TrackedObject Obj(string kind, string name, string? fp = "v1") => new(kind, name, fp);

    private static ReferenceIndexEntry Entry(string kind, string name, string? file = null, bool failed = false) =>
        new() { Kind = kind, Name = name, File = file, Failed = failed };

    /// <summary>Main uses fcA and tag Start; fcA uses dbA; dbA uses udtA; fcB uses nothing.</summary>
    private static ReferenceIndex PreviousIndex() => new()
    {
        Objects =
        {
            Obj(Block, "Main"), Obj(Block, "fcA"), Obj(Block, "fcB"), Obj(Block, "dbA"),
            Obj(Type, "udtA"), Obj(TagTable, "Default tag table")
        },
        Callees =
        {
            Entry(Block, "Main", "Main.json"), Entry(Block, "fcA", "fcA.json"),
            Entry(Block, "fcB"), Entry(Block, "dbA", "dbA.json"), Entry(Type, "udtA")
        }
    };

    private static readonly Dictionary<string, string[]> PreviousFiles = new()
    {
        ["Main.json"] = new[] { "fcA", "Start" },
        ["fcA.json"] = new[] { "dbA" },
        ["dbA.json"] = new[] { "udtA" },
    };

    private static IReadOnlyCollection<string>? ReadFile(ReferenceIndexEntry e) =>
        PreviousFiles.TryGetValue(e.File!, out var names) ? names : null;

    private static List<TrackedObject> Current(params (string Kind, string Name, string Fp)[] overrides)
    {
        var list = PreviousIndex().Objects.Select(o => Obj(o.Kind, o.Name, o.Fingerprint)).ToList();
        foreach (var (kind, name, fp) in overrides)
        {
            list.RemoveAll(o => o.Kind == kind && o.Name == name);
            if (fp != "deleted") list.Add(Obj(kind, name, fp));
        }
        return list;
    }

    private static List<(string, string)> Callees(IEnumerable<TrackedObject> objects) =>
        objects.Where(o => o.Kind != TagTable).Select(o => (o.Kind, o.Name)).ToList();

    private static ReferencePlan Plan(List<TrackedObject> current, ReferenceIndex? previous = null) =>
        IncrementalReferencePlanner.Plan(current, Callees(current), previous ?? PreviousIndex(), ReadFile);

    private static string[] Queried(ReferencePlan plan) => plan.Query.OrderBy(k => k).ToArray();

    [Fact]
    public void NothingChanged_ReusesEverything()
    {
        var plan = Plan(Current());

        Assert.Empty(plan.Query);
        Assert.Equal(5, plan.Reuse.Count);
        Assert.Equal("Main.json", plan.Reuse["block:Main"].File);
        Assert.Null(plan.Reuse["block:fcB"].File);
    }

    [Fact]
    public void ChangedBlock_IsQueried_AndSoAreBlocksThatUseIt()
    {
        var plan = Plan(Current((Block, "fcA", "v2")));

        Assert.Equal(new[] { "block:fcA", "block:Main" }, Queried(plan));
    }

    [Fact]
    public void ChangedDb_RequeriesItsUsersOnly()
    {
        var plan = Plan(Current((Block, "dbA", "v2")));

        Assert.Equal(new[] { "block:dbA", "block:fcA" }, Queried(plan));
    }

    [Fact]
    public void DeletedObject_RequeriesItsUsers()
    {
        var plan = Plan(Current((Type, "udtA", "deleted")));

        Assert.Equal(new[] { "block:dbA" }, Queried(plan));
    }

    [Fact]
    public void NewBlock_IsQueried()
    {
        var plan = Plan(Current((Block, "fcNew", "v1")));

        Assert.Equal(new[] { "block:fcNew" }, Queried(plan));
        Assert.Equal("new", plan.Reasons["block:fcNew"]);
    }

    [Fact]
    public void ChangedTagTable_RequeriesBlocksThatUseTags()
    {
        var plan = Plan(Current((TagTable, "Default tag table", "v2")));

        Assert.Equal(new[] { "block:Main" }, Queried(plan));
        Assert.True(plan.TagTablesChanged);
    }

    [Fact]
    public void UnreadableFingerprint_CountsAsChanged()
    {
        var plan = Plan(Current((Block, "fcB", null!)));

        Assert.Equal(new[] { "block:fcB" }, Queried(plan));
    }

    [Fact]
    public void FailedBefore_IsQueriedAgain()
    {
        var previous = PreviousIndex();
        previous.Callees.Single(c => c.Name == "fcB").Failed = true;

        var plan = Plan(Current(), previous);

        Assert.Equal(new[] { "block:fcB" }, Queried(plan));
    }

    [Fact]
    public void MissingEarlierFile_IsQueriedAgain()
    {
        var previous = PreviousIndex();
        previous.Callees.Single(c => c.Name == "fcA").File = "gone.json";

        var plan = Plan(Current(), previous);

        Assert.Equal(new[] { "block:fcA" }, Queried(plan));
    }

    [Fact]
    public void SkippedBefore_IsQueriedNow()
    {
        var previous = PreviousIndex();
        previous.Callees.RemoveAll(c => c.Name == "dbA"); // matched --reference-skip last time

        var plan = Plan(Current(), previous);

        Assert.Equal(new[] { "block:dbA" }, Queried(plan));
    }

    [Fact]
    public void NamesAreCaseInsensitive()
    {
        var current = Current((Block, "fcA", "deleted"), (Block, "FCA", "v1"));

        var plan = Plan(current);

        Assert.Empty(plan.Query);
    }
}
