using System;
using System.Collections.Generic;
using BTD_Mod_Helper.Api;
using CustomBossChallenge.Config;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Models;
using Il2CppAssets.Scripts.Models.Bloons;

namespace CustomBossChallenge.Api;

/// <summary>
/// A boss another mod adds to Custom Boss Challenge (#363). A boss mod has a class that extends this, the way a Mod
/// Helper mod has a class for each tower: Mod Helper finds it, and CBC puts the boss in the Boss Creator next to the
/// game's. It plays as <see cref="Host"/>, the game boss it is made from, with models of its own made from the host's:
/// <c>Name1</c> to <c>Name5</c> and <c>NameElite1</c> to <c>NameElite5</c>, with the health and speed of the tables.
/// <br/>
/// What a boss must give is the abstract members: a name, its host, the API version it was written for, and the tables.
/// Everything else has a default.
/// <para>
/// How to make a boss mod: <see href="https://github.com/pedersebastian/CustomBossChallenge/blob/master/docs/boss-mods.md">docs/boss-mods.md</see>.
/// Why the API is the way it is: <see href="https://github.com/pedersebastian/CustomBossChallenge/blob/master/docs/boss-api.md">docs/boss-api.md</see>.
/// </para>
/// </summary>
public abstract class ModCustomBoss : NamedModContent, IBossDefinition
{
    /// <summary>
    /// The boss's name, used in saves, share codes and the website, so it can never change once the boss is out. Letters
    /// and digits, starting with a letter, at most 32 long, and not ending with a digit or with "Elite"
    /// (<see cref="CbcApi.NameProblem"/> checks one). Not Mod Helper's <c>Name</c> or <c>DisplayName</c>: CBC uses only this.
    /// </summary>
    public abstract string BossName { get; }

    /// <summary>
    /// The game's boss it is made from, and plays as wherever the game needs a boss of its own (the boss data and the
    /// boss event rounds). Bloonarius has no boss panel of its own and is the simplest. Diamondback can't be one: its body is
    /// bloons of the game's own, which CBC makes no copies of.
    /// </summary>
    public abstract BossType Host { get; }

    /// <summary>
    /// The version of the boss API the boss was written for: return <see cref="CbcApi.Version"/>, which is copied into
    /// the boss when it is built. A boss written for a newer API than the installed Custom Boss Challenge has is refused,
    /// and so is one written for an API so old that Custom Boss Challenge no longer runs it.
    /// </summary>
    public abstract int ApiVersion { get; }

    /// <summary>
    /// The health of each of the five tiers (normal), before the Boss Creator's own changes. Whole numbers above zero.
    /// </summary>
    public abstract IReadOnlyList<int> TierHealth { get; }

    /// <summary>The health of each of the five Elite tiers</summary>
    public abstract IReadOnlyList<int> EliteTierHealth { get; }

    /// <summary>The speed of each of the five tiers; the game's bosses go from about 1 to 2</summary>
    public abstract IReadOnlyList<float> TierSpeed { get; }

    /// <summary>The speed of each Elite tier; the same as <see cref="TierSpeed"/> unless it says otherwise</summary>
    public virtual IReadOnlyList<float> EliteTierSpeed => TierSpeed;

    // ---- Tiers 6 to 10 (#467) ----

    /// <summary>
    /// The health of tiers 6 to 10 (normal): five whole numbers above zero, or null, the default, for CBC's rule that each tier
    /// has 1.5 times the health of the one before it, from tier 5's. Before the Boss Creator's own changes, like
    /// <see cref="TierHealth"/>. A boss that gives them sets <see cref="MinCbcVersion"/> to 2.18.0.
    /// </summary>
    public virtual IReadOnlyList<int>? ExtraTierHealth => null;

    /// <summary>The health of Elite tiers 6 to 10, or null for CBC's rule; see <see cref="ExtraTierHealth"/></summary>
    public virtual IReadOnlyList<int>? EliteExtraTierHealth => null;

    /// <summary>
    /// The speed of tiers 6 to 10 (normal): five numbers above zero, or null, the default, to keep tier 5's. The Boss
    /// Creator's Speed per Tier comes on top, as for the other tiers.
    /// </summary>
    public virtual IReadOnlyList<float>? ExtraTierSpeed => null;

    /// <summary>The speed of Elite tiers 6 to 10, or null to keep tier 5's; see <see cref="ExtraTierSpeed"/></summary>
    public virtual IReadOnlyList<float>? EliteExtraTierSpeed => null;

