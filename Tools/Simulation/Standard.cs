using Hexoria.Core.Board;
using Hexoria.Core.Generation;
using Hexoria.Core.Match;
using Hexoria.Tests;

// Offline fixture mirroring MAP_* presets, MATCH_Standard and CARD_* in CAT_BaseGame order.
static class Standard
{
    public static MapGenerationSettings Map(int players) => players switch
    {
        2 => TestMaps.Settings(new HexRow[] { new(-1,-1,4), new(0,-2,5), new(1,-2,4) }, harbors: 6),
        3 => TestMaps.Settings(TestMaps.Classic19[..4], harbors: 7),
        4 => TestMaps.Settings(),
        5 => TestMaps.Settings(new HexRow[] { new(-2,0,4), new(-1,-1,5), new(0,-2,6), new(1,-2,5), new(2,-2,4) }, harbors: 10),
        6 => TestMaps.Settings(new HexRow[] { new(-2,-1,5), new(-1,-2,6), new(0,-3,7), new(1,-3,6), new(2,-3,5) }, barren: 2, harbors: 11),
        _ => throw new ArgumentOutOfRangeException(nameof(players))
    };

    public static MatchRules Rules(int players)
    {
        bool large = players >= 5;
        return new MatchRules
        {
            Resources = new ResourceId[] { new("timber"), new("clay"), new("grain"), new("wool"), new("ore") },
            BankPerResource = large ? 24 : 19,
            Cards = new CardSpec[]
            {
                new("patrol", CardEffect.MoveRaider, large ? 19 : 14, 1, true),
                new("landmark", CardEffect.VictoryPoints, large ? 6 : 5, 1),
                new("road-crew", CardEffect.FreeRoads, large ? 3 : 2, 2, true),
                new("windfall", CardEffect.TakeFromBank, large ? 3 : 2, 2, true),
                new("levy", CardEffect.LevyResource, large ? 3 : 2, 2, true)
            },
            RoadCost = new Bundle(1, 1),
            SettlementCost = new Bundle(1, 1, 1, 1),
            CityCost = new Bundle(0, 0, 2, 0, 3),
            CardCost = new Bundle(0, 0, 1, 1, 1)
        };
    }
}
