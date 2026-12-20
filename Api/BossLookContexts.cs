using Il2CppAssets.Scripts.Data.Boss;
using UnityEngine;
using UnityEngine.UI;

namespace CustomBossChallenge.Api;

// What a boss's presentation hooks are given (#372): CBC's own objects, reused from call to call, so read what is needed
// during the call and don't keep them.

/// <summary>One frame of the game's update, for a boss that has a match or has something left to put away</summary>
public sealed class BossFrameContext
{
    /// <summary>The boss the hook is for</summary>
    public BossType Boss { get; internal set; }

    /// <summary>Whether a match with this boss in it is on. False for the frames after it, while the boss still says it is busy.</summary>
    public bool InMatch { get; internal set; }

    /// <summary>The setup of the match, or null when none is on</summary>
    public BossSetup? Setup { get; internal set; }

    /// <summary>
    /// The tier of this boss on the map as of the last simulation frame, or 0 when it isn't there: another boss's tier,
    /// between tiers, before the first frame of a match, and after it
    /// </summary>
    public int Tier { get; internal set; }

    /// <summary>Whether that tier is Elite; false when <see cref="Tier"/> is 0</summary>
    public bool Elite { get; internal set; }
}

/// <summary>The map the boss's look goes on</summary>
public sealed class BossMapContext
{
    /// <summary>The boss the hook is for</summary>
    public BossType Boss { get; internal set; }

    /// <summary>The map's root</summary>
    public Transform Map { get; internal set; } = null!;

    /// <summary>The boss effects the game put on the map: the boss's look takes their place and switches them off</summary>
    public GameObject[] Effects { get; internal set; } = [];

    /// <summary>The end of the name of the effects that follow the track</summary>
    public string TrackSuffix { get; internal set; } = "";
}

/// <summary>The game's defeat or victory screen, which shows this boss</summary>
public sealed class BossScreenContext
{
    /// <summary>The boss the hook is for</summary>
    public BossType Boss { get; internal set; }

    /// <summary>Whether the screen shows the boss's Elite</summary>
    public bool Elite { get; internal set; }

    /// <summary>The screen's object, to find or add what the boss wants on it</summary>
    public GameObject Screen { get; internal set; } = null!;

    /// <summary>The boss's picture on the screen, which CBC has already given the boss's portrait</summary>
    public Image? Icon { get; internal set; }
}