    /// <summary>
    /// The colours of tiers 6 to 10, whose glow, outline and stars CBC draws on every boss: five hex codes like "#FF8800", normal and
    /// Elite alike, or null, the default, for CBC's yellow to red. Pick ones that stand out from the boss and from each other. Since
    /// CBC 2.19.0: set <see cref="MinCbcVersion"/> when you override it.
    /// </summary>
    public virtual IReadOnlyList<string>? ExtraTierColours => null;

    /// <summary>
    /// The colours of the boss's body, so it doesn't look like its host: two to eight hex codes, from the dark parts of the host's
    /// body to the light ones, like <c>["#1A0B2E", "#7A3CFF", "#F3E8FF"]</c>. CBC paints a copy of the host's textures with them, and
    /// its portrait unless you give a <see cref="PortraitSprite"/>. Null, the default, keeps the host's own colours. Since CBC
    /// 2.19.0: set <see cref="MinCbcVersion"/> when you override it.
    /// </summary>
    public virtual IReadOnlyList<string>? BodyColours => null;

    /// <summary>The colours of the Elite boss's body, the normal one's by default. Since CBC 2.19.0.</summary>
    public virtual IReadOnlyList<string>? EliteBodyColours => BodyColours;

    /// <summary>
    /// How big <see cref="BodyModelSize"/> is by default: about as wide as Bloonarius, on the scale of the towers' reach. Since CBC 2.19.0.
    /// </summary>
    public const float DefaultBodyModelSize = 45;

    /// <summary>
    /// A 3D model of the boss's own, shown in place of its host's body: the name of a .glb file that is built into your mod's DLL
    /// (<c>&lt;EmbeddedResource Include="Models\body.glb" /&gt;</c>), as Blender exports it. Null, the default, keeps the host's body. CBC
    /// reads it at the main menu, draws it as the game draws its bloons, lets it follow the boss, and plays its animations with the names
    /// <c>Idle</c>, round and round, <c>Spawn</c>, <c>Skull</c> and <c>Death</c>; others are played with
    /// <see cref="BossContext.PlayAnimation"/>. It can't have a skeleton or shape keys. A file that can't be shown leaves the boss
    /// with its host's body and a line in the log. Since CBC 2.19.0: set <see cref="MinCbcVersion"/> when you override it.
    /// </summary>
    public virtual string? BodyModel => null;

    /// <summary>The model of the Elite boss, the normal one's by default. Since CBC 2.19.0.</summary>
    public virtual string? EliteBodyModel => BodyModel;

    /// <summary>
    /// How big the <see cref="BodyModel"/> is on the map: how long or how wide, whichever is more, with towers' reach as the
    /// scale (a Dart Monkey's is 32). <see cref="DefaultBodyModelSize"/> by default. Tiers 6 to 10 are a little bigger, as the game's bosses are then.
    /// Since CBC 2.19.0.
    /// </summary>
    public virtual float BodyModelSize(bool elite) => DefaultBodyModelSize;

    /// <summary>
    /// Whether CBC makes the abilities of tiers 6 to 10 stronger than tier 5's, as it does for the game's own bosses: more
    /// spawned bloons, longer stuns, bigger armour and shields and so on, found from the kinds of behaviour the boss's models
    /// have. A boss made from a host has the host's. True by default; say false to leave every ability as tier 5 has it, or to
    /// do it all yourself in <see cref="ChangeExtraTier"/>. A boss that says false sets <see cref="MinCbcVersion"/> to 2.18.0.
    /// </summary>
    public virtual bool AmplifiesExtraTiers => true;

    /// <summary>
    /// CBC has made the model of tier 6 to 10 of this boss from its tier 5, with the health and speed of the tables or the
    /// rule and (unless <see cref="AmplifiesExtraTiers"/> is false) the abilities made stronger: make the tier's own changes to
    /// <see cref="BossExtraTierContext.Model"/>, from <see cref="BossExtraTierContext.StepsAbove5"/>, e.g. one more minion for each step.
    /// Not called for tiers 1 to 5, which are what <see cref="AddToGameModel"/> adds. The model is a copy for this one tier:
    /// change it and nothing else, and always from the same numbers, so making it again gives the same tier. If it throws,
    /// the tier is played as it was. A boss that overrides this sets <see cref="MinCbcVersion"/> to 2.18.0.
    /// </summary>
    public virtual void ChangeExtraTier(BossExtraTierContext context)
    {
    }

