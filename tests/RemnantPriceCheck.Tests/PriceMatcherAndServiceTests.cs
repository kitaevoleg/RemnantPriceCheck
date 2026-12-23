using RemnantPriceCheck.Pricing;

namespace RemnantPriceCheck.Tests;

public class PriceMatcherAndServiceTests
{
    private const string SampleJson = """
    {
      "core": {
        "primary": "divine",
        "rates": { "exalted": 300.0, "chaos": 25.0 },
        "items": [ { "id": "exalted", "name": "Exalted Orb" } ]
      },
      "items": [
        { "id": "exalted", "name": "Exalted Orb" },
        { "id": "divine", "name": "Divine Orb" },
        { "id": "chaos", "name": "Chaos Orb" },
        { "id": "skill15", "name": "Uncut Skill Gem (Level 15)" },
        { "id": "skill16", "name": "Uncut Skill Gem (Level 16)" },
        { "id": "flux17", "name": "Thaumaturgic Flux (Level 17)" },
        { "id": "flux18", "name": "Thaumaturgic Flux (Level 18)" },
        { "id": "none", "name": "No Data Item" }
      ],
      "lines": [
        { "id": "exalted", "primaryValue": 0.0033333 },
        { "id": "divine", "primaryValue": 1 },
        { "id": "chaos", "primaryValue": 0.05 },
        { "id": "skill15", "primaryValue": 0.2 },
        { "id": "skill16", "primaryValue": 0.8 },
        { "id": "flux17", "primaryValue": 0.01 },
        { "id": "flux18", "primaryValue": 0.5 },
        { "id": "none", "primaryValue": null }
      ]
    }
    """;

    [Fact]
    public void ParseOverview_ComputesExaltedAndDivine()
    {
        var (items, exPerDiv) = PriceService.ParseOverview(SampleJson);
        Assert.Equal(300m, exPerDiv, 1);
        Assert.Equal(1m, items["divine orb"].Divine, 3);
        Assert.True(items["divine orb"].Exalted > 299m && items["divine orb"].Exalted < 301m);
        Assert.Equal(15m, items["chaos orb"].Exalted, 1);
        Assert.Equal(60m, items["uncut skill gem level 15"].Exalted);
        Assert.False(items["no data item"].HasMarketData);
    }

    [Fact]
    public void ParseOverview_ExaltedPrimary_ConvertsToDivine()
    {
        string json = SampleJson.Replace("\"primary\": \"divine\"", "\"primary\": \"exalted\"")
            .Replace("\"exalted\": 300.0", "\"divine\": 0.05")
            .Replace("{ \"id\": \"divine\", \"primaryValue\": 1 }", "{ \"id\": \"divine\", \"primaryValue\": 20 }");
        var (items, _) = PriceService.ParseOverview(json);
        Assert.Equal(20m, items["divine orb"].Exalted, 2);
        Assert.Equal(1m, items["divine orb"].Divine, 2);
    }

    [Fact]
    public void Matcher_ExactAndTypoFuzzy()
    {
        var (items, _) = PriceService.ParseOverview(SampleJson);
        var m = new PriceMatcher(items);

        var exact = m.Resolve("chaos orb");
        Assert.NotNull(exact.Entry);
        Assert.True(exact.Exact);

        var typo = m.Resolve("chao orb");
        Assert.NotNull(typo.Entry);
        Assert.False(typo.Exact);
        Assert.Equal("Chaos Orb", typo.Entry!.Name);
    }

    [Fact]
    public void Matcher_GemAndFluxLevels_NeverCrossMatch()
    {
        var (items, _) = PriceService.ParseOverview(SampleJson);
        var m = new PriceMatcher(items);

        var s15 = m.Resolve("uncut skill gem level 15");
        Assert.Equal(60m, s15.Entry!.Exalted);

        var s15typo = m.Resolve("uncut skil gem level 15");
        Assert.NotNull(s15typo.Entry);
        Assert.Equal(60m, s15typo.Entry!.Exalted);

        var unbracketed = m.Resolve("uncut skill gem 16");
        Assert.NotNull(unbracketed.Entry);
        Assert.Equal("Uncut Skill Gem (Level 16)", unbracketed.Entry!.Name);

        var flux = m.Resolve("thaumaturgic flux level 18");
        Assert.NotNull(flux.Entry);
        Assert.Equal(150m, flux.Entry!.Exalted);
    }
}
