using RemnantPriceCheck;
using RemnantPriceCheck.Pricing;

namespace RemnantPriceCheck.Tests;

public class RowParserTests
{
    private static ParsedRow? Parse(string text, double centerY = 100, bool useBracket = false) =>
        RowParser.ParseLine(new OcrLineBox(text, 50, centerY - 12, 400, centerY + 12), useBracket);

    [Fact]
    public void LeadingQuantity_IsExtractedAndStripped()
    {
        var r = Parse("3x Chaos Orb");
        Assert.NotNull(r);
        Assert.Equal("chaos orb", r.NormalizedName);
        Assert.Equal(3, r.Multiplier);
        Assert.True(r.MultiplierExplicit);
        Assert.Equal(100, r.CenterY);
    }

    [Fact]
    public void IconNoiseBeforeQuantity_IsDropped()
    {
        var r = Parse("l8 14x Orb of Alchemy");
        Assert.NotNull(r);
        Assert.Equal("orb of alchemy", r.NormalizedName);
        Assert.Equal(14, r.Multiplier);
    }

    [Fact]
    public void GluedQuantity_IsParsed()
    {
        var r = Parse("6xarcanist etcher");
        Assert.NotNull(r);
        Assert.Equal("arcanist etcher", r.NormalizedName);
        Assert.Equal(6, r.Multiplier);
    }

    [Fact]
    public void MisreadLeadingOneAsL_IsParsedAsQuantityOne()
    {
        var r = Parse("lx Divine Orb");
        Assert.NotNull(r);
        Assert.Equal("divine orb", r.NormalizedName);
        Assert.Equal(1, r.Multiplier);
        Assert.True(r.MultiplierExplicit);
    }

    [Fact]
    public void TrailingBareQuantity_IsExtracted()
    {
        var r = Parse("Adept Rune x2");
        Assert.NotNull(r);
        Assert.Equal("adept rune", r.NormalizedName);
        Assert.Equal(2, r.Multiplier);
        Assert.True(r.MultiplierExplicit);
    }

    [Fact]
    public void GemLevelBrackets_ArePreserved()
    {
        var r = Parse("Uncut Skill Gem (Level 15)");
        Assert.NotNull(r);
        Assert.Equal("uncut skill gem level 15", r.NormalizedName);
        Assert.False(r.MultiplierExplicit);
        Assert.Equal(1, r.Multiplier);
    }

    [Fact]
    public void GemWithoutLevelWord_RestoresLevelFromBracket()
    {
        var r = Parse("Uncut Skill Gem (19)");
        Assert.NotNull(r);
        Assert.Equal("uncut skill gem level 19", r.NormalizedName);
    }

    [Fact]
    public void BracketStackCount_StrippedByDefault_AndOptionalMultiplier()
    {
        var r = Parse("Perfect Chaos Orb (3)");
        Assert.NotNull(r);
        Assert.Equal("perfect chaos orb", r.NormalizedName);
        Assert.False(r.MultiplierExplicit);

        var r2 = Parse("Perfect Chaos Orb (3)", useBracket: true);
        Assert.NotNull(r2);
        Assert.Equal(3, r2.Multiplier);
        Assert.True(r2.MultiplierExplicit);
    }

    [Fact]
    public void ShortJunkLines_AreRejected()
    {
        Assert.Null(Parse("a"));
        Assert.Null(Parse("12"));
        Assert.Null(Parse("ab cd"));
    }

    [Fact]
    public void ThaumaturgicFluxLevel_IsPreserved()
    {
        var r = Parse("4x Thaumaturgic Flux (Level 17)");
        Assert.NotNull(r);
        Assert.Equal("thaumaturgic flux level 17", r.NormalizedName);
        Assert.Equal(4, r.Multiplier);
    }
}