    /// <summary>
    /// The lowest version of Custom Boss Challenge itself the boss works with, like "2.18.0"; empty for any. A boss is
    /// refused with a message when CBC is older. Set it when the boss overrides or uses anything added after 2.18.0, to
    /// the release that added it: an older CBC would otherwise load the boss and never call the new hook, or fail where
    /// the boss uses what is not there.
    /// </summary>
    public virtual string MinCbcVersion => "";

    /// <summary>
    /// Whether the boss can be picked and played now. A boss that is not available is still known, so a setup or code
    /// that has it is kept. Read often: keep it cheap.
    /// </summary>
    public virtual bool IsAvailable => true;

    /// <summary>
    /// How much harder it is than Bloonarius, in the difficulty rating's points. The game's bosses: Bloonarius 0, Vortex
    /// 0.25, Dreadbloon, Blastapopoulos and Diamondback 0.5, Lych 0.75, Phayze 1. The default, 0.5, is an average boss.
    /// </summary>
    public virtual double DifficultyWeight => BossRating.Average.Weight;

    /// <summary>
    /// What each skull more than its own adds to the difficulty rating: from 0.05 (Bloonarius) to 0.3 (Phayze), 0.15 by
    /// default
    /// </summary>
    public virtual double SkullWeight => BossRating.Average.SkullWeight;

    /// <summary>How many skulls its tiers have in the game (the game's bosses 3 to 5, 4 by default), for the difficulty rating</summary>
    public virtual int OwnSkulls => BossRating.Average.Skulls;

    /// <summary>How many skulls its Elite tiers have (the game's bosses 5 to 7, 6 by default), for the difficulty rating</summary>
    public virtual int EliteOwnSkulls => BossRating.Average.EliteSkulls;

    // ---- Rounds, problems and Random (#371) ----

    /// <summary>
    /// The boss's own rounds, in the game's round set JSON format (CBC's Config/RoundSets/*.json show it): a boss mod keeps
    /// the file as an embedded resource of its own DLL and returns its text here. It is used wherever the game would use
    /// the host's boss event rounds: normal and CHIMPS (with <c>ChimpsRounds.Own</c>); the CHIMPS events' own rounds and
    /// Apopalypse's random rounds are as they are. Null, the default, plays the host's rounds. It is read when the boss
    /// is added (a set that can't be read refuses the boss) and when the rounds are needed.
    /// </summary>
    public virtual string? RoundSetJson => null;

    /// <summary>
    /// What is wrong with a setup that has this boss, as text for the player, or null. Asked for whether or not the boss is
    /// available: when it isn't, what this says is what the player is told, and CBC says that the boss isn't available if
    /// this has nothing. When the boss is available it is what makes a setup unplayable. A problem check that throws
    /// blocks the setup too.
    /// <para>
    /// Random asks it too, before it draws this boss into a setup, and leaves the boss out of the draw when it has a problem.
    /// It can be asked many times in a row, with setups that are never played and where other tiers are still Random
    /// (<see cref="BossSetup.IsRandom"/>), so keep it quick and change nothing in it.
    /// </para>
    /// </summary>
    public virtual string? SetupProblem(BossSetup setup) => null;

    /// <summary>
    /// How often Random picks this boss for a game or a tier, next to the game's bosses at 1. 0 keeps the boss out of
    /// Random; the most is <see cref="CbcApi.MaxRandomWeight"/> (10). The pickers still list the boss once.
    /// </summary>
    public virtual int RandomWeight => 1;

    // ---- The website (#374) ----

    /// <summary>
    /// Whether the website keeps the boss out of the Studio's boss row until its address says otherwise: for a boss that
    /// isn't finished. A code with the boss opens either way. Only written to the website's data file.
    /// </summary>
    public virtual bool WebsiteHidden => false;

    /// <summary>The colour of the boss's badge on the website, like "#e8b923"; empty for the website's own default</summary>
    public virtual string WebsiteColour => "";

    /// <summary>The name the website shows for the boss; empty for <see cref="BossName"/></summary>
    public virtual string WebsiteDisplayName => "";

    /// <summary>Where the boss's mod can be found, like its GitHub page, for the website's note that a setup needs it; empty for none</summary>
    public virtual string WebsiteLink => "";

