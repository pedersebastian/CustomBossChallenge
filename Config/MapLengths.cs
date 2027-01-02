using System.Collections.Generic;

namespace CustomBossChallenge.Config;

/// <summary>
/// How far a boss walks on each of the game's maps, from where it comes in until it leaks, for <see cref="DifficultyRating"/>
/// (#575). The game only knows it once the map is loaded, so it is measured and written down here.
/// <br/>
/// The numbers are timed, in the game's units at the speed of an ordinary path, as that is how long the player has. They
/// can't be read from the map's longest path: bosses often have a path of their own (on Last Resort about 300 long, of up to
/// 1073), on Workshop it leads from path to path, and on some maps a boss goes faster or slower than its speed (Tricky
/// Tracks, Workshop). On Ravine bosses take two paths in turn, which differ by about a tenth.
/// <br/>
/// <c>MapLengthsTest</c> checks some of them in the game, tells when the game has a map that isn't here, and measures them all
/// with <c>CBC_MAP_LENGTHS=1</c>. The website gets them through <c>WebDataTest</c> (game.json's mapLengths).
/// </summary>
public static class MapLengths
{
    /// <summary>The length of <paramref name="map"/> (its id, like "Tutorial"), or 0 when it isn't known</summary>
    public static int Of(string? map) => map != null && ByMap.TryGetValue(map, out var length) ? length : 0;

    /// <summary>The lengths by the map's id. Measured in the game's version 58.2.</summary>
    public static readonly IReadOnlyDictionary<string, int> ByMap = new Dictionary<string, int>
    {
        // Beginner
        ["AlpineRun"] = 986,
        ["CandyFalls"] = 1299,
        ["Carved"] = 1209,
        ["Cubism"] = 1335,
        ["EndOfTheRoad"] = 805,
        ["FourCircles"] = 1119,
        ["FrozenOver"] = 1092,
        ["Hedge"] = 1185,
        ["InTheLoop"] = 1201,
        ["Logs"] = 1639,
        ["LotusIsland"] = 990,
        ["MiddleOfTheRoad"] = 1234,
        ["OneTwoTree"] = 1188,
        ["ParkPath"] = 1086,
        ["Resort"] = 1476,
        ["Scrapyard"] = 1650,
        ["Skates"] = 1163,
        ["SkullTweak"] = 1093,
        ["SpaPits"] = 1538,
        ["TheCabin"] = 935,
        ["ThreeMinesAround"] = 1282,
        ["Tinkerton"] = 1222,
        ["TownCentre"] = 935,
        ["TreeStump"] = 1199,
        ["Tutorial"] = 893,
        ["WinterPark"] = 1110,
        // Intermediate
        ["AdorasTemple"] = 924,
        ["AncientPortal"] = 543,
        ["Balance"] = 762,
        ["Bazaar"] = 619,
        ["BloonariusPrime"] = 969,
        ["Chutes"] = 483,
        ["CoveredGarden"] = 590,
        ["Cracked"] = 1020,
        ["Downstream"] = 805,
        ["Encrypted"] = 882,
        ["FiringRange"] = 911,
        ["Haunted"] = 562,
        ["KartsNDarts"] = 1002,
        ["LostCrevasse"] = 566,
        ["LuminousCove"] = 849,
        ["MoonLanding"] = 1090,
        ["Polyphemus"] = 821,
        ["ProtectTheYacht"] = 408,
        ["Quarry"] = 958,
        ["QuietStreet"] = 764,
        ["Rake"] = 469,
        ["ScrapyardDerby"] = 1028,
        ["SpiceIslands"] = 726,
        ["SpringSpring"] = 754,
        ["Streambed"] = 828,
        ["SulfurSprings"] = 982,
        ["WaterPark"] = 546,
        // Advanced
        ["AnotherBrick"] = 573,
        ["Ascent"] = 904,
        ["Cargo"] = 315,
        ["CastleRevenge"] = 484,
        ["Cornfield"] = 734,
        ["DarkPath"] = 569,
        ["EnchantedGlade"] = 402,
        ["Erosion"] = 354,
        ["Geared"] = 416,
        ["HighFinance"] = 840,
        ["LastResort"] = 300,
        ["Mesa"] = 432,
        ["MidnightMansion"] = 523,
        ["MushroomGrotto"] = 597,
        ["OffTheCoast"] = 585,
        ["PartyParade"] = 341,
        ["PatsPond"] = 411,
        ["Peninsula"] = 425,
        ["ShipCapture"] = 294,
        ["Spillway"] = 671,
        ["SunkenColumns"] = 561,
        ["SunsetGulch"] = 300,
        ["Underground"] = 383,
        ["XFactor"] = 622,
        // Expert
        ["#ouch"] = 300,
        ["Blons"] = 98,
        ["BloodyPuddles"] = 261,
        ["DarkCastle"] = 346,
        ["DarkDungeons"] = 248,
        ["FloodedValley"] = 260,
        ["GlacialTrail"] = 535,
        ["Infernal"] = 581,
        ["MuddyPuddles"] = 284,
        ["Quad"] = 367,
        ["Ravine"] = 359,
        ["Sanctuary"] = 384,
        ["TrickyTracks"] = 211,
        ["Workshop"] = 146,
    };
}
