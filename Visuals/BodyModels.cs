using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BTD_Mod_Helper;
using CustomBossChallenge.Api;
using CustomBossChallenge.Config;
using CustomBossChallenge.Visuals.Models;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Simulation.Bloons;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CustomBossChallenge.Visuals;

/// <summary>
/// Shows a boss mod's own model (<see cref="ModCustomBoss.BodyModel"/>) in place of its host's body. The model is an object of its own
/// that follows the boss, and not a part of the game's display: the game uses a display again for the next bloon, and takes it away the
/// moment the boss is beaten, when the model still has its end to play. The host's body is kept from being drawn with
/// <c>forceRenderingOff</c>, which its animations leave alone.
/// </summary>
internal static class BodyModels
{
    internal const string RootName = "CustomBossBody";

    /// <summary>The animations CBC plays by itself, for a model that has them</summary>
    internal const string Idle = "Idle", Spawn = "Spawn", Skull = "Skull", Death = "Death";

    /// <summary>
    /// The host's body is looked through for parts to hide in each of a display's first frames, while the game puts it together, and then
    /// every so many: it takes a third of a millisecond, and the game seldom adds one later
    /// </summary>
    private const int SettleFrames = 30, HideEvery = 15;

    private sealed record Loaded(string File, BodyMeshes? Meshes, string? Picture = null);

    private static int pictures;

    /// <summary>A model on the map</summary>
    private sealed class Shown
    {
        public Bloon Bloon = null!;
        public string Id = "";
        public BossType Boss;
        public int Tier;
        public float Size;
        public BodyMeshes Meshes = null!;
        public GlbPlayer Player = null!;
        public readonly HashSet<int> Off = [];
        public GameObject? Root;
        public Transform[] Parts = [];
        public readonly List<GlbModel.Pose?> Posed = [];
        public long Frame;

        /// <summary>The host's body, what of it is hidden, and for how many frames it has been there</summary>
        public IntPtr Display;
        public GameObject? Body;
        public readonly List<Renderer> Hidden = [];
        public int Frames;

        /// <summary>Beaten: it plays its end where it was</summary>
        public bool Ends;
    }

    private static readonly Dictionary<(BossType Boss, bool Elite), Loaded> Models = new();
    private static readonly List<Shown> Bosses = [];

    /// <summary>The model of a boss, or null when it has none that could be read</summary>
    internal static BodyMeshes? Of(BossType boss, bool elite) => Models.GetValueOrDefault((boss, elite))?.Meshes;

    /// <summary>The picture of a boss's model, for its portrait and icon, or null</summary>
    internal static string? PictureOf(BossType boss, bool elite) => Models.GetValueOrDefault((boss, elite))?.Picture;

    /// <summary>What was wrong with a boss's model, or null</summary>
    internal static string? Problem(BossType boss, bool elite) => Problems.GetValueOrDefault((boss, elite));

    private static readonly Dictionary<(BossType, bool), string> Problems = new();

    /// <summary>The model on the map for a boss, for tests: its object, what goes round and what plays over it</summary>
    internal static (GameObject? Root, string? Loop, string? Playing)? Now(BossType boss) =>
        Bosses.FindLast(shown => shown.Boss == boss) is { } shown ? (shown.Root, shown.Player.Looping, shown.Player.Playing) : null;

    /// <summary>At the main menu: makes the models that aren't made, or whose boss names another file now</summary>
    internal static void Prepare()
    {
        foreach (var boss in BossList.All)
        {
            if (!BossList.IsModBoss(boss) || BossApi.DefinitionOf(boss) is not { } mod) continue;
            foreach (var elite in new[] {false, true})
            {
                string? file = null;
                BossHooks.Guard(mod.BossName, "BodyModel", () => file = elite ? mod.EliteBodyModel : mod.BodyModel);
                if (Tried.Contains((boss, elite)) || Models.GetValueOrDefault((boss, elite))?.File == file) continue;
                if (file == null) Forget(boss, elite);
                else if (elite && Models.GetValueOrDefault((boss, false)) is { } same && same.File == file) Set(boss, true, same, Problem(boss, false));
                else
                {
                    using var stream = mod.OpenEmbedded(file);
                    if (stream == null) Set(boss, elite, new Loaded(file, null), $"{file} isn't in the mod");
                    else
                    {
                        using var bytes = new MemoryStream();
                        stream.CopyTo(bytes);
                        Load(mod, elite, file, bytes.ToArray());
                    }
                }
            }
        }
    }