    /// <summary>
    /// The portraits of the boss the website has, as the files in its <c>public/bosses/</c> folder: <c>&lt;Name&gt;.webp</c> and
    /// <c>&lt;Name&gt;Elite.webp</c>. Empty, the default, shows the boss's first letter on its badge.
    /// </summary>
    public virtual IReadOnlyList<string> WebsitePortraits => [];

    // ---- Hooks (#370). All optional, and only called in a match that has the boss in it. Every call is guarded: an
    // exception is logged once, with the boss's name, and neither stops the match nor the other bosses. There is no hook
    // for damage: the game crashes when it is patched. A hit is the health the boss lost since the last frame, which
    // OnTick's context gives. OnSpawn doesn't come for a game that is continued from a save with the boss already on the
    // map: let OnTick start what the boss needs when it first sees its boss. ----

    /// <summary>
    /// Changes the game model of a match that has this boss in it, such as its towers or rules. Called after Custom Boss
    /// Challenge has made its own changes and before <see cref="OnMatchStart"/>, once for each model the game makes for such
    /// a match. A restart and Retry Last Round keep the model, so it isn't called again; a continued game makes a new one and calls it
    /// on that.
    /// So make the same changes every time, from the setup and the model alone.
    /// <para>
    /// Change only <see cref="BossModelContext.GameModel"/>, which is the match's own copy: never the game's model, and keep
    /// neither the model nor the context. Bloon models of your own belong in <see cref="AddToGameModel"/>, which the Boss
    /// Creator reads and the challenge's All Camo, All Regrow and All Fortified come after. The game may apply the challenge's
    /// own rules, such as Boss Health, after this. If it throws, the match goes on with what was changed until then.
    /// </para>
    /// </summary>
    public virtual void ChangeMatchModel(BossModelContext context)
    {
    }

    /// <summary>A match with this boss in it starts, or restarts. Forget what the last match left.</summary>
    public virtual void OnMatchStart(BossMatchContext context)
    {
    }

    /// <summary>
    /// A round begins, whether or not the boss is on the map: <c>context.Round</c> is which, and <c>context.OwnBoss</c> the boss if it is
    /// there. When a tier comes with the round, this is called after <see cref="OnSpawn"/>. The round that is played again after a
    /// retry begins again, and so does this. Since CBC 2.19.0: set <see cref="MinCbcVersion"/> when you override it.
    /// </summary>
    public virtual void OnRoundStart(BossMatchContext context)
    {
    }

    /// <summary>
    /// What the boss has to remember of the match, to get it back after a retry or in a continued game: the game saves the
    /// bloons and towers, not what a boss mod keeps in its own fields. Asked each time CBC saves the round; the answer
    /// comes back as <see cref="BossMatchContext.ResumedState"/> in <see cref="OnMatchStart"/>. Keep it short (at most
    /// <see cref="CbcApi.MaxBossStateLength"/> characters, a longer one is not saved) and readable by later versions of
    /// the boss mod. Null, the default, saves nothing.
    /// </summary>
    public virtual string? SaveState(BossMatchContext context) => null;

    /// <summary>The match is over, or the next one is starting, or the player left for the main menu</summary>
    public virtual void OnMatchEnd(BossMatchContext context)
    {
    }

    /// <summary>
    /// Once per simulation frame, for as long as the match lasts, whichever boss is on the map: a boss that has been
    /// beaten still gets its frames, to wrap up. Keep it cheap: the time it takes is counted per boss. One that throws 60
    /// frames in a row isn't called again in that match; the other hooks still are.
    /// </summary>
    public virtual void OnTick(BossTickContext context)
    {
    }

    /// <summary>A tier of this boss has spawned</summary>
    public virtual void OnSpawn(BossTierContext context)
    {
    }

    /// <summary>A tier of this boss was beaten</summary>
    public virtual void OnTierDefeated(BossTierContext context)
    {
    }

    /// <summary>
    /// A tier of this boss left the map with health left, which is a leak and not a defeat: the tier isn't beaten and
    /// doesn't count for the game's victory
    /// </summary>
    public virtual void OnLeak(BossTierContext context)
    {
    }

