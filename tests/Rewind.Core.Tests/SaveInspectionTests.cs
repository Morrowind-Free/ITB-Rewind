using Rewind;
using Xunit;

namespace Rewind.Tests;

public class SaveInspectionTests
{
    [Fact]
    public void FixtureBodyIsNormal()
    {
        Assert.Equal(SaveHealth.Normal, SaveInspection.Inspect(Fixture.Body()));
    }

    [Fact]
    public void SimpleRecognizedSectionsAreNormal()
    {
        Assert.Equal(SaveHealth.Normal, SaveInspection.Inspect("GameData = {}\nRegionData = {}"));
        Assert.Equal(SaveHealth.Normal, SaveInspection.Inspect("GameData={}\nRegionData={}"));
    }

    [Fact]
    public void TypicalFormatWithCallsAndCommentsIsNormal()
    {
        var text =
            "-- header\n" +
            "GameData = { [\"seed\"] = Point(1, 2), [\"note\"] = \"brace { } here\" }\n" +
            "RegionData = { [\"island\"] = 0, } -- tail\n";
        Assert.Equal(SaveHealth.Normal, SaveInspection.Inspect(text));
    }

    [Fact]
    public void QuotedAndEscapedBracesAreIgnored()
    {
        var text = "GameData = { [\"s\"] = \"{ not a table }\" }\nRegionData = { [\"t\"] = \"\\\"}\" }\n";
        Assert.Equal(SaveHealth.Normal, SaveInspection.Inspect(text));
    }

    [Fact]
    public void LongStringsAreSupported()
    {
        var text = "GameData = { [\"s\"] = [[ { still text } ]] }\nRegionData = { [\"t\"] = [=[ } ]=] }\n";
        Assert.Equal(SaveHealth.Normal, SaveInspection.Inspect(text));
    }

    [Fact]
    public void LongCommentsAreIgnored()
    {
        var text = "--[[ { GameData = ]]\nGameData = {}\nRegionData = {}\n";
        Assert.Equal(SaveHealth.Normal, SaveInspection.Inspect(text));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \r\n\t")]
    public void EmptyOrWhitespaceIsDamaged(string? text)
    {
        Assert.Equal(SaveHealth.Damaged, SaveInspection.Inspect(text!));
    }

    [Fact]
    public void TruncatedTableIsDamaged()
    {
        Assert.Equal(SaveHealth.Damaged, SaveInspection.Inspect("GameData = { [\"seed\"] = 42,"));
    }

    [Fact]
    public void DanglingAssignmentIsDamaged()
    {
        Assert.Equal(SaveHealth.Damaged, SaveInspection.Inspect("GameData ="));
        Assert.Equal(SaveHealth.Damaged, SaveInspection.Inspect("GameData = {}\nRegionData ="));
    }

    [Fact]
    public void MismatchedOrUnclosedDelimitersAreDamaged()
    {
        Assert.Equal(SaveHealth.Damaged, SaveInspection.Inspect("GameData = {]\nRegionData = {}"));
        Assert.Equal(SaveHealth.Damaged, SaveInspection.Inspect("GameData = {\nRegionData = {}"));
        Assert.Equal(SaveHealth.Damaged, SaveInspection.Inspect("GameData = (}\nRegionData = {}"));
    }

    [Fact]
    public void UnclosedStringIsDamaged()
    {
        Assert.Equal(SaveHealth.Damaged, SaveInspection.Inspect("GameData = { [\"s\"] = \"open }\nRegionData = {}"));
        Assert.Equal(SaveHealth.Damaged, SaveInspection.Inspect("GameData = { [\"s\"] = [[open }\nRegionData = {}"));
    }

    [Fact]
    public void UnreasonableNestingIsDamaged()
    {
        var deep = "GameData = " + new string('{', 80) + new string('}', 80) + "\nRegionData = {}";
        Assert.Equal(SaveHealth.Damaged, SaveInspection.Inspect(deep));
    }

    [Fact]
    public void MissingOneRecognizedSectionIsUnverified()
    {
        Assert.Equal(SaveHealth.Unverified, SaveInspection.Inspect("GameData = {}"));
        Assert.Equal(SaveHealth.Unverified, SaveInspection.Inspect("RegionData = {}"));
    }

    [Fact]
    public void UnknownBalancedFormatIsUnverified()
    {
        Assert.Equal(SaveHealth.Unverified, SaveInspection.Inspect("profile = { [\"visible_name\"] = \"a\" }"));
        Assert.Equal(SaveHealth.Unverified, SaveInspection.Inspect("{ }"));
    }

    [Fact]
    public void UnsupportedModSyntaxIsUnverified()
    {
        var text = "function hook() end\nGameData = {}\nRegionData = {}\n";
        Assert.Equal(SaveHealth.Unverified, SaveInspection.Inspect(text));
    }

    [Fact]
    public void HostileInputDoesNotCrash()
    {
        var samples = new[]
        {
            "{{{{",
            "\"\\\"",
            new string('{', 5000),
            "GameData = { [\"x\"] = \"\\",
            "][}{)(",
            "\0\0GameData",
            new string('=', 200),
        };
        foreach (var sample in samples)
        {
            var health = SaveInspection.Inspect(sample);
            Assert.True(health is SaveHealth.Normal or SaveHealth.Unverified or SaveHealth.Damaged);
        }
    }
}