    /// <summary>Makes a model of a file, in place of the one the boss has; only at the main menu</summary>
    /// <returns>What is wrong with it, or null</returns>
    internal static string? Load(ModCustomBoss boss, bool elite, string file, byte[] bytes)
    {
        try
        {
            var meshes = new BodyMeshes(boss.BossName, GlbFile.Read(bytes));
            string? picture = null;
            BossHooks.Guard(boss.BossName, "picture of its model",
                () => picture = BodyPortraits.AsSprite(ModelPicture.Take(meshes), $"Model{boss.BossName}{++pictures}"));
            Set(boss.Boss, elite, new Loaded(file, meshes, picture), null);
            return null;
        }
        catch (Exception e)
        {
            Set(boss.Boss, elite, new Loaded(file, null), e.Message);
            ModHelper.Warning<CustomBossChallenge>($"{boss.BossName} looks like its host, as its model {file} can't be shown. {e.Message}");
            return e.Message;
        }
    }

    /// <summary>The same with a file on the disk, which stays until the game is closed, whatever the boss says</summary>
    internal static string? Try(ModCustomBoss boss, bool elite, string path)
    {
        try
        {
            var problem = Load(boss, elite, path, File.ReadAllBytes(path));
            Tried.Add((boss.Boss, elite));
            return problem;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return e.Message;
        }
    }

    /// <summary>What the mod says counts again</summary>
    internal static void Reset(ModCustomBoss boss, bool elite)
    {
        if (!Tried.Remove((boss.Boss, elite))) return;
        Forget(boss.Boss, elite);
        Prepare();
    }

    private static readonly HashSet<(BossType, bool)> Tried = [];

    /// <summary>Gives any boss a model, or takes it away with null, for tests; only at the main menu</summary>
    internal static void Give(BossType boss, bool elite, GlbModel? model)
    {
        if (model == null) Forget(boss, elite);
        else Set(boss, elite, new Loaded("", new BodyMeshes(BossList.Name(boss), model)), null);
    }

    private static void Set(BossType boss, bool elite, Loaded model, string? problem)
    {
        Forget(boss, elite);
        Models[(boss, elite)] = model;
        if (problem != null) Problems[(boss, elite)] = problem;
    }

    private static void Forget(BossType boss, bool elite)
    {
        Problems.Remove((boss, elite));
        if (!Models.Remove((boss, elite), out var old) || old.Meshes == null) return;
        // The normal and the Elite boss may share it
        if (Models.Values.All(model => model.Meshes != old.Meshes)) old.Meshes.Dispose();
    }

    /// <summary>The model of the boss that is on the map, made ready the first time; its object comes with the host's body</summary>
    private static Shown? Meet(Bloon? bloon)
    {
        if (Models.Count == 0 || bloon is not {IsDestroyed: false} || bloon.bloonModel?.id is not { } id) return null;
        var there = Bosses.FindLast(shown => !shown.Ends && shown.Bloon.Pointer == bloon.Pointer);
        if (there != null && there.Id == id) return there;
        // The game uses a boss's place in memory again for the next one
        if (there != null) Remove(there);
        if (BossRegistry.Default.ParseModelId(id) is not { } parsed || Of(parsed.Boss.Id, parsed.Elite) is not { } meshes) return null;
        var player = new GlbPlayer(meshes.Model, Idle);
        if (player.Play(Spawn)) Started(parsed.Boss.Id, Spawn);
        var shown = new Shown
        {
            Bloon = bloon, Id = id, Boss = parsed.Boss.Id, Tier = parsed.Tier, Meshes = meshes, Player = player, Size = SizeOf(parsed.Boss.Id, parsed.Elite), Frame = Frame
        };
        Bosses.Add(shown);
        return shown;
    }

