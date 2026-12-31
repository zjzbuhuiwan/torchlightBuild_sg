using System.Text.Json.Nodes;
using Xunit;

namespace TorchlightBuild.Core.Tests;

public class TemplateRoundTripTests
{
    private static string Load(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name + ".json"));

    [Theory]
    [InlineData("A-冰锥术", "Ice_Lances", 112)]
    [InlineData("B-流焰炎蛇引", "Serpent_Beam", 108)]
    [InlineData("C-震撼大地", "Groundshaker", 111)]
    public void ImportAndSavePreserveBindingsAndTalents(string name, string skill, int spent)
    {
        string input = Load(name);
        var source = JsonNode.Parse(input)!;
        var state = new BuildState();
        var summary = BuildDataTransfer.ImportJson(state, input);
        Assert.DoesNotContain(summary.Warnings, w => w.Contains("天赋板"));
        for (int pass = 0; pass < 2; pass++)
        {
            Assert.Equal(skill, state.Skills.GetSkill(false, 0));
            Assert.Equal(spent, Enumerable.Range(1, 4).Sum(i => state.Talents.GetSlot(i)!.Spent));
            string json = BuildDataTransfer.Serialize(state);
            var saved = JsonNode.Parse(json)!;
            var extras = saved["tlfExtras"]!;
            var original = source["tlfExtras"]!;
            foreach (string field in new[] { "activationMedia", "talos" })
                Assert.True(JsonNode.DeepEquals(original["inputs"]![field], extras["inputs"]![field]));
            Assert.True(JsonNode.DeepEquals(original["ranks"], extras["ranks"]));
            var items = saved["equipment"]!["library"]!.AsArray();
            var oldItems = source["equipment"]!["library"]!.AsArray();
            Assert.Equal(oldItems.Count, items.Count);
            for (int i = 0; i < items.Count; i++)
            {
                string before = oldItems[i]!["key"]!.GetValue<string>();
                string after = items[i]!["key"]!.GetValue<string>();
                Assert.True(JsonNode.DeepEquals(original["inputs"]!["gearDetails"]![before],
                    extras["inputs"]!["gearDetails"]![after]));
                if (original["bindings"]![before] is null) continue;
                var binding = extras["bindings"]![after]!;
                Assert.True(JsonNode.DeepEquals(original["bindings"]![before], binding));
                Assert.True(JsonNode.DeepEquals(items[i]!["baseId"], binding[2]));
            }
            BuildDataTransfer.ImportJson(state, json);
        }
    }

    [Fact]
    public void MirrorPointsRequireInstalledPrism()
    {
        var state = new BuildState();
        BuildDataTransfer.ImportJson(state, Load("C-震撼大地"));
        var board = state.Talents.GetSlot(4)!;
        Assert.Equal(34, board.Spent);
        Assert.True(board.IsCoreSelected("c-24-0"));
        Assert.False(board.ValidateWithPrism(null));
        Assert.True(board.ValidateWithPrism(state.Prisms.ContextForBoard(4, board.Tree)));
        var snapshot = BuildDataTransfer.Capture(state);
        Assert.NotNull(snapshot.Prisms!.Single(p => p.IsInverse).MirrorEffectPct);
        snapshot.Prisms!.RemoveAll(p => p.IsInverse);
        BuildDataTransfer.Import(state, snapshot);
        Assert.DoesNotContain(state.Talents.GetSlot(4)!.Tree.Nodes, n => n.IsMirrorOnly);
    }

    [Fact]
    public void RemovedItemsAndPlainBuildsDoNotInheritExtras()
    {
        var state = new BuildState();
        BuildDataTransfer.ImportJson(state, Load("B-流焰炎蛇引"));
        state.Equipment.ClearLibrary();
        var extras = BuildDataTransfer.Capture(state).TlfExtras!.Value;
        Assert.Empty(extras.GetProperty("bindings").EnumerateObject());
        Assert.Empty(extras.GetProperty("inputs").GetProperty("gearDetails").EnumerateObject());
        BuildDataTransfer.Import(state, BuildDataTransfer.Capture(new BuildState()));
        Assert.DoesNotContain("tlfExtras", BuildDataTransfer.Serialize(state));
    }
}
