using System;
using CustomBossChallenge.Config;
using CustomBossChallenge.Creator;
using CustomBossChallenge.Menus;
using HarmonyLib;
using Il2CppAssets.Scripts.Models.ServerEvents;
using Il2CppAssets.Scripts.Unity.UI_New.ChallengeEditor;
using Il2CppAssets.Scripts.Unity.UI_New.DailyChallenge;
using Object = UnityEngine.Object;

namespace CustomBossChallenge.Patches;

/// <summary>
/// Shows the Boss section and Play button only while the Challenge Editor is used as the Boss Creator
/// </summary>
[HarmonyPatch(typeof(ChallengeEditor), nameof(ChallengeEditor.Open))]
internal static class ChallengeEditor_Open
{
    [HarmonyPostfix]
    internal static void Postfix(ChallengeEditor __instance)
    {
        // After a custom game the game returns to the editor it was started from: carry on in the Boss Creator
        if (!BossMode.Active && BossEditorSection.IsBossEditor(__instance)) BossMode.Resume();
        if (BossMode.Active) BossMode.OnEditorOpened();

        BossEditorSection.Show(__instance, BossMode.Active);
    }
}

/// <summary>
/// The editor's Undo goes back to the model it was opened with; the boss options go back with it. Going back is one
/// step for Ctrl+Z, so the changes can be brought back.
/// </summary>
[HarmonyPatch(typeof(ChallengeEditor), nameof(ChallengeEditor.Undo))]
internal static class ChallengeEditor_Undo
{
    [HarmonyPrefix]
    internal static void Prefix(ChallengeEditor __instance) => BossHistory.RecordSetup(__instance);

    [HarmonyPostfix]
    internal static void Postfix(ChallengeEditor __instance)
    {
        if (!BossMode.Active || __instance.dcm == null) return;

        BossMode.Options = BossMode.OpenedOptions;
        // The setup it was opened with has nothing remembered for the tabs (#166)
        BossEditorSection.Current?.ForgetAdvanced();
        BossEditorSection.Current?.Load(__instance.dcm, BossMode.Options);
    }
}

[HarmonyPatch(typeof(ChallengeEditor), nameof(ChallengeEditor.ApplyDcmSettingsToUI))]
internal static class ChallengeEditor_ApplyDcmSettingsToUI
{
    [HarmonyPostfix]
    internal static void Postfix(ChallengeEditor __instance)
    {
        if (!BossMode.Active) return;
        BossEditorSection.Current?.Load(__instance.dcm, BossMode.Options);
    }
}

/// <summary>
/// The vanilla editor rebuilds parts of its model from the UI, which would drop the boss values
/// </summary>
[HarmonyPatch(typeof(ChallengeEditor), nameof(ChallengeEditor.ApplyUiSettingsToDCM))]
internal static class ChallengeEditor_ApplyUiSettingsToDCM
{
    [HarmonyPostfix]
    internal static void Postfix(ChallengeEditor __instance)
    {
        if (!BossMode.Active || __instance.dcm == null) return;
        BossEditorSection.Current?.Save(__instance.dcm);
    }
}

/// <summary>
/// The editor's Random button also randomizes the boss options, and keeps the rest playable as a boss game
/// </summary>
[HarmonyPatch(typeof(ChallengeEditor), nameof(ChallengeEditor.Randomize))]
internal static class ChallengeEditor_Randomize
{
    [HarmonyPrefix]
    internal static void Prefix(ChallengeEditor __instance) => BossHistory.RecordSetup(__instance);

    [HarmonyPostfix]
    internal static void Postfix(ChallengeEditor __instance)
    {
        if (!BossMode.Active || __instance.dcm == null) return;

        __instance.ApplyUiSettingsToDCM();
        // The random setup is a new one: what the tabs remembered was the old one's (#166)
        BossEditorSection.Current?.ForgetAdvanced();
        // Random keeps the mode: Advanced gets a boss per tier, Standard one boss
        BossMode.Options = BossRandomizer.Randomize(__instance.dcm, BossEditorSection.UnsupportedModes, BossMode.Options.Mixed);

        // A random setup is no longer the example it may have started from, and gets a name that describes it. A name
        // the player typed is theirs and stays.
        if (BossMode.IsDefaultName(__instance.dcm.name) || ExampleSetups.Named(__instance.dcm.name) != null)
        {
            __instance.dcm.name = BossMode.RandomName(BossMode.Options, __instance.dcm);
            if (__instance.chalName != null) __instance.chalName.text = __instance.dcm.name;
        }

        __instance.ApplyDcmSettingsToUI();
    }
}

[HarmonyPatch(typeof(ChallengeEditor), nameof(ChallengeEditor.Clear))]
internal static class ChallengeEditor_Clear
{
    [HarmonyPrefix]
    internal static void Prefix(ChallengeEditor __instance) => BossHistory.RecordSetup(__instance);

    [HarmonyPostfix]
    internal static void Postfix(ChallengeEditor __instance)
    {
        if (!BossMode.Active) return;

        // The vanilla reset doesn't know about the boss values in the model. Like a new setup: the first boss,
        // Bloonarius, with its default challenge name.
        BossEditorSection.ResetBossValues(__instance);
        BossEditorSection.Current?.ForgetAdvanced();
        __instance.dcm.name = BossMode.DefaultName(BossMode.Options.Boss);
        if (__instance.chalName != null) __instance.chalName.text = __instance.dcm.name;
        BossEditorSection.Current?.Load(__instance.dcm, BossMode.Options);
    }
}

