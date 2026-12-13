namespace Loupedeck.VoiceMeeterPlugin.Tests;

using Library.Voicemeeter;

using Xunit;

// Characterisation tests: they record how the Raw Command script parser behaves today.
public class RawScriptTests
{
    private static RawScript.TryRead Reader(Dictionary<String, Single> values) =>
        (String parameter, out Single value) => values.TryGetValue(parameter, out value);

    [Theory]
    [InlineData("Strip[0].Mute", false)]
    [InlineData("Strip[0].Mute = 1", true)]
    [InlineData("Strip[0].Mute; Strip[1].Mute", true)]
    [InlineData(null, false)]
    public void AnAssignmentOrSeparatorMakesAScript(String api, Boolean expected) =>
        Assert.Equal(expected, RawScript.IsScript(api));

    [Fact]
    public void SeparatorsInsideQuotesDoNotSplitCommands()
    {
        var commands = RawScript.SplitCommands("Strip[0].Label = \"Mic, Desk\"; Bus[0].Mono = 1\nStrip[1].A1 = 0");

        Assert.Equal(["Strip[0].Label = \"Mic, Desk\"", "Bus[0].Mono = 1", "Strip[1].A1 = 0"], commands);
    }

    [Fact]
    public void ToggleIsReplacedWithTheOppositeOfTheCurrentValue()
    {
        var script = RawScript.Build("Strip[0].Mute = %toggle%; Bus[0].Mono = 1", Reader(new() { ["Strip[0].Mute"] = 1 }));

        Assert.Equal("Strip[0].Mute = 0;Bus[0].Mono = 1", script);
    }

    [Fact]
    public void ToggleOfAnUnreadableParameterIsRejected() =>
        Assert.Throws<InvalidOperationException>(() => RawScript.Build("Command.Restart = %toggle%", Reader([])));

    [Fact]
    public void AScriptWithNothingReadableHasNoState() =>
        Assert.Null(RawScript.Evaluate("Command.Preset[0].Recall = 1", Reader([])));

    [Fact]
    public void AScriptIsOnOnlyWhileEveryReadableAssignmentMatches()
    {
        var values = new Dictionary<String, Single> { ["Strip[0].A1"] = 1, ["Strip[0].A2"] = 0 };

        Assert.True(RawScript.Evaluate("Strip[0].A1 = 1; Strip[0].A2 = 0", Reader(values)));
        Assert.False(RawScript.Evaluate("Strip[0].A1 = 1; Strip[0].A2 = 1", Reader(values)));
    }
}