    /// <summary>
    /// A tier of this boss lost enough health to go past one of its skulls (#440). CBC finds it from the boss's health in
    /// each frame, with no patch on the game's damage: a hit that takes it past several skulls calls this once for each,
    /// in the order they come. It isn't called for skulls the boss was already past when CBC first saw it, as in a
    /// continued game. The skulls are the setup's (the Boss Creator can change how many there are and where), so ask
    /// <see cref="BossSkullContext.Skulls"/> and don't assume a number. Since CBC 2.18.0: set <see cref="MinCbcVersion"/>
    /// when you override it.
    /// </summary>
    public virtual void OnSkull(BossSkullContext context)
    {
    }

    /// <summary>
    /// The ids of the bloons this boss sends in besides its own tiers (helpers, minions). CBC doesn't dress
    /// them in the host's boss skin, and tells <see cref="OnOwnedBloonLeaked"/> when one leaks.
    /// <para>
    /// An id is matched exactly, for every bloon that has it, the rounds' included: never list a bloon of the game's, and
    /// start your own ids with <see cref="BossName"/>. CBC doesn't change the id of a bloon you spawn from code. With All Camo,
    /// All Regrow or All Fortified, what your boss models' spawn behaviours send becomes the variant (such as
    /// <c>MyBossMinionFortified</c>) when your mod added that model, so list those too. If two bosses of a match list the
    /// same id, only the one on the map is asked, or the last of them that was.
    /// </para>
    /// </summary>
    public virtual IReadOnlyCollection<string> OwnedBloonIds => System.Array.Empty<string>();

    /// <summary>
    /// A bloon from <see cref="OwnedBloonIds"/> leaked. Return true when the boss dealt with the leak itself (took cash,
    /// say): CBC then holds the player's lives up while the game processes the leak and puts them back, so the leak
    /// can't end the game. False, the default, leaves the leak as the game has it.
    /// </summary>
    public virtual bool OnOwnedBloonLeaked(OwnedBloonContext context) => false;

    /// <summary>
    /// A bloon from <see cref="OwnedBloonIds"/> was popped and is off the map: not for one that leaked. For a boss that loses
    /// or gains something with each of its minions. The bloons inside it are new ones, each told of when it is popped, if
    /// it is one of the boss's own. Since CBC 2.19.0: set <see cref="MinCbcVersion"/> when you override it.
    /// </summary>
    public virtual void OnOwnedBloonPopped(OwnedBloonContext context)
    {
    }

    /// <summary>
    /// Whether the boss does everything at every skull (#478). The Ice Monkey paragon and the Sniper Monkey paragon make a boss
    /// skip what it does at its next skull: a boss that says true uses the skip up and does it all the same.
    /// <see cref="OnSkull"/> and the abilities of <see cref="BossAbilities"/> are called either way; this is about what the
    /// boss's model does there, such as not being hurt for a moment. Since CBC 2.19.0: set <see cref="MinCbcVersion"/> when
    /// you override it.
    /// </summary>
    public virtual bool IgnoresSkullSkips => false;

    /// <summary>
    /// Whether nothing the player has slows the boss. The game's bosses heed no slow but the Ice Monkey paragon's eclipse, which
    /// takes 5 % of their speed, and half of it for a while: a boss that says true isn't slowed by that either.
    /// <see cref="BossContext.SetSpeed"/> is the boss's own and still works. Since CBC 2.19.0: set <see cref="MinCbcVersion"/> when you
    /// override it.
    /// </summary>
    public virtual bool IgnoresSlows => false;