/// <summary>
/// Leaving the Boss Creator saves the setup and goes straight back, instead of on to the challenge preview
/// </summary>
[HarmonyPatch(typeof(ChallengeEditor), nameof(ChallengeEditor.OverrideClose))]
internal static class ChallengeEditor_OverrideClose
{
    [HarmonyPrefix]
    internal static bool Prefix(ChallengeEditor __instance, ref bool __result)
    {
        // After Play the editor stays on the menu stack in boss configuration; closing it then must not run the
        // vanilla draft handling on the boss setup either
        if (!BossMode.Active && !BossEditorSection.IsBossEditor(__instance)) return true;

        // Esc in a text field only cancels its edit, with the keyboard frame shown it only takes the frame away, and in
        // one of the editor's own panels it closes that panel, not the whole Boss Creator
        if (BossMode.Active && (BossCreatorKeys.EscapeEndsFocus() || ClosePanel(__instance)))
        {
            __result = true;
            return false;
        }

        if (BossMode.Active)
        {
            __instance.ApplyUiSettingsToDCM();
            BossMode.Exit();
        }

        BossEditorSection.Hide(__instance);
        __result = false;
        return false;
    }

    /// <summary>
    /// Closes the editor's open panel (tower restrictions, tower select, map select or modifiers), if any
    /// </summary>
    internal static bool ClosePanel(ChallengeEditor editor)
    {
        if (editor.towerRestrictionMenu != null && editor.towerRestrictionMenu.activeInHierarchy)
            editor.TowerRestrictionBackClicked();
        else if (editor.towerSelectObject != null && editor.towerSelectObject.activeInHierarchy)
            editor.CloseTowerSelect();
        else if (editor.mapSelectPanel != null && editor.mapSelectPanel.gameObject.activeInHierarchy)
            editor.CloseMapSelect();
        else if (editor.modifierSettings != null && editor.modifierSettings.gameObject.activeInHierarchy)
            editor.modifierSettings.CloseEditPopup();
        else
            return false;

        return true;
    }

    /// <summary>
    /// Whether one of the editor's panels that <see cref="ClosePanel"/> closes is open
    /// </summary>
    internal static bool OpenPanel(ChallengeEditor editor) =>
        editor.towerRestrictionMenu != null && editor.towerRestrictionMenu.activeInHierarchy ||
        editor.towerSelectObject != null && editor.towerSelectObject.activeInHierarchy ||
        editor.mapSelectPanel != null && editor.mapSelectPanel.gameObject.activeInHierarchy ||
        editor.modifierSettings != null && editor.modifierSettings.gameObject.activeInHierarchy;
}

/// <summary>
/// The Boss Creator's All Fortified button among the editor's modifiers shows and sets the challenge's value; the game
/// only knows its own modifiers
/// </summary>
[HarmonyPatch(typeof(ChallengeEditorModifierSettings), nameof(ChallengeEditorModifierSettings.ApplyDCMtoUI))]
[OptionalPatch]
internal static class ChallengeEditorModifierSettings_ApplyDCMtoUI
{
    [HarmonyPostfix]
    internal static void Postfix(ChallengeEditorModifierSettings __instance, DailyChallengeModel dcm) =>
        FortifiedModifier.Show(__instance, dcm);
}

[HarmonyPatch(typeof(ChallengeEditorModifierSettings), nameof(ChallengeEditorModifierSettings.ApplyUIToDCM))]
[OptionalPatch]
internal static class ChallengeEditorModifierSettings_ApplyUIToDCM
{
    [HarmonyPostfix]
    internal static void Postfix(ChallengeEditorModifierSettings __instance, DailyChallengeModel dcm)
    {
        FortifiedModifier.Save(__instance, dcm);
        // The warnings before Play look at the modifiers too
        BossEditorSection.Current?.RulesChanged();
    }
}

/// <summary>
/// The game's Round Set choice (December 2026) replaces the whole round set a game plays, which the boss event rounds
/// are merged over and moved to the tiers, and a share code can't hold it. Until the Boss Creator picks round sets
/// itself (#360) the row is hidden there; <see cref="ConfigApplier.ClearRoundSetChoice"/> makes sure a choice made
/// elsewhere never plays. What the game asked for is kept, so the plain Challenge Editor gets the row back.
/// </summary>
[OptionalPatch]
[HarmonyPatch(typeof(ChallengePayloadsPanel), nameof(ChallengePayloadsPanel.ShowRoundSetRow))]
internal static class ChallengePayloadsPanel_ShowRoundSetRow
{
    /// <summary>Whether the game last asked to show the row, per panel</summary>
    private static readonly System.Collections.Generic.Dictionary<IntPtr, bool> Asked = new();

    [HarmonyPrefix]
    internal static void Prefix(ChallengePayloadsPanel __instance, ref bool __0)
    {
        Asked[__instance.Pointer] = __0;
        if (HiddenIn(__instance)) __0 = false;
    }

    /// <summary>Hides or brings back the row in every panel of <paramref name="editor"/></summary>
    internal static void Refresh(ChallengeEditor editor)
    {
        foreach (var panel in editor.GetComponentsInChildren<ChallengePayloadsPanel>(true))
        {
            if (HiddenIn(panel)) panel.ShowRoundSetRow(false);
            else if (Asked.TryGetValue(panel.Pointer, out var show)) panel.ShowRoundSetRow(show);
        }
    }

    private static bool HiddenIn(ChallengePayloadsPanel panel)
    {
        var editor = panel.GetComponentInParent<ChallengeEditor>(true);
        return editor != null ? BossEditorSection.IsShowing(editor) : BossMode.Active;
    }
}
