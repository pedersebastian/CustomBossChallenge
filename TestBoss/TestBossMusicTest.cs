using System.Collections;
using CustomBossChallenge.Api;
using CustomBossChallenge.Api.Testing;
using UnityEngine;

namespace CustomBossChallenge.TestBoss;

/// <summary>
/// The boss's own music: it plays when the tier comes and starts over when it is out, changes from a hook, goes back to the map's with the
/// boss, and a tier without one has the host's
/// </summary>
public class TestBossMusicTest : ToolkitTestBase
{
    protected override IEnumerator RunWithBoss()
    {
        // StartMatch lets the test boss forget what the last test set
        yield return StartMatch(tiers: 3, beforeStart: () =>
            TestBossFull.Track = (tier, elite) => tier switch {2 => null, 3 => "NoSuchTrack", _ => elite ? "TestBossRage" : "TestBossTheme"});
        yield return WaitFor(() => MusicPlaying == "TestBossTheme", "The boss's own", 10);

        // It is three seconds long. The tests are run without sound, where nothing gets anywhere in the track.
        var audio = Il2CppAssets.Scripts.Unity.Game.instance.audioFactory;
        Assert(audio.musicAudioSource.loop, "It starts over when it is out");
        AssertNear(audio.musicFactory.currentTrackLength, 3, 0.1f, "The game knows how long it is");
        yield return new WaitForSecondsRealtime(4);
        AssertEquals(MusicPlaying, "TestBossTheme", "It goes on");

        // From a hook
        yield return InHook(c =>
        {
            Assert(c.ChangeMusic("TestBossRage"), "It changes");
            Assert(!c.ChangeMusic("Nothing"), "One it hasn't got");
        });
        yield return WaitFor(() => MusicPlaying == "TestBossRage", "The other one", 10);
        yield return InHook(c => Assert(c.ChangeMusic(null), "Back"));
        yield return WaitFor(() => MusicPlaying == "TestBossTheme", "The one it came with", 10);
        yield return InHook(c => c.ChangeMusic("TestBossRage"));

        yield return BeatBoss();
        yield return WaitFor(() => MusicPlaying == null, "The map's again", 10);
        yield return WaitFor(() => !audio.musicAudioSource.clip.name.Contains("TestBoss"), "It is the map's that is heard", 10);
        yield return InHook(c => Assert(!c.ChangeMusic("TestBossRage"), "Without a boss"));

        // The host's for a tier without, and for one with a name that isn't there
        yield return SpawnTier(2);
        const string host = "MusicBossBloonarius";
        yield return WaitFor(() => MusicPlaying == host, "The host's", 10);
        yield return InHook(c => Assert(c.ChangeMusic("TestBossRage"), "A tier with the host's can change too"));
        yield return WaitFor(() => MusicPlaying == "TestBossRage", "Its own", 10);
        yield return InHook(c => Assert(c.ChangeMusic(null), "Back to the host's"));
        yield return WaitFor(() => MusicPlaying == host, "The host's again", 10);
        yield return BeatBoss();
        yield return WaitFor(() => MusicPlaying == null, "The map's", 10);
        yield return SpawnTier(3);
        yield return WaitFor(() => MusicPlaying == host, "The host's in place of one that isn't there", 10);
        yield return ToMainMenu();
        AssertEquals(MusicPlaying, null, "The menu");

        // A boss that is on the map already in a continued game
        yield return StartMatch(tiers: 1, beforeStart: () => TestBossFull.Track = (_, elite) => elite ? "TestBossRage" : "TestBossTheme");
        yield return SaveRound();
        yield return ContinueSavedGame();
        yield return WaitFor(() => MusicPlaying == "TestBossTheme", "The boss's own in a continued game", 10);
        yield return InHook(c => Assert(c.ChangeMusic("TestBossRage"), "It changes there too"));
        yield return WaitFor(() => MusicPlaying == "TestBossRage", "The other one in a continued game", 10);
        yield return ToMainMenu();

        // The Elite boss's
        yield return StartBossGame(new BossTestSetup(Boss.Boss) {Elite = true, Tiers = 1, SpawnRounds = [40], FirstRound = 39, Lives = 50000, BossHealth = 10});
        yield return SpawnTier(1);
        yield return WaitFor(() => MusicPlaying == "TestBossRage", "The Elite boss's", 10);
        yield return ToMainMenu();
    }
}
