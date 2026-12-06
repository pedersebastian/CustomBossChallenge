using CustomBossChallenge.Menus;
using System.Collections.Generic;
using System.Linq;
using CustomBossChallenge.Api;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Models;

namespace CustomBossChallenge.Config;

/// <summary>
/// Gildebloon (#25) as a boss of the boss API (#363): it is the first boss that is added the way a boss mod adds one.
/// Its models are made by <see cref="Gildebloon"/>, since they are more than the host's with other numbers.
/// </summary>
public sealed class GildebloonBoss : ModCustomBoss
{
    public override string BossName => Gildebloon.Name;

    public override BossType Host => BossType.Bloonarius;

    public override int ApiVersion => CbcApi.Version;

    public override IReadOnlyList<int> TierHealth => Gildebloon.Health;

    public override IReadOnlyList<int> EliteTierHealth => Gildebloon.EliteHealth;

    public override IReadOnlyList<float> TierSpeed => Gildebloon.Speed;

    /// <summary>On while it is switched on in the code and wanted in Mod Settings (<see cref="Experimental"/>)</summary>
    public override bool IsAvailable => Experimental.GildebloonAvailable;

    /// <summary>Its own rounds, the Gold Rush set that is built into the mod for now</summary>
    public override string? RoundSetJson => ReadRounds();

    private static string? ReadRounds()
    {
        using var stream = typeof(GildebloonBoss).Assembly.GetManifestResourceStream(ChimpsRoundSet.ResourceName(Gildebloon.Name.ToLowerInvariant()));
        if (stream == null) return null;
        using var reader = new System.IO.StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>Off in Mod Settings, or not in this version at all, which reads like a code from a newer version</summary>
    public override string? SetupProblem(BossOptions options) =>
        Experimental.GildebloonAvailable ? null
        : Experimental.Gildebloon ? Menus.Texts.GildebloonOff.T()
        : Menus.Texts.CodeTooNew.T();

    // It takes cash, freezes towers and locks farms: as hard as Lych, whose abilities take buffs away. Each skull is a
    // Repossession, a bigger share of the cash each time.
    public override double DifficultyWeight => 0.75;

    public override double SkullWeight => 0.2;

    public override int OwnSkulls => 4;

    public override int EliteOwnSkulls => 7;

    // What it does in a match is its brain's (#25), run through the boss API's hooks
    public override void OnMatchStart(BossMatchContext context) => GildebloonBrain.Reset();

    public override void OnMatchEnd(BossMatchContext context) => GildebloonBrain.Reset();

    public override void OnTick(BossTickContext context) => GildebloonBrain.Tick(context.Manager);

    // The Tax Collectors: no boss skin, and a leak takes cash instead of lives
    public override IReadOnlyCollection<string> OwnedBloonIds => Gildebloon.CollectorKinds.Select(kind => kind.Id).ToArray();

    public override bool OnOwnedBloonLeaked(OwnedBloonContext context)
    {
        GildebloonBrain.CollectorLeaked(context.Bloon);
        return true;
    }

    // Only while it is switched on in the code, whatever Mod Settings say, as it always was
    public override int AddToGameModel(GameModel gameModel) => Gildebloon.Register(gameModel);
}
