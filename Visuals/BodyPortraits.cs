using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BTD_Mod_Helper;
using BTD_Mod_Helper.Api.Internal;
using BTD_Mod_Helper.Extensions;
using CustomBossChallenge.Config;
using Il2CppAssets.Scripts.Data.Boss;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CustomBossChallenge.Visuals;

/// <summary>
/// The host's pictures in the colours a boss gave its body (<see cref="BodyPainter"/>), for one without pictures of its own: in the
/// Boss Creator, the boss panel and everywhere else a boss is shown. Made at the main menu, once for the session.
/// </summary>
internal static class BodyPortraits
{
    /// <summary>How long the game gets to load a picture, in seconds</summary>
    private const float Timeout = 20;

    private static readonly Dictionary<(string Sprite, byte[] Ramp), string> Ready = new();
    private static readonly HashSet<(string Sprite, byte[] Ramp)> Asked = new();

    /// <summary>The name of the painted picture, or null while there is none: the host's own is shown then</summary>
    internal static string? Of(BossType boss, bool elite, string hostSprite) =>
        BodyModels.PictureOf(boss, elite) ?? (BodyColours.Of(BossList.Name(boss), elite) is { } ramp ? Ready.GetValueOrDefault((hostSprite, ramp)) : null);

    /// <summary>At the main menu: makes those that are missing</summary>
    internal static void Prepare()
    {
        foreach (var boss in BossList.All)
        {
            if (!BossList.IsModBoss(boss)) continue;
            foreach (var elite in new[] {false, true})
            {
                if (BodyColours.Of(BossList.Name(boss), elite) is not { } ramp || BodyModels.PictureOf(boss, elite) != null) continue;
                var host = BossList.Host(boss);
                foreach (var sprite in new[] {Menus.BossEditorSection.Portrait(host, elite), BossHud.HudIcon(host, elite)})
                {
                    if (Asked.Add((sprite, ramp))) MelonCoroutines.Start(Make(sprite, ramp, $"{BossList.Name(boss)}{(elite ? "Elite" : "")}"));
                }
            }
        }
    }

    private static IEnumerator Make(string sprite, byte[] ramp, string name)
    {
        // The game loads a picture for an image, also for one that isn't shown
        var holder = new GameObject("CustomBossPortrait");
        Object.DontDestroyOnLoad(holder);
        var image = holder.AddComponent<Image>();
        image.enabled = false;
        image.SetSprite(sprite);
        var until = Time.realtimeSinceStartup + Timeout;
        while (holder != null && (image.sprite == null || image.sprite.texture == null) && Time.realtimeSinceStartup < until) yield return null;

        try
        {
            if (holder == null || image.sprite == null || image.sprite.texture == null)
            {
                ModHelper.Warning<CustomBossChallenge>($"The picture {sprite} for {name} didn't load, so it has its host's colours");
                yield break;
            }

            var part = image.sprite.textureRect;
            var texture = BodyPainter.Paint(image.sprite.texture, part, ramp, false);
            Ready[(sprite, ramp)] = AsSprite(texture, $"Painted{name}{sprite}");
        }
        catch (Exception e)
        {
            ModHelper.Warning<CustomBossChallenge>($"Couldn't paint the picture of {name}: {e.Message}");
        }
        finally
        {
            if (holder != null) Object.Destroy(holder);
        }
    }

    /// <summary>Gives the game a picture under a name of its own, which is what is shown for it. A name is used once: the game keeps the picture.</summary>
    internal static string AsSprite(Texture2D texture, string name)
    {
        // Letters and digits only: the game reads the brackets of "Ui[Name]" as a part of an atlas
        var id = $"CustomBossChallenge-{string.Concat(name.Where(char.IsLetterOrDigit))}";
        texture.name = id;
        ResourceHandler.AddTexture(id, texture);
        return $"Ui[{id}]";
    }

    /// <summary>How many there are, for tests</summary>
    internal static int Count => Ready.Count;
}