    private static float SizeOf(BossType boss, bool elite)
    {
        var size = ModCustomBoss.DefaultBodyModelSize;
        if (BossApi.DefinitionOf(boss) is { } mod) BossHooks.Guard(mod.BossName, "BodyModelSize", () => size = mod.BodyModelSize(elite));
        return size > 0 && float.IsFinite(size) ? size : ModCustomBoss.DefaultBodyModelSize;
    }

    private static long Frame => InGame.instance?.bridge?.Simulation is { } sim ? (long) sim.time.elapsed : 0;

    internal static bool Play(Bloon? boss, string animation)
    {
        if (Meet(boss) is not { } shown || !shown.Player.Play(animation)) return false;
        Started(shown.Boss, shown.Player.Playing ?? animation);
        return true;
    }

    /// <summary>The animations that were started, the last ones last, for tests: a short one is over before a test looks</summary>
    internal static readonly List<(BossType Boss, string Animation)> Log = [];

    private static void Started(BossType boss, string animation)
    {
        if (Log.Count >= 100) Log.RemoveAt(0);
        Log.Add((boss, animation));
    }

    internal static bool Loop(Bloon? boss, string? animation) => Meet(boss)?.Player.Loop(animation) == true;

    internal static bool Show(Bloon? boss, string part, bool on)
    {
        if (Meet(boss) is not { } shown || shown.Meshes.Model.IndexOf(part) is not (>= 0 and var index)) return false;
        if (on) shown.Off.Remove(index);
        else shown.Off.Add(index);
        if (shown.Root != null) shown.Parts[index].gameObject.SetActive(on);
        return true;
    }

    /// <summary>The boss is beaten: a model with an end plays it where it is now</summary>
    internal static void Defeated(Bloon boss)
    {
        if (Bosses.FindLast(shown => !shown.Ends && shown.Bloon.Pointer == boss.Pointer) is not {Root: not null} shown) return;
        if (!shown.Player.Play(Death, true)) return;
        shown.Ends = true;
        Started(shown.Boss, Death);
    }

    /// <summary>Last in every frame, when the game has moved the boss</summary>
    internal static void Update()
    {
        if (Models.Count == 0) return;
        if (!CustomBossState.IsActive || InGame.instance?.bridge?.Simulation is not { } sim)
        {
            Clear();
            return;
        }

        Meet(sim.map?.spawner?.bossBloonManager?.CurrentBoss);
        var frame = Frame;
        for (var i = Bosses.Count - 1; i >= 0; i--)
        {
            var shown = Bosses[i];
            var gone = shown.Bloon.IsDestroyed || shown.Bloon.WasCollected;
            if (shown.Ends ? shown.Player.Ended : gone)
            {
                Remove(shown);
                continue;
            }

            if (!gone) Follow(shown);
            // The host's body falls apart for a moment after the boss is gone, and isn't seen then either
            else if (shown.Body == null || !shown.Body.activeInHierarchy) GiveBack(shown);
            shown.Player.Advance(Math.Clamp((frame - shown.Frame) / 60f, 0, 1));
            shown.Frame = frame;
            if (shown.Root != null) Pose(shown);
        }
    }

    /// <summary>Puts the model where the boss is, and hides the host's body</summary>
    private static void Follow(Shown shown)
    {
        var graphic = shown.Bloon.GetUnityDisplayNode();
        if (graphic == null || BossPresentation.MapRoot() is not { } map) return;
        if (graphic.Pointer != shown.Display)
        {
            GiveBack(shown);
            // Of a boss that still plays its end, when the game has put the next one in it
            foreach (var other in Bosses.Where(other => other.Display == graphic.Pointer).ToArray()) GiveBack(other);
            (shown.Display, shown.Body, shown.Frames) = (graphic.Pointer, graphic.gameObject, 0);
        }

        if (shown.Root == null) Build(shown, map);
        if (shown.Frames++ < SettleFrames || shown.Frames % HideEvery == 0) Hide(shown, graphic.gameObject);
        // It stays where it was beaten
        if (shown.Ends) return;
        var at = graphic.transform;
        var root = shown.Root!.transform;
        root.SetPositionAndRotation(at.position, at.rotation);
        root.localScale = Vector3.one * (shown.Size / shown.Meshes.Width * TierLook.Scale(shown.Tier) / Mathf.Max(0.0001f, map.lossyScale.x));
        var on = graphic.gameObject.activeInHierarchy;
        if (shown.Root.activeSelf != on) shown.Root.SetActive(on);
        if (Camera.main is not { } camera) return;
        var (front, toViewer) = (root.forward, -camera.transform.forward);
        front.y = toViewer.y = 0;
        if (front.sqrMagnitude < 1e-6f || toViewer.sqrMagnitude < 1e-6f) return;
        shown.Meshes.Light(ToonShade.StepOf(Vector3.SignedAngle(toViewer, front, Vector3.up), BodyMeshes.LightSteps));
    }

