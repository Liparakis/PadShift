using System.Text.RegularExpressions;
using PadShift.Core.Actions;
using PadShift.Core.Languages;
using PadShift.Core.Settings;
using PadShift.Core.Tests.Architecture;

namespace PadShift.Core.Tests.Languages;

public partial class LanguageTests {
    // Keys that are put together while running, by what they start with.
    private static readonly string[] Families = [
        "steps.", "action.", "app_kind.", "direction.", "jump.nothing_further.", "live.", "paint.", "theme.", "value.", "value_group.",
        "wheel.",
        "wheel.let_go."
    ];

    private static Language Read(string texts) {
        return Language.Read(
            "test", $$"""{ "format": 1, "language": "Test", "texts": {{texts}} }""", Texts.English
        );
    }

    [Fact]
    public void EveryTextInTheCodeIsInTheEnglishFileAndNoneIsLeftOver() {
        var keys = Texts.English.Keys.ToHashSet();
        var sections = keys.Select(k => k[..k.IndexOf('.')]).ToHashSet();
        var code = PackageShapeTests.FindSources().Where(f => f.Contains("/src/")).Select(PackageShapeTests.ReadSource)
                                    .ToList();
        var used = code.SelectMany(c => TextKey().Matches(c)).SelectMany(m => Quoted().Matches(m.Value))
                       .Select(m => m.Groups[1].Value).Where(k => sections.Contains(k.Split('.')[0])).ToHashSet();
        Assert.Empty(used.Where(k => !keys.Contains(k) && !Families.Contains(k)).Order());
        Assert.Empty(
            keys.Where(k => !used.Contains(k) && !Families.Any(f => k.StartsWith(f, StringComparison.Ordinal))).Order()
        );
    }

    [Fact]
    public void EveryActionAndValueHasAName() {
        Assert.All(BuiltInActions.All, a => Assert.DoesNotContain("action.", a.Name));
        Assert.All(
            ParameterCatalog.All, p => Assert.DoesNotContain("value", p.Label + p.Group, StringComparison.Ordinal)
        );
    }

    [Fact]
    public void EveryLanguageThatComesWithPadShiftCanBeRead() {
        Assert.All(Texts.BuiltIn, id => Language.Read(id, Texts.ReadBuiltIn(id), Texts.English));
    }

    [Fact]
    public void MissingAndBrokenTextsAreLeftOut() {
        var language = Read(
            """{ "common.done": "Fertig", "common.save": "", "common.close": null, "combo.start_with": "Ohne Lücke", "common.cancel": "Mit {0} Lücke", "unknown.key": "x", "common.undo": "a\nb" }"""
        );
        Assert.Equal("Fertig", language.Find("common.done"));
        Assert.Equal(["common.done"], language.Keys);
        Assert.Equal(Texts.English.Keys.Count() - 1, language.Left);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{ "format": 2, "language": "X", "texts": {} }""")]
    [InlineData("""{ "format": 1, "language": " ", "texts": {} }""")]
    [InlineData("""{ "format": 1, "language": "X" }""")]
    [InlineData("""{ "format": 1, "language": "X", "texts": { "common.done": 5 } }""")]
    [InlineData("null")]
    public void AFileThatCannotBeUsedSaysSo(string json) {
        Assert.Throws<FormatException>(() => Language.Read("x", json, Texts.English));
    }

    [Theory]
    [InlineData("{1} then {0}", "b then a")]
    [InlineData("{0,999999999} {2} {", "{0,999999999} {2} {")]
    public void GapsAreFilledInAnyOrderAndNothingElseIsUnderstood(string text, string expected) {
        Assert.Equal(expected, Language.Fill(text, "a", "b"));
    }

    [Fact]
    public void AValueThatLooksLikeAGapStays() {
        Assert.Equal("{1} b", Language.Fill("{0} {1}", "{1}", "b"));
    }

    // Everything inside the brackets, since a key can be chosen there.
    [GeneratedRegex(@"Texts\.Of\((?>[^()]|\((?<d>)|\)(?<-d>))*(?(d)(?!))\)")]
    private static partial Regex TextKey();

    [GeneratedRegex("\"([a-z0-9_]+\\.[a-z0-9_.]*)\"")]
    private static partial Regex Quoted();
}
