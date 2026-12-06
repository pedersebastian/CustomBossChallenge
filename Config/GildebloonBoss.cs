using BTD_Mod_Helper;
using BTD_Mod_Helper.Api.Enums;
using CustomBossChallenge.Visuals;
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
    // Before anything asks whether it is available: what the player wants is the setting in Mod Settings
    static GildebloonBoss() => Experimental.GildebloonSetting = () => Settings.IncludeGildebloon;

    public override string BossName => Gildebloon.Name;

    public override BossType Host => BossType.Bloonarius;

    public override int ApiVersion => CbcApi.Version;

    public override IReadOnlyList<int> TierHealth => Gildebloon.Health;

    public override IReadOnlyList<int> EliteTierHealth => Gildebloon.EliteHealth;

    public override IReadOnlyList<float> TierSpeed => Gildebloon.Speed;

    /// <summary>On while it is switched on in the code and wanted in Mod Settings (<see cref="Experimental"/>)</summary>
    public override bool IsAvailable => Experimental.GildebloonAvailable;

    /// <summary>Its portrait from Images/, rendered by UnityProject's BuildGildebloon (#25), or the Golden Bloon if it is missing</summary>
    internal static string PortraitFor(string name) => Portrait(name);

    private static string Portrait(string name) =>
        BTD_Mod_Helper.Api.ModContent.GetTextureGUID<CustomBossChallenge>(name) is {Length: > 0} guid ? guid : VanillaSprites.GoldenBloonIcon;

    public override string? PortraitSprite(bool elite) => Portrait(elite ? "GildebloonElite" : "Gildebloon");

    public override string? HudIconSprite() => Portrait("Gildebloon");

    /// <summary>It has no effects of the game's: the game's are hidden and it has its pile of money instead</summary>
    public override bool ShowMapLook(BossMapContext context)
    {
        GildebloonMapLook.Show(context.Map, context.Effects, context.TrackSuffix);
        return true;
    }

    public override void HideMapLook() => GildebloonMapLook.Hide();

    /// <summary>The Vault, the look of the body and its helpers, the pile of money and the padlocks, each guarded on its own</summary>
    public override bool OnUpdate(BossFrameContext context)
    {
        Guard("Vault", GildebloonHud.Update);
        Guard("look", GildebloonLook.Update);
        Guard("pile of money", GildebloonMapLook.Update);
        Guard("Repossession", GildebloonSeizeLook.Update);
        return GildebloonHud.Busy || GildebloonLook.Busy || GildebloonSeizeLook.Busy || GildebloonMapLook.Busy;
    }

    private static readonly HashSet<string> Failed = new();

    // One part's failure doesn't stop the others, and is logged once (#112)
    private static void Guard(string part, System.Action update)
    {
        try
        {
            update();
        }
        catch (System.Exception e)
        {
            if (Failed.Add(part)) ModHelper.Warning<CustomBossChallenge>($"Gildebloon's {part} update failed: {e}");
        }
    }

    /// <summary>A bundle, mesh or texture loaded during a match crashes the game: the main menu is when it works</summary>
    public override void OnMainMenu()
    {
        if (Experimental.Gildebloon) GildebloonLook.Load();
    }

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
        : Experimental.Gildebloon ? GildebloonTexts.GildebloonOff.T()
        : Menus.Texts.CodeTooNew.T();

    // It takes cash, freezes towers and locks farms: as hard as Lych, whose abilities take buffs away. Each skull is a
    // Repossession, a bigger share of the cash each time.
    public override double DifficultyWeight => 0.75;

    public override double SkullWeight => 0.2;

    public override int OwnSkulls => 4;

    // Not on the website's boss row until it is finished: the dev server and ?experimental=<name> show it
    public override bool WebsiteHidden => true;

    public override string WebsiteColour => "#e8b923";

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