    /// <summary>
    /// Keeps the host's body from being drawn. What towers put on a boss (glue, fire, a sticky bomb) hangs under an object of its own and
    /// stays, as does the light CBC puts round tiers 6 to 10.
    /// </summary>
    private static void Hide(Shown shown, GameObject body)
    {
        foreach (var renderer in body.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer.forceRenderingOff || renderer.name == TierLookApplier.AuraName || IsOverlay(renderer.transform, body.transform)) continue;
            renderer.forceRenderingOff = true;
            shown.Hidden.Add(renderer);
        }
    }

    private static bool IsOverlay(Transform part, Transform body)
    {
        for (var at = part; at != null && at != body; at = at.parent)
        {
            if (at.name.EndsWith("Overlays")) return true;
        }

        return false;
    }

    private static void Build(Shown shown, Transform map)
    {
        var root = new GameObject(RootName) {layer = map.gameObject.layer};
        root.transform.SetParent(map, false);
        shown.Root = root;
        var model = shown.Meshes.Model;
        shown.Parts = new Transform[model.Parts.Count];
        MaterialPropertyBlock? line = null;
        if (TierLook.HasLook(shown.Tier))
        {
            var color = TierLook.Color(BossList.Name(shown.Boss), shown.Tier);
            line = new MaterialPropertyBlock();
            line.SetColor("_BaseColor", new Color(color.R, color.G, color.B));
        }

        for (var i = 0; i < shown.Parts.Length; i++)
        {
            var part = new GameObject(model.Parts[i].Name) {layer = root.layer};
            part.transform.SetParent(model.Parts[i].Parent >= 0 ? shown.Parts[model.Parts[i].Parent] : root.transform, false);
            shown.Parts[i] = part.transform;
            shown.Posed.Add(null);
            if (shown.Off.Contains(i)) part.SetActive(false);
            if (shown.Meshes.Parts[i] is not { } mesh) continue;
            part.AddComponent<MeshFilter>().sharedMesh = mesh.Mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = mesh.Materials;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (line != null && mesh.Line >= 0) renderer.SetPropertyBlock(line, mesh.Line);
        }
    }

    /// <summary>Moves the parts that have moved: each is a call into the game, and most stand still</summary>
    private static void Pose(Shown shown)
    {
        for (var i = 0; i < shown.Parts.Length; i++)
        {
            var pose = shown.Player.Poses[i];
            if (shown.Posed[i] == pose) continue;
            shown.Posed[i] = pose;
            var part = shown.Parts[i];
            part.localPosition = new Vector3(pose.Position.X, pose.Position.Y, pose.Position.Z);
            part.localRotation = new Quaternion(pose.Rotation.X, pose.Rotation.Y, pose.Rotation.Z, pose.Rotation.W);
            part.localScale = new Vector3(pose.Scale.X, pose.Scale.Y, pose.Scale.Z);
        }
    }

    /// <summary>The host's body can be drawn again: the game uses it for another bloon</summary>
    private static void GiveBack(Shown shown)
    {
        foreach (var renderer in shown.Hidden)
        {
            if (renderer != null) renderer.forceRenderingOff = false;
        }

        shown.Hidden.Clear();
        (shown.Display, shown.Body) = (IntPtr.Zero, null);
    }

    private static void Remove(Shown shown)
    {
        GiveBack(shown);
        if (shown.Root != null) Object.Destroy(shown.Root);
        Bosses.Remove(shown);
    }

    internal static void Clear()
    {
        for (var i = Bosses.Count - 1; i >= 0; i--) Remove(Bosses[i]);
    }
}