    /// <summary>
    /// A file built into your mod's DLL (<c>&lt;EmbeddedResource Include="Rounds\rounds.json" /&gt;</c> in the project) as text,
    /// such as for <see cref="RoundSetJson"/>. Null, with a warning in the log the first time, when it isn't there. Since CBC 2.19.0.
    /// </summary>
    /// <param name="file">The file's name, such as <c>rounds.json</c>, with folders when two files have the same</param>
    public string? EmbeddedText(string file)
    {
        using var stream = OpenEmbedded(file);
        if (stream == null) return null;
        using var reader = new System.IO.StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>The same for a file that isn't text, to read and dispose. Since CBC 2.19.0.</summary>
    public System.IO.Stream? OpenEmbedded(string file)
    {
        var assembly = GetType().Assembly;
        if (EmbeddedFile.Find(assembly.GetManifestResourceNames(), file) is { } name) return assembly.GetManifestResourceStream(name);
        Guard($"file {file}", () => throw new System.IO.FileNotFoundException(
            $"{file} isn't an EmbeddedResource of {assembly.GetName().Name}, or there are several: it has {string.Join(", ", assembly.GetManifestResourceNames())}"));
        return null;
    }

    /// <summary>The sound files that Mod Helper found in the boss's mod, by their names without the ending</summary>
    internal System.Collections.Generic.IReadOnlyCollection<string> OwnAudioNames => mod?.AudioClips?.Keys ?? (System.Collections.Generic.IReadOnlyCollection<string>) [];

    internal UnityEngine.AudioClip? OwnAudio(string name) => mod?.AudioClips?.GetValueOrDefault(name) is { } clip && clip != null ? clip : null;

    /// <summary>
    /// Runs a part of a hook so that what it fails at is logged, once for each part, and doesn't stop the rest of the hook: for
    /// one that does several things, such as an <see cref="OnUpdate"/> with a body and a panel. Since CBC 2.19.0.
    /// </summary>
    /// <returns>Whether it went well</returns>
    public bool Guard(string part, System.Action action) => BossHooks.Guard(BossName, part, action);

    // ---- Presentation (#372). All optional: a boss that says nothing looks like its host. Every call is guarded like the
    // hooks. Loading an asset (a bundle, a mesh, a texture) during a match crashes the game: do it in OnMainMenu, the only
    // safe time, and keep what was loaded. ----

    /// <summary>
    /// The music while a tier of the boss is on the map, in place of its host's: the name of a sound file in your mod without its ending,
    /// <c>MyBossTheme</c> for <c>MyBossTheme.ogg</c>. It is played again when it is over, at the volume the player has set. Null, the
    /// default, keeps the host's music. <see cref="BossContext.ChangeMusic"/> changes it along the way. Since CBC 2.19.0: set
    /// <see cref="MinCbcVersion"/> when you override it.
    /// </summary>
    public virtual string? Music(int tier, bool elite) => null;

    /// <summary>
    /// The sprite (a texture GUID, e.g. <c>ModContent.GetTextureGUID&lt;YourMod&gt;("Portrait")</c>) for the boss's portrait in
    /// the Boss Creator, the tier picker and the end screens, or null for the host's. The mod's own textures need its own
    /// mod type to be found, which is why the boss gives the GUID.
    /// </summary>
    public virtual string? PortraitSprite(bool elite) => null;

    /// <summary>The sprite for the small icon on the boss panel in a match, or null for the host's; the host has one for both</summary>
    public virtual string? HudIconSprite(bool elite) => null;

    /// <summary>
    /// Puts the boss's own look on the map and switches the host's boss effects off (<c>context.Effects</c>); return true. Return
    /// false, the default, to have the host's effects shown as for the game's own boss. Called now and then while the
    /// boss is the one the map shows, not once, so check what is already there.
    /// </summary>
    public virtual bool ShowMapLook(BossMapContext context) => false;

    /// <summary>Takes the boss's map look away, also when it isn't showing: it is called for every boss that isn't the one the map shows</summary>
    public virtual void HideMapLook()
    {
    }

    /// <summary>
    /// Once per frame of the game's update while a match has this boss in it, for visuals that don't belong to the
    /// simulation. Return true while the boss still has something on screen to put away: it then gets frames after the match
    /// too, with <c>InMatch</c> false, until it returns false. Keep it cheap and don't allocate: it is timed per boss. One
    /// that throws 60 frames in a row isn't called again in that match.
    /// </summary>
    public virtual bool OnUpdate(BossFrameContext context) => false;

    /// <summary>The main menu is up, which is the only safe time to load a bundle, a mesh or a texture. Called for every added boss.</summary>
    public virtual void OnMainMenu()
    {
    }

    /// <summary>The defeat screen opened with this boss on it. CBC has put the boss's name and portrait on it already.</summary>
    public virtual void OnDefeatScreen(BossScreenContext context)
    {
    }

    /// <summary>The victory screen opened with this boss on it. CBC has put the boss's name and portrait on it already.</summary>
    public virtual void OnVictoryScreen(BossScreenContext context)
    {
    }

    /// <summary>
    /// What the mod calls the boss for this run. Not stored anywhere, and not the same in the next run: only
    /// <see cref="BossName"/> is.
    /// </summary>
    public BossType Boss => registered ?? throw new InvalidOperationException($"{BossName} is not registered as a boss");

    /// <summary>Whether the boss was added: its name and tables were fine, and no other boss had the name</summary>
    public bool IsRegistered => registered != null;

    /// <summary>
    /// Why the boss was not added, as the log says it, or null: while it is added, and before CBC has looked at it
    /// </summary>
    public string? RegistrationProblem { get; private set; }

    private BossType? registered;

    /// <summary>
    /// Whether a bloon's model id is one of this boss's tiers, like "MyBossElite3", and which one. False for other bosses'
    /// models, for bloons this boss owns, and when the boss isn't registered.
    /// </summary>
    public bool TryParseModelId(string? id, out bool elite, out int tier)
    {
        if (registered is { } own && BossRegistry.Default.ParseModelId(id) is { } parsed && parsed.Boss.Id == own)
        {
            (elite, tier) = (parsed.Elite, parsed.Tier);
            return true;
        }

        (elite, tier) = (false, 0);
        return false;
    }

    /// <summary>The model id of this boss's tier, like "MyBossElite3"</summary>
    public string ModelId(bool elite, int tier) => BossOptions.BossIdOf(Boss, elite, tier);

    /// <summary>
    /// The model id of the <see cref="Host"/>'s tier in the game, for a boss that makes its models from the host's
    /// </summary>
    public string HostModelId(bool elite, int tier) => BossOptions.BossIdOf(Host, elite, tier);

    /// <summary>
    /// The skull thresholds of a boss model as shares of its health, as it is in the match (the setup may change how many
    /// there are), or null when it has none
    /// </summary>
    public static float[]? SkullsOf(BloonModel model) => SkullModifier.GetSkulls(model);

    void IBossDefinition.SetRegistered(BossType boss)
    {
        registered = boss;
        RegistrationProblem = null;
    }

    void IBossDefinition.SetRefused(string problem) => RegistrationProblem = problem;

    string IBossDefinition.SourceName => mod?.Info?.Name ?? GetType().Assembly.GetName().Name ?? "another mod";

    /// <summary>Mod Helper registers the content; here that is putting the boss on CBC's list. Never throws.</summary>
    public sealed override void Register() => BossApi.Add(this);

    /// <summary>
    /// Adds the boss's models to a game model, once. By default each tier is the host's model of the same tier with the
    /// tables' health and speed (<see cref="CreateModels"/>); a boss that makes its own models, with their own
    /// behaviours, overrides this and adds them with <see cref="AddModel"/>. It runs on the game's own model and in every
    /// custom match, whether or not the boss is in it, so it adds models and changes nothing else: what a match with the boss
    /// is to change goes in <see cref="ChangeMatchModel"/>.
    /// </summary>
    /// <returns>How many models were added</returns>
    public virtual int AddToGameModel(GameModel gameModel)
    {
        var added = 0;
        foreach (var model in CreateModels(gameModel)) added += AddModel(gameModel, model);
        return added;
    }

    /// <summary>The models <see cref="AddToGameModel"/> adds: the host's, with this boss's id, health and speed</summary>
    protected virtual IEnumerable<BloonModel> CreateModels(GameModel gameModel)
    {
        foreach (var elite in new[] {false, true})
        {
            for (var tier = 1; tier <= CbcApi.Tiers; tier++)
            {
                var id = BossOptions.BossIdOf(Boss, elite, tier);
                var source = BossOptions.BossIdOf(Host, elite, tier);
                if (gameModel.DoesBloonExist(id) || !gameModel.DoesBloonExist(source)) continue;

                var model = gameModel.GetBloon(source).Clone().Cast<BloonModel>();
                model.id = id;
                model.name = id;
                model._name = id;
                model.baseId = BossName;
                var speed = (elite ? EliteTierSpeed : TierSpeed)[tier - 1];
                model.maxHealth = (elite ? EliteTierHealth : TierHealth)[tier - 1];
                model.speed = speed;
                model.speedFrames = speed / 60f;
                yield return model;
            }
        }
    }

    /// <summary>Adds a bloon model to the game model if it isn't there yet</summary>
    /// <returns>1 when it was added, 0 when the game model had it</returns>
    public static int AddModel(GameModel gameModel, BloonModel model)
    {
        if (gameModel.bloonsByName.ContainsKey(model.id)) return 0;
        gameModel.bloons = gameModel.bloons.AddTo(model);
        gameModel.AddChildDependant(model);
        gameModel.bloonsByName[model.id] = model;
        return 1;
    }
}
