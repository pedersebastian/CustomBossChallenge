using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CustomBossChallenge.Config;
using CustomBossChallenge.Creator;
using CustomBossChallenge.Menus;
using CustomBossChallenge.Persistence;
using HarmonyLib;
using Il2CppAssets.Scripts;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Unity;
using Il2CppAssets.Scripts.Unity.Menu;
using Il2CppAssets.Scripts.Unity.UI_New;
using Il2CppAssets.Scripts.Unity.UI_New.ChallengeEditor;
using Il2CppAssets.Scripts.Unity.UI_New.DailyChallenge;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CustomBossChallenge.Tests;

/// <summary>
/// The whole Boss Creator flow in the real Challenge Editor: the boss section edits the setup and the editor's
/// model, leaving saves the setup without touching the player's own editor draft, the normal editor shows no boss
/// section, and Play starts the custom game
/// </summary>
public class BossCreatorTest : CustomBossTest
{
    private string folder = "";

    protected override IEnumerator Run()
    {
        folder = TempFolder;
        try
        {
            yield return EditSetup();
            yield return ShareCodes();
            yield return SavedSetups();
            yield return RecentSetups();
            yield return ResetAndUndo();
            yield return NormalEditorHasNoBossSection();
            yield return PlayLaunchesTheGame();
        }
        finally
        {
            Menus.Clipboard.Reset();
        }
    }

    private IEnumerator EditSetup()
    {
        var userDraft = Game.Player.Data.challengeEditorModel;

        BossMode.Enter();
        ChallengeEditor? editor = null;
        yield return WaitForEditor(e => editor = e);
        Assert(BossMode.Active, "Boss mode is not active");

        // Undo goes back to the setup the editor was opened with, boss options included
        var opened = BossMode.Options;
        var openedCash = editor!.dcm.startRules.cash;
        editor.dcm.startRules.cash = 1234;
        editor.ApplyDcmSettingsToUI();
        editor.Randomize();
        BossEditorSection.Current!.BossButtons[opened.Boss == BossType.Vortex ? BossType.Lych : BossType.Vortex].Button.onClick.Invoke();
        Assert(BossMode.Options != opened, "The boss options must have changed before Undo");
        editor.Undo();
        yield return null;
        AssertEquals(editor.dcm.startRules.cash, openedCash, "Undo must restore the editor's own values");
        AssertEquals(BossMode.Options, opened, "Undo must restore the boss options");

        // Esc (the menu's Back) in one of the editor's panels closes that panel, not the whole Boss Creator
        yield return BackClosesPanel(editor!.TowerRestrictionClicked, () => editor.towerRestrictionMenu, "Tower Restrictions");
        yield return BackClosesPanel(editor.TowerSelectClicked, () => editor.towerSelectObject, "Add towers");
        yield return BackClosesPanel(editor.MapSelectClicked, () => editor.mapSelectPanel.gameObject, "Map select");
        yield return MapPickerHasNoBossMedals(editor);
        yield return BackClosesPanel(editor.modifierSettings.OpenEditPopup, () => editor.modifierSettings.gameObject, "Modifiers");

        var section = AssertNotNull(BossEditorSection.Current, "No boss section")!;
        Assert(section.Section.activeInHierarchy, "The boss section is hidden");
        Assert(section.Play.activeInHierarchy, "The Play button is hidden");
        // LayoutTest checks this on other screen formats too
        var play = LayoutChecks.ScreenRect(section.Play.GetComponentInChildren<Button>());
        var reset = LayoutChecks.ScreenRect(editor!.transform.Find("Reset")!.GetComponentInChildren<Button>());
        Assert(!LayoutChecks.Overlap(play, reset),
            $"Play ({LayoutChecks.Describe(play)}) overlaps Reset ({LayoutChecks.Describe(reset)})");
        // The game's bosses, and the installed mods' (#363)
        AssertEquals(section.BossButtons.Count, Config.BossList.Available.Count(), "Boss buttons");
        yield return BossInfos(section);
        AssertEquals(editor!.chalName.text, BossMode.DefaultName(BossType.Bloonarius), "Default challenge name");
        // The end round always follows the last tier, so the editor's own field is hidden
        Assert(!editor.endRound.gameObject.activeSelf, "The Boss Creator shows the End Round field");
        Assert(!editor.endRound.transform.parent.Find("EndRoundLbl").gameObject.activeSelf, "The Boss Creator shows the End Round label");
        // The game's Round Set choice would replace the rounds the boss event rounds go into (#360)
        foreach (var panel in editor.GetComponentsInChildren<ChallengePayloadsPanel>(true))
        {
            Assert(panel.roundSetDropdown == null || !panel.roundSetDropdown.gameObject.activeInHierarchy,
                "The Boss Creator shows the game's Round Set choice");
        }

        // Every boss option explains itself through an info button
        var infoButtons = 0;
        foreach (var info in section.Section.GetComponentsInChildren<Button>(true))
        {
            if (info.name == EditorRows.InfoName) infoButtons++;
        }
        // 23 with the Recently Played row (#261) and the Last Game's Bosses row (#270), hidden until a game with Random tiers
        AssertEquals(infoButtons, 23, "Info buttons in the boss section");

        section.Tiers.Row.transform.Find($"Image/{EditorRows.InfoName}").GetComponent<Button>().onClick.Invoke();
        Il2CppAssets.Scripts.Unity.UI_New.Popups.Popup? popup = null;
        yield return WaitFor(() => (popup = Il2CppAssets.Scripts.Unity.UI_New.Popups.PopupScreen.instance.GetFirstActivePopup()) != null,
            "Opening the info popup");
        Assert(popup!.body.Shows(Texts.BossTiersInfo.T()), $"Info popup text: {popup.body.Shown()}");
        popup.TryHidePop();
        yield return new WaitForSecondsRealtime(1);

        AssertEquals(section.MaxParagons.Value, section.MaxParagons.Slider.maxValue, "Max paragons must default to unlimited");
        AssertEquals(editor.dcm.maxParagons, ParagonMath.NoLimit, "No paragon limit in a new setup");

        section.BossButtons[BossType.Vortex].Button.onClick.Invoke();
        section.Elite.SetChecked(true, true);
        section.BossSpeed.Slider.value = 150;
        section.BossHealth.DragTo(300);
        // All Fortified is among the editor's own modifiers, first in the excluded list
        var modifiers = AssertNotNull(FortifiedModifier.Settings(editor), "No modifier settings")!;
        var fortified = AssertNotNull(FortifiedModifier.Find(modifiers), "No All Fortified modifier")!;
        AssertEquals(fortified.transform.parent.Pointer, modifiers.excludedContainer.Pointer, "All Fortified starts excluded");
        AssertEquals(fortified.transform.GetSiblingIndex(), 0, "All Fortified comes first");
        // Also after the editor shows a model that turns it on and off again (Undo, Randomize, loading a setup)
        editor.dcm.bloonModifiers.allFortified = true;
        editor.ApplyDcmSettingsToUI();
        AssertEquals(fortified.transform.parent.Pointer, modifiers.includedContainer.Pointer, "All Fortified shown as included");
        editor.dcm.bloonModifiers.allFortified = false;
        editor.ApplyDcmSettingsToUI();
        AssertEquals(fortified.transform.parent.Pointer, modifiers.excludedContainer.Pointer, "All Fortified shown as excluded");
        AssertEquals(fortified.transform.GetSiblingIndex(), 0, "All Fortified comes first after showing a model");
        foreach (var label in fortified.GetComponentsInChildren<TMP_Text>(true))
        {
            AssertEquals(label.Shown(), ScreenText.Plain(Texts.AllFortified.T()), "All Fortified label");
        }
        modifiers.OpenEditPopup();
        yield return new WaitForSecondsRealtime(1);
        // The panels grow by a row, so all nine modifiers fit without scrolling
        var scrollArea = modifiers.excludedContainer.parent.parent.GetComponent<RectTransform>();
        var excludedSlots = modifiers.excludedContainer.GetComponent<RectTransform>();
        Assert(FortifiedModifier.ExtraHeight(modifiers) > 0, "The modifier panels must grow");
        Assert(scrollArea.rect.height >= excludedSlots.rect.height - 1,
            $"All excluded modifiers must fit: area {scrollArea.rect.height}, modifiers {excludedSlots.rect.height}");
        fortified.Select();
        // The game looks the title up itself (titleLocKey): shaped like the mod's own texts in Arabic (#292)
        Assert(modifiers.descriptionTitle.ShowsExactly(ScreenText.Plain(Texts.AllFortified.T())),
            $"All Fortified info title: '{modifiers.descriptionTitle.Shown()}', expected '{ScreenText.Plain(Texts.AllFortified.T())}'");
        fortified.includeToggle.isOn = true;
        yield return new WaitForSecondsRealtime(0.5f);
        AssertEquals(fortified.transform.parent.Pointer, modifiers.includedContainer.Pointer, "All Fortified moves to included");
        modifiers.FillMsbLists();
        Assert(modifiers.includedMSB.Contains(fortified), "All Fortified is listed as included");
        modifiers.CloseEditPopup();
        yield return new WaitForSecondsRealtime(0.5f);
        section.MaxParagons.Slider.value = 1;
        section.Tiers.Slider.value = 7;
        section.SpeedPerTier.Slider.value = 20;
        section.HealthPerTier.Slider.value = 50;
        section.SkullMode.Dropdown.value = (int) SkullMode.EvenlySpaced;
        section.SkullCount.Slider.value = 5;
        section.SpawnRounds.InputField.text = "30, 50";
        section.SpawnRounds.InputField.onEndEdit.Invoke("30, 50");
        yield return null;

        AssertEquals(editor.chalName.text, BossMode.DefaultName(BossType.Vortex, BossMode.Options.Elite), "The name must follow the boss");
        // The tier preview shows every tier with its round, speed and health, colored against the normal game and marked
        // with ▲ or ▼, so it doesn't rely on colour (issue #18)
        var cards = section.Strip.Cards;
        AssertEquals(cards.Count(card => card.Panel.gameObject.activeSelf), 7, "Tier cards shown");
        AssertEquals(cards[0].Round.Text.text, "R30", "Round of tier 1");
        AssertEquals(cards[0].Speed.Text.text, $"×1.5{TierStrip.HigherMark}", "Speed of tier 1 (Boss Speed 150 %)");
        AssertEquals(cards[0].Health.Text.text, $"125k{TierStrip.HigherMark}", "Health of Elite Vortex tier 1 at 300 %");
        AssertEquals(cards[2].Speed.Text.text, $"×2.1{TierStrip.HigherMark}", "Speed of tier 3 (+20 % per tier)");
        AssertEquals(cards[6].Speed.Text.text, $"×3.3{TierStrip.HigherMark}", "Speed of tier 7");
        var tier7 = Game.instance.model.GetBloon("VortexElite5").maxHealth * TierMath.ExtraTierFactor(7) * TierMath.HealthFactor(7, 50);
        // The game's text may put a space before the unit
        AssertEquals(string.Concat(cards[6].Health.Text.text.Where(c => !char.IsWhiteSpace(c))),
            TierStrip.FormatHealth(Math.Min(tier7, TierMath.MaxModelHealth(3)) * 3) + TierStrip.HigherMark,
            $"Health of tier 7 (shown '{cards[6].Health.Text.text}')");
        // With 7 cards there is room for the values at full size; they only shrink on narrower cards
        foreach (var text in new[] { cards[6].Speed, cards[6].Health })
        {
            text.Text.ForceMeshUpdate();
            // A pixel too high shrinks it a hair in some languages (Arabic: 53.3 of 54), which nobody sees
            Assert(text.Text.fontSize >= text.Text.fontSizeMax * 0.97f,
                $"Size of '{text.Text.Shown()}' on 7 cards: {text.Text.fontSize} of {text.Text.fontSizeMax} in {text.Text.font?.name}, " +
                $"needs {text.Text.preferredWidth:0} of {text.Text.rectTransform.rect.width:0} wide, {text.Text.preferredHeight:0} of {text.Text.rectTransform.rect.height:0} high");
        }

        // The game's font must have the mark, or it shows as a box (▼ is ▲ turned around)
        Assert(cards[0].Speed.Text.font.HasCharacter(TierStrip.HigherMark[0], true, false), "The tier preview's font has ▲");

        // A tier above the game's limit is held to it, with a line under the cards saying so
        section.BossHealth.DragTo(2000);
        section.HealthPerTier.Slider.value = 200;
        section.Tiers.Slider.value = 10;
        // The game's text may put a space before the unit
        AssertEquals(string.Concat(cards[9].Health.Text.text.Where(c => !char.IsWhiteSpace(c))), $"2B{TierStrip.HigherMark}",
            "Health of tier 10, capped like in the game");
        var capLine = WarningLine(section, SetupWarning.HealthCapped);
        Assert(capLine != null && capLine.Text.Shows("2B"), $"The cap line shows the game's limit: {capLine?.Text.Shown()}");
        AssertStripHeight(section, "The strip grows for the warning lines");
        // With 10 narrow cards, the values and their marks still fit inside each card
        for (var i = 0; i < 10; i++)
        {
            var cardWidth = cards[i].Panel.RectTransform.rect.width;
            foreach (var text in new[] { cards[i].Speed, cards[i].Health })
            {
                text.Text.ForceMeshUpdate();
                var shown = text.Text.textBounds.size.x;
                Assert(shown <= cardWidth, $"Tier {i + 1}: '{text.Text.Shown()}' is {shown:0} wide on a card {cardWidth:0} wide");
            }
        }
        section.BossHealth.DragTo(300);
        section.HealthPerTier.Slider.value = 50;
        section.Tiers.Slider.value = 3;
        Assert(WarningLine(section, SetupWarning.HealthCapped) == null, "The cap line is hidden while no tier reaches the cap");
        AssertStripHeight(section, "The strip shrinks back without the cap line");
        yield return WarningsBeforePlay(editor!, section);
        section.Tiers.Slider.value = 7;
        AssertEquals(cards[0].Speed.Text.color, TierStrip.Higher, "Faster than the normal game is orange");
        section.BossSpeed.Slider.value = 50;
        AssertEquals(cards[0].Speed.Text.text, $"×0.5{TierStrip.LowerMark}", "The preview follows Boss Speed");
        AssertEquals(cards[0].Speed.Text.color, TierStrip.Lower, "Slower than the normal game is blue");
        section.BossSpeed.Slider.value = 150;
        section.Elite.SetChecked(false, true);
        AssertEquals(cards[0].Health.Text.text, $"60k{TierStrip.HigherMark}", "The preview follows Elite");
        section.Elite.SetChecked(true, true);
        Assert(section.SkullCount.Row.activeSelf, "Skull count must show for evenly spaced skulls");

        // The skull preview puts a skull at every percentage, from full health on the left to none on the right
        AssertEquals(ShownSkulls(section), "83.33%, 66.67%, 50%, 33.33%, 16.67%", "Evenly spaced skulls in the preview");
        var markers = section.Skulls.Markers.Where(marker => marker.Panel.gameObject.activeSelf).ToList();
        Assert(markers.Zip(markers.Skip(1)).All(pair =>
                pair.First.Panel.RectTransform.anchoredPosition.x < pair.Second.Panel.RectTransform.anchoredPosition.x),
            "Skulls must go from left to right");
        AssertEquals(markers[2].Panel.RectTransform.anchoredPosition.x, SkullStrip.BarWidth / 2, "50 % is in the middle of the bar");
        AssertEquals(section.Skulls.Empty.Text.text, "", "No empty text while there are skulls");
        section.SkullCount.Slider.value = 0;
        AssertEquals(ShownSkulls(section), "", "No skulls in the preview");
        AssertEquals(section.Skulls.Empty.Text.Shown(), ScreenText.Plain(Texts.NoSkulls.T()), "The preview says there are no skulls");
        section.SkullCount.Slider.value = 5;

        section.SkullMode.Dropdown.value = (int) SkullMode.Custom;
        section.CustomSkulls.InputField.onEndEdit.Invoke("50, 75, 51");
        AssertEquals(ShownSkulls(section), "75%, 51%, 50%", "Custom skulls in the preview");
        var close = section.Skulls.Markers.Take(3).Select(marker => marker.Percent.RectTransform.anchoredPosition.y).ToList();
        AssertEquals(close[1], SkullStrip.TextY, "51 % far from 75 % stays on the upper line");
        AssertEquals(close[2], SkullStrip.LowerTextY, "50 % right next to 51 % goes on the lower line");
        section.CustomSkulls.InputField.onEndEdit.Invoke("75, 50, 25");

        // Vanilla shows the boss's own skulls, following the boss
        section.SkullMode.Dropdown.value = (int) SkullMode.Vanilla;
        foreach (var boss in new[] {BossType.Lych, BossType.Bloonarius, BossType.Vortex})
        {
            section.BossButtons[boss].Button.onClick.Invoke();
            var own = SkullModifier.GetSkulls(Game.instance.model.GetBloon(BossMode.Options.BossId(1)))!;
            AssertEquals(ShownSkulls(section), string.Join(", ", own.OrderByDescending(p => p).Select(SkullStrip.Format)),
                $"{boss} own skulls in the preview");
            Log($"{boss} own skulls {ShownSkulls(section)}{(section.Skulls.Tier.Text.text == "" ? "" : ", differ between tiers")}");
        }
        section.SkullMode.Dropdown.value = (int) SkullMode.EvenlySpaced;
        AssertEquals(section.SpawnRounds.InputField.text, "30, 50, 70, 90, 110, 130, 150", "Normalized spawn rounds");

        var expected = new BossOptions
        {
            Boss = BossType.Vortex, Elite = true, Tiers = 7, SpeedPerTier = 20, HealthPerTier = 50,
            SkullMode = SkullMode.EvenlySpaced, SkullCount = 5, SpawnRounds = "30, 50",
            // A new setup's (#251)
            BossEventRounds = true
        };
        AssertEquals(BossMode.Options, expected, "Options from the boss section");

        // The two round sliders show the typed rounds, and fill them in evenly when moved
        AssertEquals(section.FirstSpawnRound.Value, 30f, "First boss round from the typed rounds");
        AssertEquals(section.RoundsBetween.Value, 20f, "Rounds between tiers from the typed rounds");
        section.FirstSpawnRound.Slider.value = 25;
        section.RoundsBetween.Slider.value = 10;
        AssertEquals(section.SpawnRounds.InputField.text, "25, 35, 45, 55, 65, 75, 85", "Spawn rounds from the sliders");
        AssertEquals(section.Strip.Cards[1].Round.Text.text, "R35", "Round of tier 2 from the sliders");
        section.SpawnRounds.InputField.onEndEdit.Invoke("30, 50");
        AssertEquals(BossMode.Options, expected, "Typed rounds replace the sliders' rounds");

        editor.ApplyUiSettingsToDCM();
        var dcm = editor.dcm;
        Assert(Approximately(dcm.bloonModifiers.bossSpeedMultiplier, 1.5f), "Boss speed in the editor's model");
        Assert(Approximately(dcm.bloonModifiers.healthMultipliers.boss, 3), "Boss health in the editor's model");
        Assert(dcm.bloonModifiers.allFortified, "All fortified in the editor's model");
        AssertEquals(dcm.maxParagons, 1, "Max paragons in the editor's model");

        section.BossSpeed.Show(100);
        editor.ApplyDcmSettingsToUI();
        AssertEquals(section.BossSpeed.Value, 150f, "The section must show the model's boss speed");

        // Loading a setup with another boss also follows it in the name, unless the player named the challenge
        editor.chalName.text = "My boss";
        section.Load(editor.dcm, BossMode.Options with {Boss = BossType.Lych});
        AssertEquals(editor.chalName.text, "My boss", "A loaded boss must keep the player's own name");
        editor.chalName.text = BossMode.DefaultName(BossType.Vortex, BossMode.Options.Elite);
        section.Load(editor.dcm, BossMode.Options with {Boss = BossType.Lych});
        AssertEquals(editor.chalName.text, BossMode.DefaultName(BossType.Lych, BossMode.Options.Elite), "The name must follow a loaded boss");
        section.BossButtons[BossType.Vortex].Button.onClick.Invoke();
        AssertEquals(editor.chalName.text, BossMode.DefaultName(BossType.Vortex, BossMode.Options.Elite), "The name must follow the boss back");

        // The name says Elite, and follows the Elite box too
        Assert(BossMode.Options.Elite, "Elite is on here");
        AssertEquals(editor.chalName.text, BossMode.DefaultName(BossType.Vortex, true), "The name of an Elite boss");
        section.Elite.SetChecked(false, true);
        AssertEquals(editor.chalName.text, BossMode.DefaultName(BossType.Vortex), "The name must follow Elite off");
        section.Elite.SetChecked(true, true);
        AssertEquals(editor.chalName.text, BossMode.DefaultName(BossType.Vortex, true), "The name must follow Elite on");
        editor.chalName.text = "My boss";
        section.Elite.SetChecked(false, true);
        AssertEquals(editor.chalName.text, "My boss", "Elite must keep the player's own name");
        section.Elite.SetChecked(true, true);
        editor.chalName.text = editor.dcm.name = BossMode.DefaultName(BossType.Vortex, true);

        Object.FindObjectOfType<CommonForegroundScreen>().backBtn.onClick.Invoke();
        yield return WaitFor(() => !BossMode.Active && MenuManager.instance.GetCurrentMenu()?.GetIl2CppType().Name != nameof(ChallengeEditor),
            "Leaving the Boss Creator");

        var draft = Game.Player.Data.challengeEditorModel;
        Assert(draft == null && userDraft == null || draft != null && userDraft != null && draft.Pointer == userDraft.Pointer,
            "The player's own Challenge Editor draft was replaced");

        Assert(BossMode.Store.TryLoad(out var saved, out var savedDcm), "The setup was not saved");
        AssertEquals(saved, expected, "Saved options");
        Assert(Approximately(savedDcm!.bloonModifiers.bossSpeedMultiplier, 1.5f), "Saved boss speed");
        AssertEquals(savedDcm.maxParagons, 1, "Saved max paragons");
        yield return ToMainMenu();
    }

    /// <summary>
    /// Copy puts the setup on the clipboard, and Paste loads a shared setup after asking, or explains what is wrong
    /// </summary>
    private IEnumerator ShareCodes()
    {
        var clipboard = "";
        Clipboard.Read = () => clipboard;
        Clipboard.Write = text => clipboard = text;

        BossMode.Enter();
        ChallengeEditor? editor = null;
        yield return WaitForEditor(e => editor = e);
        var section = BossEditorSection.Current!;
        var mine = BossMode.Options;

        section.CopyCode.Button.onClick.Invoke();
        Il2CppAssets.Scripts.Unity.UI_New.Popups.Popup popup = null!;
        yield return WaitForPopup(p => popup = p);
        Assert(popup.body.Shows(clipboard.Length.ToString()), $"Copied popup: {popup.body.Shown()}");
        yield return ClosePopup(popup, true);
        var myCode = clipboard;
        Assert(SetupCode.TryDecode(myCode, out var copied, out var copiedDcm, out _), $"Copied code: {myCode}");
        AssertEquals(copied, mine, "Copied options");
        AssertEquals(copiedDcm!.maxParagons, 1, "Copied max paragons");

        // The popup's other button swaps the code for a link to it on the website
        section.CopyCode.Button.onClick.Invoke();
        yield return WaitForPopup(p => popup = p);
        yield return ClosePopup(popup, false);
        yield return WaitForPopup(p => popup = p);
        Assert(popup.body.Shows(Texts.LinkCopied.T()), $"Link popup: {popup.body.Shown()}");
        yield return ClosePopup(popup, true);
        AssertEquals(clipboard, CodeFormat.Link(myCode), "Copied link");
        Assert(SetupCode.TryDecode(clipboard, out var linked, out _, out _) && linked == mine, $"Copied link: {clipboard}");

        // A setup from someone else
        var theirs = new BossOptions {Boss = BossType.Lych, Tiers = 3};
        var theirDcm = Il2CppAssets.Scripts.Models.ServerEvents.DailyChallengeModel.CreateDefaultEditorModel();
        theirDcm.name = "Shared Lych";
        theirDcm.map = "Logs";
        theirDcm.bloonModifiers.bossSpeedMultiplier = 2.5f;
        clipboard = SetupCode.Encode(theirs, theirDcm);

        // Cancel keeps the current setup
        section.PasteCode.Button.onClick.Invoke();
        yield return WaitForPopup(p => popup = p);
        Assert(popup.body.Shows("Shared Lych"), $"Paste popup: {popup.body.Shown()}");
        yield return ClosePopup(popup, false);
        AssertEquals(BossMode.Options, mine, "Cancel must keep the options");
        AssertEquals(editor!.dcm.name, BossMode.DefaultName(BossType.Vortex, BossMode.Options.Elite), "Cancel must keep the challenge");

        // Load replaces it, in the section, the editor and the saved setup
        section.PasteCode.Button.onClick.Invoke();
        yield return WaitForPopup(p => popup = p);
        yield return ClosePopup(popup, true);
        AssertEquals(BossMode.Options, theirs, "Loaded options");
        Assert(BossMode.Dcm != null && editor.dcm.Pointer == BossMode.Dcm.Pointer, "The editor must edit the loaded setup");
        AssertEquals(editor.dcm.name, "Shared Lych", "Loaded challenge name");
        AssertEquals(editor.dcm.map, "Logs", "Loaded map");
        AssertEquals(section.BossSpeed.Value, 250f, "Loaded boss speed shown");
        AssertEquals(section.Tiers.Value, 3f, "Loaded tiers shown");
        AssertEquals(section.MaxParagons.Value, section.MaxParagons.Slider.maxValue, "Loaded max paragons shown");
        Assert(BossMode.Store.TryLoad(out var saved, out _) && saved == theirs, "The loaded setup was not saved");

        // A link to a setup, as Discord shows it, loads like the code itself
        var linkedSetup = theirs with {Tiers = 4};
        clipboard = $"<{CodeFormat.Link(SetupCode.Encode(linkedSetup, theirDcm))}>";
        section.PasteCode.Button.onClick.Invoke();
        yield return WaitForPopup(p => popup = p);
        yield return ClosePopup(popup, true);
        AssertEquals(BossMode.Options, linkedSetup, "Loaded from a link");
        theirs = linkedSetup;

        // A broken code and one from a newer version explain themselves
        clipboard = "not a code";
        section.PasteCode.Button.onClick.Invoke();
        yield return WaitForPopup(p => popup = p);
        Assert(popup.body.Shows(Texts.CodeInvalid.T()), $"Invalid code popup: {popup.body.Shown()}");
        yield return ClosePopup(popup, true);
        clipboard = "CBC9:abc";
        section.PasteCode.Button.onClick.Invoke();
        yield return WaitForPopup(p => popup = p);
        Assert(popup.body.Shows(Texts.CodeTooNew.T()), $"Newer code popup: {popup.body.Shown()}");
        yield return ClosePopup(popup, true);
        AssertEquals(BossMode.Options, theirs, "A bad code must not change the setup");

        // The editor's Random button randomizes the boss options too, into a setup that can be played
        var random = BossRandomizer.Random;
        BossRandomizer.Random = new System.Random(7);
        try
        {
            var before = BossMode.Options;
            for (var i = 0; i < 10 && BossMode.Options == before; i++)
            {
                editor.randomBtn.onClick.Invoke();
                yield return new WaitForSecondsRealtime(0.5f);
            }

            Assert(BossMode.Options != before, "Random must change the boss options");
            AssertEquals(section.Tiers.Value, (float) BossMode.Options.Tiers, "Random tiers shown");
            AssertEquals(section.SpeedPerTier.Value, (float) BossMode.Options.SpeedPerTier, "Random speed per tier shown");
            AssertEquals(section.HealthPerTier.Value, (float) BossMode.Options.HealthPerTier, "Random health per tier shown");
            AssertEquals(section.SkullMode.Dropdown.value, (int) BossMode.Options.SkullMode, "Random skull mode shown");
            AssertEquals(FortifiedModifier.Find(FortifiedModifier.Settings(editor))!.includeToggle.isOn,
                editor.dcm.bloonModifiers.allFortified, "Random All Fortified shown among the modifiers");
            editor.ApplyUiSettingsToDCM();
            AssertEquals(BossEditorSection.PlayProblem(editor.dcm, BossMode.Options), null, "A random setup must be playable");
            Assert(Approximately(editor.dcm.bloonModifiers.bossSpeedMultiplier, section.BossSpeed.Value / 100f),
                "Random boss speed shown");

            // A random setup that stands out gets a name that describes it (issue #62)
            editor.chalName.text = editor.dcm.name = BossMode.DefaultName(BossMode.Options);
            for (var i = 0; i < 30 && !RandomNames.IsGenerated(editor.chalName.text); i++)
            {
                editor.randomBtn.onClick.Invoke();
                yield return new WaitForSecondsRealtime(0.2f);
            }

            var generated = editor.chalName.text;
            Assert(RandomNames.IsGenerated(generated), $"Random must describe a setup that stands out: {generated}");
            AssertEquals(editor.dcm.name, generated, "The describing name is the challenge's");
            Assert(RandomNames.Fits(generated, BossMode.NameTraits(BossMode.Options, editor.dcm)),
                $"{generated} must describe the random setup");
            Assert(BossMode.IsDefaultName(generated), "A describing name is one the Boss Creator gave");

            // Changing the boss still follows a describing name: it stays when it still fits, or is made up again
            var other = BossMode.Options.Boss == BossType.Lych ? BossType.Vortex : BossType.Lych;
            section.BossButtons[other].Button.onClick.Invoke();
            var followed = editor.chalName.text;
            var traits = BossMode.NameTraits(BossMode.Options, editor.dcm);
            Assert(RandomNames.Fits(followed, traits) || followed == BossMode.DefaultName(BossMode.Options),
                $"After a new boss the name must describe the setup: {followed}");

            // A name the player typed is theirs, also after Random
            editor.chalName.text = editor.dcm.name = "My random boss";
            editor.randomBtn.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.2f);
            AssertEquals(editor.chalName.text, "My random boss", "Random must keep the player's own name");
        }
        finally
        {
            BossRandomizer.Random = random;
        }

        // Back to the setup from before, for the rest of the test
        clipboard = myCode;
        section.PasteCode.Button.onClick.Invoke();
        yield return WaitForPopup(p => popup = p);
        yield return ClosePopup(popup, true);
        AssertEquals(BossMode.Options, mine, "Options pasted back");
        AssertEquals(editor.dcm.maxParagons, 1, "Max paragons pasted back");

        Object.FindObjectOfType<CommonForegroundScreen>().backBtn.onClick.Invoke();
        yield return WaitFor(() => !BossMode.Active, "Leaving the Boss Creator");
        yield return ToMainMenu();
    }

    /// <summary>
    /// Saving setups by the challenge's name, loading one back after asking, and deleting one
    /// </summary>
    private IEnumerator SavedSetups()
    {
        BossMode.Enter();
        ChallengeEditor? editor = null;
        yield return WaitForEditor(e => editor = e);
        var section = BossEditorSection.Current!;
        Il2CppAssets.Scripts.Unity.UI_New.Popups.Popup popup = null!;
        editor!.ApplyUiSettingsToDCM();
        var before = SetupCode.Encode(BossMode.Options, editor.dcm);

        // Without saved setups the list has only the examples, and the first one is picked: it can be loaded, not deleted
        var examples = ExampleSetups.All.Count;
        AssertEquals(section.SavedList.Dropdown.options.Count, examples, "Only the examples in the list");
        AssertEquals(section.SelectedExample, ExampleSetups.All[0], "The first example is picked");
        AssertEquals(section.SelectedSetup, null, "No saved setup picked");
        Assert(section.LoadSetup.Button.interactable && !section.DeleteSetup.Button.interactable, "Load, but no Delete");

        // Save stores the setup under the challenge's name
        section.BossButtons[BossType.Lych].Button.onClick.Invoke();
        section.Tiers.Slider.value = 4;
        editor.chalName.text = "My Lych";
        var lych = BossMode.Options;
        section.SaveSetup.Button.onClick.Invoke();
        yield return WaitForPopup(p => popup = p);
        Assert(popup.body.Shows("My Lych"), $"Saved popup: {popup.body.Shown()}");
        yield return ClosePopup(popup, true);
        Assert(BossMode.Saved.Contains("My Lych"), "The setup was not saved under the challenge's name");
        AssertEquals(section.SelectedSetup, "My Lych", "The saved setup is picked");
        Assert(section.LoadSetup.Button.interactable && section.DeleteSetup.Button.interactable, "Load and Delete work now");

        // Saving the same name again asks first; Cancel keeps the saved one
        section.Tiers.Slider.value = 6;
        section.SaveSetup.Button.onClick.Invoke();
        yield return WaitForPopup(p => popup = p);
        Assert(popup.body.Shows("My Lych"), $"Replace popup: {popup.body.Shown()}");
        yield return ClosePopup(popup, false);
        Assert(BossMode.Saved.TryLoad("My Lych", out var kept, out _, out _) && kept == lych, "Cancel must keep the saved setup");

        // A second setup
        section.BossButtons[BossType.Vortex].Button.onClick.Invoke();
        editor.chalName.text = "Speedy Vortex";
        var vortex = BossMode.Options;
        section.SaveSetup.Button.onClick.Invoke();
        yield return WaitForPopup(p => popup = p);
        yield return ClosePopup(popup, true);
        AssertEquals(string.Join(", ", BossMode.Saved.All.Select(entry => entry.Name)), "My Lych, Speedy Vortex", "Saved setups");
        AssertEquals(section.SavedList.Dropdown.options.Count, 2 + examples, "Both setups and the examples in the list");
        AssertEquals(section.SavedList.TemplatePanel.RectTransform.sizeDelta.y,
            Math.Min(BossEditorSection.SavedListHeight, (2 + examples) * section.SavedList.RectTransform.sizeDelta.y),
            "The opened list must be sized for its lines");

        // Opening the list shows both setups, and clicking one picks it
        section.SavedList.Dropdown.Show();
        yield return new WaitForSecondsRealtime(0.5f);
        var items = section.SavedList.GetComponentsInChildren<Toggle>().Where(toggle => toggle.gameObject.activeInHierarchy).ToList();
        AssertEquals(items.Count, 2 + examples, "Setups and examples in the opened list");
        Assert(items[0].GetComponent<RectTransform>().rect.height > 0, "The setups in the opened list must be visible");
        items[0].isOn = true;
        yield return new WaitForSecondsRealtime(0.5f);
        AssertEquals(section.SelectedSetup, "My Lych", "Clicked in the opened list");
        section.SavedList.Dropdown.value = 1;
        AssertEquals(section.SelectedSetup, "Speedy Vortex", "The new setup is picked");

        // Picking the first one and loading it asks first; Cancel keeps the current setup
        section.SavedList.Dropdown.value = 0;
        AssertEquals(section.SelectedSetup, "My Lych", "Picked in the list");
        section.LoadSetup.Button.onClick.Invoke();
        yield return WaitForPopup(p => popup = p);
        Assert(popup.body.Shows("My Lych") && popup.body.Shows(Texts.TierCount.T(4)), $"Load popup: {popup.body.Shown()}");
        yield return ClosePopup(popup, false);
        AssertEquals(BossMode.Options, vortex, "Cancel must keep the current setup");

        section.LoadSetup.Button.onClick.Invoke();
        yield return WaitForPopup(p => popup = p);
        yield return ClosePopup(popup, true);
        AssertEquals(BossMode.Options, lych, "Loaded options");
        AssertEquals(editor.dcm.name, "My Lych", "Loaded challenge name");
        AssertEquals(section.Tiers.Value, 4f, "Loaded tiers shown");

        // Delete asks first, then removes the setup from the list
        section.DeleteSetup.Button.onClick.Invoke();
        yield return WaitForPopup(p => popup = p);
        Assert(popup.body.Shows("My Lych"), $"Delete popup: {popup.body.Shown()}");
        yield return ClosePopup(popup, true);
        Assert(!BossMode.Saved.Contains("My Lych"), "The setup was not deleted");
        AssertEquals(section.SavedList.Dropdown.options.Count, 1 + examples, "One setup left in the list");
        AssertEquals(section.SelectedSetup, "Speedy Vortex", "The setup left is picked");

        // A damaged saved setup says so when loaded, instead of talking about the clipboard
        var store = BossMode.Saved;
        var savedFile = File.ReadAllText(store.FilePath);
        File.WriteAllText(store.FilePath, "{\"Version\":1,\"Setups\":[{\"Name\":\"Damaged\",\"Code\":\"not a code\"}]}");
        section.ShowSavedSetups();
        AssertEquals(section.SelectedSetup, "Damaged", "The damaged setup is picked");
        section.LoadSetup.Button.onClick.Invoke();
        yield return WaitForPopup(p => popup = p);
        Assert(popup.body.Shows(Texts.SetupUnreadable.T()), $"Damaged setup popup: {popup.body.Shown()}");
        yield return ClosePopup(popup, true);
        File.WriteAllText(store.FilePath, savedFile);

        // A file that can't be written tells the player, not only the log: the folder is a file here
        BossMode.Saved = new SavedSetupsStore(Path.Combine(store.FilePath, "SavedSetups.json"));
        section.SaveSetup.Button.onClick.Invoke();
        yield return WaitForPopup(p => popup = p);
        Assert(popup.body.Shows(Texts.SetupFileError.T()), $"File error popup: {popup.body.Shown()}");
        yield return ClosePopup(popup, true);
        BossMode.Saved = store;
        section.ShowSavedSetups();
        AssertEquals(section.SelectedSetup, "Speedy Vortex", "The setups are back");

        // Back to the setup from before, for the rest of the test
        Assert(SetupCode.TryDecode(before, out var beforeOptions, out var beforeDcm, out _), "The setup from before");
        BossMode.Replace(editor, beforeOptions, beforeDcm!);

        Object.FindObjectOfType<CommonForegroundScreen>().backBtn.onClick.Invoke();
        yield return WaitFor(() => !BossMode.Active, "Leaving the Boss Creator");
        yield return ToMainMenu();
    }

    /// <summary>
    /// Every boss's icon has an i that tells what the boss does with the game's own description and a tip, without
    /// picking the boss; Random has none, and the keyboard can press them (#305)
    /// </summary>
    private IEnumerator BossInfos(BossEditorSection section)
    {
        var bosses = Enum.GetValues<BossType>();
        AssertEquals(section.BossInfoButtons.Count, Config.BossList.Available.Count(boss => Texts.BossTip(boss) != null), "An i on every game boss");
        Il2CppAssets.Scripts.Unity.UI_New.Popups.Popup popup = null!;
        var picked = BossMode.Options.Boss;
        foreach (var boss in bosses)
        {
            var info = section.BossInfoButtons[boss];
            Assert(info.name == $"{EditorRows.BossInfoName}{boss}" && info.name != EditorRows.InfoName, $"Name of the i on {boss}: {info.name}");
            Assert(info.transform.parent == section.BossButtons[boss].transform, $"The i of {boss} is on its icon");
            info.Button.onClick.Invoke();
            yield return WaitForPopup(p => popup = p);
            var shown = popup.body.Shown();
            Assert(shown.Contains(boss.ToString()), $"Info of {boss}: {shown}");
            // The game's own description when it has one (its key isn't shown instead), then our tip
            Assert(!shown.Contains("InfoPanelDescription"), $"The game's text for {boss} is missing: {shown}");
            Assert(shown.Contains(Texts.BossTip(boss)!.T()), $"The tip for {boss} is missing: {shown}");
            Assert(shown.Length > Texts.BossTip(boss)!.T().Length + boss.ToString().Length + 40, $"Only the tip for {boss}: {shown}");
            yield return ClosePopup(popup, true);
            AssertEquals(BossMode.Options.Boss, picked, $"Pressing the i of {boss} must not pick it");
        }

        Assert(section.FocusStops.Any(stop => stop.Name == $"BossInfo{bosses[0]}"), "The keyboard reaches the i");
    }

    /// <summary>
    /// The Recently Played list: empty at first, newest on top without duplicates, Load asks first and is one Undo
    /// step, Save copies the setup into Saved Setups, and a damaged file reads as empty (#261)
    /// </summary>
    private IEnumerator RecentSetups()
    {
        BossMode.Enter();
        ChallengeEditor? editor = null;
        yield return WaitForEditor(e => editor = e);
        var section = BossEditorSection.Current!;
        Il2CppAssets.Scripts.Unity.UI_New.Popups.Popup popup = null!;
        var recent = BossMode.Recent;
        editor!.ApplyUiSettingsToDCM();
        var before = SetupCode.Encode(BossMode.Options, editor.dcm);

        section.ShowRecentSetups();
        AssertEquals(section.RecentSetups.Count, 0, "Nothing played yet");
        AssertEquals(section.RecentList.Dropdown.options.Count, 1, "The list says nothing was played");
        Assert(!section.LoadRecent.Button.interactable && !section.SaveRecent.Button.interactable, "Load and Save need a setup");

        // Played setups come in at the top; the same setup again moves up instead of showing twice
        section.BossButtons[BossType.Lych].Button.onClick.Invoke();
        section.Tiers.Slider.value = 4;
        editor.chalName.text = "Recent Lych";
        var lych = BossMode.Options;
        editor.ApplyUiSettingsToDCM();
        var lychCode = SetupCode.Encode(lych, editor.dcm);
        Assert(recent.Add(lych, editor.dcm), "Adding the first setup");
        section.BossButtons[BossType.Vortex].Button.onClick.Invoke();
        editor.chalName.text = "Recent Vortex";
        var vortex = BossMode.Options;
        editor.ApplyUiSettingsToDCM();
        recent.Add(vortex, editor.dcm);
        section.ShowRecentSetups();
        AssertEquals(string.Join(", ", section.RecentSetups.Select(entry => entry.Name)), "Recent Vortex, Recent Lych", "Newest first");
        AssertEquals(section.RecentList.Dropdown.options.Count, 2, "Both setups in the list");
        Assert(section.LoadRecent.Button.interactable && section.SaveRecent.Button.interactable, "Load and Save work now");
        recent.Add("Recent Lych", lychCode, DateTime.UtcNow);
        section.ShowRecentSetups();
        AssertEquals(string.Join(", ", section.RecentSetups.Select(entry => entry.Name)), "Recent Lych, Recent Vortex", "The same setup moves up");

        // No more than ten, the oldest go
        for (var i = 0; i < 12; i++) recent.Add($"Filler {i}", $"CBC1:filler{i}", DateTime.UtcNow);
        AssertEquals(recent.All.Count, RecentSetupsStore.MaxSetups, "At most ten");
        AssertEquals(recent.All[0].Name, "Filler 11", "The latest is on top");
        recent.Add(vortex, editor.dcm);
        recent.Add("Recent Lych", lychCode, DateTime.UtcNow);
        section.ShowRecentSetups();
        AssertEquals(string.Join(", ", section.RecentSetups.Take(2).Select(entry => entry.Name)), "Recent Lych, Recent Vortex", "Played again");

        // Loading asks first; Cancel keeps the current setup, and Load is one Undo step
        section.RecentList.Dropdown.value = 1;
        AssertEquals(section.SelectedRecent, 1, "Picked in the list");
        BossHistory.Clear();
        section.LoadRecent.Button.onClick.Invoke();
        yield return WaitForPopup(p => popup = p);
        Assert(popup.body.Shows("Recent Vortex"), $"Load popup: {popup.body.Shown()}");
        yield return ClosePopup(popup, false);
        AssertEquals(BossHistory.UndoCount, 0, "Cancel changes nothing");

        section.BossButtons[BossType.Phayze].Button.onClick.Invoke();
        var phayze = BossMode.Options;
        BossHistory.Clear();
        section.RecentList.Dropdown.value = 0;
        section.LoadRecent.Button.onClick.Invoke();
        yield return WaitForPopup(p => popup = p);
        Assert(popup.body.Shows("Recent Lych") && popup.body.Shows(Texts.TierCount.T(4)), $"Load popup: {popup.body.Shown()}");
        yield return ClosePopup(popup, true);
        AssertEquals(BossMode.Options, lych, "Loaded options");
        AssertEquals(editor.dcm.name, "Recent Lych", "Loaded challenge name");
        AssertEquals(BossHistory.UndoCount, 1, "Load is one Undo step");
        section.UndoButton.Button.onClick.Invoke();
        AssertEquals(BossMode.Options, phayze, "Undo goes back to the setup before Load");

        // One with a boss whose mod is gone says so and loads nothing, as a saved setup and a code do (#373)
        var vortexCode = recent.All.First(entry => entry.Name == "Recent Vortex").Code;
        BossList.Resolve("Mistbloon", out var missing);
        recent.Add("Recent Mistbloon", SetupCode.Encode(new BossOptions {Boss = missing}.Sanitized(), editor.dcm), DateTime.UtcNow);
        section.ShowRecentSetups();
        section.RecentList.Dropdown.value = 0;
        section.LoadRecent.Button.onClick.Invoke();
        yield return WaitForPopup(p => popup = p);
        Assert(popup.body.Shows(Texts.ModBossMissing.T("Mistbloon")), $"Missing boss popup: {popup.body.Shown()}");
        yield return ClosePopup(popup, true);
        AssertEquals(BossMode.Options, phayze, "A setup that can't be played isn't loaded");
        recent.Add("Recent Vortex", vortexCode, DateTime.UtcNow);
        recent.Add("Recent Lych", lychCode, DateTime.UtcNow);
        section.ShowRecentSetups();

        // Save copies it into Saved Setups under its name
        Assert(!BossMode.Saved.Contains("Recent Vortex"), "Not saved before");
        section.RecentList.Dropdown.value = 1;
        section.SaveRecent.Button.onClick.Invoke();
        yield return WaitForPopup(p => popup = p);
        Assert(popup.body.Shows("Recent Vortex"), $"Saved popup: {popup.body.Shown()}");
        yield return ClosePopup(popup, true);
        Assert(BossMode.Saved.TryLoad("Recent Vortex", out var saved, out _, out _) && saved == vortex, "Saved from the list");
        Assert(recent.All.Any(entry => entry.Name == "Recent Vortex"), "Still in the list after Save");

        // A damaged file reads as empty and the list says so, instead of failing
        var file = File.ReadAllText(recent.FilePath);
        File.WriteAllText(recent.FilePath, "{ this is not json");
        section.ShowRecentSetups();
        AssertEquals(section.RecentSetups.Count, 0, "A damaged file gives no setups");
        Assert(!section.LoadRecent.Button.interactable, "Nothing to load from a damaged file");
        File.WriteAllText(recent.FilePath, "{\"Version\":1,\"Setups\":[{\"Name\":\"Damaged\",\"Code\":\"not a code\"}]}");
        section.ShowRecentSetups();
        section.LoadRecent.Button.onClick.Invoke();
        yield return WaitForPopup(p => popup = p);
        Assert(popup.body.Shows(Texts.RecentUnreadable.T()), $"Damaged setup popup: {popup.body.Shown()}");
        yield return ClosePopup(popup, true);
        AssertEquals(section.RecentSetups.Count, 0, "A damaged setup is taken off the list");
        File.WriteAllText(recent.FilePath, file);

        // A file that can't be written never stops Play: the folder is a file here
        BossMode.Recent = new RecentSetupsStore(Path.Combine(recent.FilePath, "RecentSetups.json"));
        Assert(Throws(() => BossMode.Recent.Add(lych, editor.dcm)), "Adding to a file that can't be written throws");
        BossMode.Recent = recent;

        // Back to the setup from before, for the rest of the test
        Assert(SetupCode.TryDecode(before, out var beforeOptions, out var beforeDcm, out _), "The setup from before");
        BossMode.Replace(editor, beforeOptions, beforeDcm!);

        Object.FindObjectOfType<CommonForegroundScreen>().backBtn.onClick.Invoke();
        yield return WaitFor(() => !BossMode.Active, "Leaving the Boss Creator");
        yield return ToMainMenu();
    }

    private static bool Throws(Action action)
    {
        try
        {
            action();
            return false;
        }
        catch (IOException)
        {
            return true;
        }
    }

    private IEnumerator NormalEditorHasNoBossSection()
    {
        var model = Game.Player.Data.challengeEditorModel ??
                    Il2CppAssets.Scripts.Models.ServerEvents.DailyChallengeModel.CreateDefaultEditorModel();
        MenuManager.instance.OpenMenu(SceneNames.ChallengeEditor, model);
        yield return WaitForEditor(_ => { });

        Assert(!BossMode.Active, "Boss mode must be off in the normal editor");
        var editor = Object.FindObjectOfType<ChallengeEditor>();
        Assert(!BossEditorSection.IsShowing(editor), "The normal Challenge Editor shows the boss section");
        var play = editor.transform.Find(BossEditorSection.PlayName);
        Assert(play == null || !play.gameObject.activeSelf, "The normal Challenge Editor shows the boss Play button");
        var title = editor.transform.Find("TopInfo/Title")?.GetComponent<TMP_Text>();
        Assert(title == null || !title.ShowsExactly(BossEditorSection.Title), "The normal Challenge Editor is titled Boss Creator");
        AssertEquals(FortifiedModifier.Find(FortifiedModifier.Settings(editor)), null, "The normal Challenge Editor has the All Fortified modifier");
        AssertEquals(FortifiedModifier.ExtraHeight(FortifiedModifier.Settings(editor)!), 0f, "The normal editor's modifier panels must keep their size");
        Assert(editor.endRound.gameObject.activeSelf, "The normal Challenge Editor hides the End Round field");
        Assert(editor.endRound.transform.parent.Find("EndRoundLbl").gameObject.activeSelf, "The normal Challenge Editor hides the End Round label");
        var roundSets = editor.GetComponentsInChildren<ChallengePayloadsPanel>(true)
            .Where(panel => panel.gameObject.activeInHierarchy && panel.roundSetDropdown != null).ToList();
        Assert(roundSets.Count > 0, "The normal Challenge Editor has no Round Set choice");
        Assert(roundSets.All(panel => panel.roundSetDropdown.gameObject.activeInHierarchy),
            "The normal Challenge Editor hides the game's Round Set choice");

        // The normal editor's map picker opens as the game opens it
        editor.MapSelectClicked();
        yield return new WaitForSecondsRealtime(1);
        Assert(editor.mapSelectPanel.gameObject.activeInHierarchy, "The normal Challenge Editor's map picker did not open");
        Assert(!BossMode.Active, "Opening the map picker turned boss mode on");
        MenuManager.instance.Back();
        yield return new WaitForSecondsRealtime(1);

        MenuManager.instance.Back();
        yield return ToMainMenu();
    }

    private IEnumerator PlayLaunchesTheGame()
    {
        BossMode.Enter();
        yield return WaitForEditor(_ => { });
        Assert(BossMode.Options.Boss == BossType.Vortex, "The last setup was not loaded");

        var play = AssertNotNull(BossEditorSection.Current, "No boss section")!.Play.GetComponentInChildren<Button>();
        yield return PlayIsBlocked(play);
        var setupPlayed = BossMode.Options;
        play.onClick.Invoke();
        // Play keeps the setup on top of Recently Played (#261)
        var played = BossMode.Recent.All;
        Assert(played.Count is > 0 and <= RecentSetupsStore.MaxSetups, "Play must add a recent setup");
        Assert(RecentSetupsStore.TryLoad(played[0], out var playedOptions, out _, out _) && playedOptions == setupPlayed,
            "The setup played is on top of the list");
        yield return WaitFor(() => InGame.instance != null && InGame.instance.bridge != null, "Loading the game", 60);
        yield return new WaitForSecondsRealtime(1);

        Assert(!BossMode.Active, "Boss mode must end when the game starts");
        Assert(CustomBossState.IsActive, "The game is not a custom boss game");
        var data = InGameData.CurrentGame;
        AssertEquals(data.bossData.bossBloon, BossType.Vortex, "Boss");
        Assert(data.bossData.bossEliteMode, "Elite");
        Assert(!data.bossData.bossRankedMode, "Ranked");
        AssertEquals(data.dcModel.maxParagons, 1, "Max paragons in the game");
        AssertEquals(TierMath.FormatRounds(InGame.instance.bridge.Simulation.map.spawner.bossBloonManager.spawnRounds),
            "29, 49, 69, 89, 109, 129, 149", "Spawn rounds (the game counts rounds from 0)");
        Assert(InGame.instance.GetGameModel().DoesBloonExist("VortexElite7"), "Tier 7 model");

        // Leaving the game returns to the editor it was started from, which must still be the Boss Creator
        InGame.instance.QuitToMainMenu();
        yield return WaitForEditor(_ => { });
        Assert(BossMode.Active, "Returning from the game must continue the Boss Creator");
        var editor = Object.FindObjectOfType<ChallengeEditor>();
        Assert(BossEditorSection.IsShowing(editor), "The boss section is missing after the game");
        AssertEquals(BossMode.Options.Boss, BossType.Vortex, "Boss after the game");
        AssertEquals(BossEditorSection.Current!.Tiers.Value, 7f, "Tiers shown after the game");

        yield return ResetClearsBossOptions(editor);

        Object.FindObjectOfType<CommonForegroundScreen>().backBtn.onClick.Invoke();
        yield return ToMainMenu();
    }

    /// <summary>
    /// Play explains instead of starting a game when the mode can't be used or the boss doesn't exist
    /// </summary>
    private IEnumerator PlayIsBlocked(Button play)
    {
        var editor = Object.FindObjectOfType<ChallengeEditor>();
        var mode = editor.dcm.mode;
        // Every mode of the editor can be played since #354; a mode the list holds is refused, with its name
        foreach (var playable in new[] {"Deflation", BossOptions.ApopalypseMode})
        {
            editor.dcm.mode = playable;
            // With the first boss after the round Deflation starts on
            AssertEquals(BossEditorSection.PlayProblem(editor.dcm, BossMode.Options with {SpawnRounds = "31, 51"}), null, $"Playing {playable}");
            AssertEquals(BossEditorSection.PlayProblem(editor.dcm, BossMode.Options, [playable]), Texts.UnsupportedMode.T(playable),
                $"Playing {playable} when it is unsupported");
        }
        editor.dcm.mode = mode;
        AssertEquals(BossEditorSection.PlayProblem(editor.dcm, BossMode.Options), null, "Playing the setup");

        // A start round after the first tier's round would skip it; on it, the boss comes on the first round (#232)
        var startRound = editor.dcm.startRules.round;
        var firstSpawn = BossMode.Options.EffectiveSpawnRounds[0];
        editor.dcm.startRules.round = firstSpawn + 1;
        AssertEquals(BossEditorSection.PlayProblem(editor.dcm, BossMode.Options), Texts.StartRoundAfterBoss.T(firstSpawn + 1, firstSpawn),
            "Starting after the first tier's round");
        editor.dcm.startRules.round = firstSpawn;
        AssertEquals(BossEditorSection.PlayProblem(editor.dcm, BossMode.Options), null, "Starting on the first tier's round");

        // Without a start round of its own the game starts on the mode's, which can be after the first tier's too
        var (ownMode, ownDifficulty) = (editor.dcm.mode, editor.dcm.difficulty);
        editor.dcm.startRules.round = -1;
        (editor.dcm.mode, editor.dcm.difficulty) = (BossOptions.ChimpsMode, "Hard");
        AssertEquals(BossEditorSection.PlayProblem(editor.dcm, BossMode.Options with {SpawnRounds = "3, 23"}), Texts.StartRoundAfterBoss.T(6, 3),
            "CHIMPS starting after the first tier's round");
        AssertEquals(BossEditorSection.PlayProblem(editor.dcm, BossMode.Options with {SpawnRounds = "6, 26"}), null, "CHIMPS starting on the first tier's round");
        (editor.dcm.mode, editor.dcm.difficulty) = (ownMode, ownDifficulty);
        editor.dcm.startRules.round = startRound;

        var options = BossMode.Options;
        BossMode.Options = options with {Boss = (BossType) 99};
        yield return PlayShowsPopup(play, Texts.BossUnavailable.T(BossMode.Options.BossId(1)));
        BossMode.Options = options;
    }

    private IEnumerator PlayShowsPopup(Button play, string text)
    {
        play.onClick.Invoke();
        Il2CppAssets.Scripts.Unity.UI_New.Popups.Popup? popup = null;
        yield return WaitFor(() => (popup = Il2CppAssets.Scripts.Unity.UI_New.Popups.PopupScreen.instance.GetFirstActivePopup()) != null,
            $"Showing \"{text}\"");
        Assert(popup!.body.Shows(text), $"Popup text: {popup.body.Shown()}");
        popup.TryHidePop();
        yield return new WaitForSecondsRealtime(1);
        Assert(InGame.instance == null && BossMode.Active, "Play must not start a game it can't play");
    }

    /// <summary>
    /// The editor's reset button also resets the boss options, back to a new setup with Bloonarius
    /// </summary>
    private IEnumerator ResetClearsBossOptions(ChallengeEditor editor)
    {
        var section = BossEditorSection.Current!;
        var fortified = FortifiedModifier.Find(FortifiedModifier.Settings(editor))!;
        fortified.includeToggle.isOn = true;
        section.MaxParagons.Slider.value = 2;
        section.SkullMode.Dropdown.value = (int) SkullMode.Custom;

        // The skull field shows what it understood, and a list without valid values keeps the previous skulls
        section.CustomSkulls.InputField.text = "25,25,50";
        section.CustomSkulls.InputField.onEndEdit.Invoke("25,25,50");
        AssertEquals(section.CustomSkulls.InputField.text, "50, 25", "Skulls shown after editing");
        AssertEquals(BossMode.Options.CustomSkulls, "50, 25", "Skulls in the setup");
        section.CustomSkulls.InputField.text = "junk";
        section.CustomSkulls.InputField.onEndEdit.Invoke("junk");
        AssertEquals(section.CustomSkulls.InputField.text, "50, 25", "Skulls shown after invalid input");
        AssertEquals(BossMode.Options.CustomSkulls, "50, 25", "Skulls in the setup after invalid input");

        editor.clearBtn.onClick.Invoke();
        yield return new WaitForSecondsRealtime(1);

        // A new setup's options, with Boss Event Rounds on (#251)
        AssertEquals(BossMode.Options, BossOptions.NewSetup, "Options after reset");
        Assert(section.BossEventRounds.Toggle.isOn, "Boss Event Rounds shown on after reset");
        AssertEquals(editor.chalName.text, BossMode.DefaultName(BossType.Bloonarius), "Name after reset");
        Assert(section.BossButtons[BossType.Bloonarius].transform.Find(BossEditorSection.SelectedMarker).gameObject.activeSelf,
            "Bloonarius must be shown as chosen after reset");
        Assert(!section.BossButtons[BossType.Vortex].transform.Find(BossEditorSection.SelectedMarker).gameObject.activeSelf,
            "The previous boss must not be shown as chosen after reset");
        AssertEquals(section.SpeedPerTier.Value, 0f, "Speed per tier shown after reset");
        AssertEquals(section.BossSpeed.Value, 100f, "Boss speed shown after reset");
        AssertEquals(section.BossHealth.Value, 100f, "Boss health shown after reset");
        AssertEquals(section.Tiers.Value, 5f, "Tiers shown after reset");
        AssertEquals(section.CustomSkulls.InputField.text, new BossOptions().CustomSkulls, "Skulls shown after reset");
        Assert(!fortified.includeToggle.isOn, "All fortified shown after reset");
        Assert(Approximately(editor.dcm.bloonModifiers.bossSpeedMultiplier, 1), "Boss speed in the model after reset");
        Assert(Approximately(editor.dcm.bloonModifiers.healthMultipliers.boss, 1), "Boss health in the model after reset");
        Assert(!editor.dcm.bloonModifiers.allFortified, "All fortified in the model after reset");
        AssertEquals(section.MaxParagons.Value, section.MaxParagons.Slider.maxValue, "Max paragons shown after reset");
        AssertEquals(editor.dcm.maxParagons, ParagonMath.NoLimit, "Max paragons in the model after reset");
    }

    /// <summary>
    /// The editor's own rules give warnings under the Tier Preview as soon as they change, and the warnings never stop
    /// Play (issue #70)
    /// </summary>
    private IEnumerator WarningsBeforePlay(ChallengeEditor editor, BossEditorSection section)
    {
        var before = section.Strip.Warnings.Select(w => w.Kind).ToList();
        var starsBefore = section.Difficulty.Shown;
        AssertDifficultyRow(editor, section, "Before the rules change");
        var round = (editor.dcm.startRules.round, editor.round.text);
        var lives = (editor.dcm.startRules.lives, editor.lives.text);
        var bossRound = BossMode.Options.EffectiveSpawnRounds[0];

        // A start round a few rounds before the first boss, typed into the editor's own field
        var start = (bossRound - 3).ToString();
        editor.round.text = start;
        editor.round.onEndEdit.Invoke(start);
        yield return null;
        var line = WarningLine(section, SetupWarning.StartRoundClose);
        Assert(line != null && line.Text.Shows(start), $"No warning about the start round {start}: {line?.Text.Shown()}");
        AssertStripHeight(section, "With the start round warning");
        AssertEquals(BossEditorSection.PlayProblem(editor.dcm, BossMode.Options), null, "A warning must not stop Play");

        // Rules that together make a very hard challenge: 1 life, Boss Health ×10 and tough bloons from the slider
        editor.lives.text = "1";
        editor.lives.onEndEdit.Invoke("1");
        var bossHealth = section.BossHealth.Slider.value;
        section.BossHealth.DragTo(1000);
        var ceramic = AssertNotNull(BossEditorSection.RuleSlider(editor, "CeramicHealthSlider"), "No bloon health slider")!;
        var ceramicValue = ceramic.value;
        ceramic.value = ceramic.maxValue;
        yield return null;
        AssertEquals(editor.dcm.bloonModifiers.healthMultipliers.bloons, ceramic.maxValue / 100f, "The bloon health slider goes into the model");
        Assert(WarningLine(section, SetupWarning.HardSetup) != null, "No warning about a very hard setup");
        AssertStripHeight(section, "With the hard setup warning");
        // The difficulty rating follows the rules too (#263)
        Assert(section.Difficulty.Shown >= 8, $"Stars for a very hard setup: {section.Difficulty.Shown}");
        AssertDifficultyRow(editor, section, "With the very hard rules");
        AssertEquals(BossEditorSection.PlayProblem(editor.dcm, BossMode.Options), null, "Warnings must not stop Play");

        // Everything back: the warnings are the ones from before
        ceramic.value = ceramicValue;
        section.BossHealth.Slider.value = bossHealth;
        editor.lives.text = lives.text;
        editor.lives.onEndEdit.Invoke(lives.text);
        editor.round.text = round.text;
        editor.round.onEndEdit.Invoke(round.text);
        yield return null;
        AssertEquals(editor.dcm.startRules.round, round.round, "Start round set back");
        AssertEquals(editor.dcm.startRules.lives, lives.lives, "Lives set back");
        AssertEquals(string.Join(",", section.Strip.Warnings.Select(w => w.Kind)), string.Join(",", before), "Warnings after setting the rules back");
        AssertStripHeight(section, "With the rules set back");
        AssertEquals(section.Difficulty.Shown, starsBefore, "Stars after setting the rules back");
    }

    /// <summary>
    /// The difficulty row (#263) sits right under the Tier Preview with its i, and lights as many stars as
    /// <see cref="DifficultyRating"/> gives the setup
    /// </summary>
    private void AssertDifficultyRow(ChallengeEditor editor, BossEditorSection section, string when)
    {
        var row = section.Difficulty.Row;
        Assert(row.activeSelf, $"{when}: the difficulty row is hidden");
        AssertEquals(row.transform.GetSiblingIndex(), section.Strip.Row.transform.GetSiblingIndex() + 1,
            $"{when}: the difficulty row's place");
        Assert(row.GetComponentsInChildren<UnityEngine.Transform>(true).Any(t => t.name == EditorRows.InfoName),
            $"{when}: the difficulty row has no i");
        var expected = DifficultyRating.Stars(TierStrip.Facts(BossMode.Options, editor.dcm, Game.instance.model));
        AssertEquals(section.Difficulty.Shown, expected, $"{when}: stars shown");
        AssertEquals(section.Difficulty.Stars.Count(star => star.Image.color == DifficultyStars.On), expected,
            $"{when}: stars lit");
    }

    /// <summary>
    /// The Tier Preview's line for <paramref name="kind"/>, or null when it isn't shown
    /// </summary>
    private static BTD_Mod_Helper.Api.Components.ModHelperText? WarningLine(BossEditorSection section, SetupWarning kind)
    {
        var index = section.Strip.Warnings.FindIndex(w => w.Kind == kind);
        if (index < 0) return null;
        var line = section.Strip.Notes[index];
        return line.gameObject.activeSelf ? line : null;
    }

    /// <summary>
    /// The Tier Preview has room for exactly the warning lines it shows, and shows one for every warning
    /// </summary>
    private void AssertStripHeight(BossEditorSection section, string what)
    {
        var shown = section.Strip.Notes.Count(note => note.gameObject.activeSelf);
        AssertEquals(shown, section.Strip.Warnings.Count, $"{what}: warning lines shown");
        AssertEquals(section.Strip.NoteRows.Count, shown, $"{what}: lines counted for every warning");
        AssertEquals(section.Strip.Row.GetComponent<RectTransform>().sizeDelta.y, TierStrip.HeightFor(section.Strip.TextRows), $"{what}: height");
    }

    private static MapSelectPanel.MapTypeCallback? mapPickerCallback;
    private static bool mapPickerBossVisuals;

    private static void RecordMapPickerOpen(MapSelectPanel.MapTypeCallback mapChangedEvent, bool showBossVisuals)
    {
        mapPickerCallback = mapChangedEvent;
        mapPickerBossVisuals = showBossVisuals;
    }

    /// <summary>
    /// The Boss Creator's map picker shows no boss medal skulls: custom games never give those medals, so the skulls
    /// would only make it look like they did. The game's own boss view of the same panel does show them, which proves
    /// the check looks at the right objects (when the test profile has any medal).
    /// </summary>
    private IEnumerator MapPickerHasNoBossMedals(ChallengeEditor editor)
    {
        var harmony = new HarmonyLib.Harmony($"{nameof(BossCreatorTest)}.MapPicker");
        harmony.Patch(AccessTools.Method(typeof(MapSelectPanel), nameof(MapSelectPanel.Open)),
            prefix: new HarmonyMethod(typeof(BossCreatorTest), nameof(RecordMapPickerOpen)));
        try
        {
            mapPickerCallback = null;
            editor.MapSelectClicked();
            yield return new WaitForSecondsRealtime(1);
            var panel = editor.mapSelectPanel;
            Assert(panel.gameObject.activeInHierarchy, "The map picker did not open");
            Assert(mapPickerCallback != null, "The map picker was not opened through MapSelectPanel.Open");
            Assert(!mapPickerBossVisuals, "The Boss Creator opens the map picker with the boss visuals on");
            var shown = BossMedals(panel);
            Assert(shown.Count == 0, $"The Boss Creator's map picker shows boss medals: {string.Join(", ", shown.Take(5))}");

            // The game's own boss view of the panel, as its boss menus open it
            panel.Open(mapPickerCallback, BossType.Bloonarius, true);
            yield return new WaitForSecondsRealtime(2);
            var bossView = BossMedals(panel);
            Assert(bossView.Any(name => name.Contains("HideDefeated")),
                "The game's boss view shows no Hide Defeated button, its objects may have been renamed");
            if (bossView.Any(name => name.Contains("DefeatedIcons"))) Log("The game's boss view shows the medal skulls");
            else Log("The test profile has no Bloonarius medals, so the skulls in the game's boss view were not checked");

            MenuManager.instance.Back();
            yield return new WaitForSecondsRealtime(1);
            Assert(!panel.gameObject.activeInHierarchy, "Back did not close the map picker");
        }
        finally
        {
            harmony.UnpatchSelf();
        }
    }

    /// <summary>
    /// The visible boss medal skulls (normal and Elite) on the panel's map cards, and its Hide Defeated filter
    /// </summary>
    private static List<string> BossMedals(MapSelectPanel panel) =>
        panel.transform.GetComponentsInChildren<Transform>(false)
            .Where(t => t.name.StartsWith("HideDefeated") ||
                        t.parent != null && t.parent.name == "DefeatedIcons" && t.name is "Normal" or "Elite")
            .Select(t => $"{t.parent!.parent?.name}/{t.parent.name}/{t.name}")
            .ToList();

    private IEnumerator BackClosesPanel(Action open, Func<GameObject> panel, string name)
    {
        open();
        yield return new WaitForSecondsRealtime(1);
        Assert(panel().activeInHierarchy, $"{name} did not open");

        MenuManager.instance.Back();
        yield return new WaitForSecondsRealtime(1);
        Assert(!panel().activeInHierarchy, $"Back did not close {name}");
        Assert(BossMode.Active && MenuManager.instance.GetCurrentMenu()?.GetIl2CppType().Name == nameof(ChallengeEditor),
            $"Back in {name} left the Boss Creator");
    }

    /// <summary>
    /// Every boss option can be reset on its own and all at once, and Ctrl+Z and Ctrl+Y undo and redo changes to the
    /// boss options, with a pasted or random setup, a reset and the editor's own Undo as one step each (issue #36)
    /// </summary>
    private IEnumerator ResetAndUndo()
    {
        var clipboard = "";
        Clipboard.Read = () => clipboard;
        Clipboard.Write = text => clipboard = text;
        var defaults = new BossOptions();

        BossMode.Enter();
        ChallengeEditor? editor = null;
        yield return WaitForEditor(e => editor = e);

        // The recent setups were damaged when the Boss Creator was last open, so it says where the copy of them is
        Il2CppAssets.Scripts.Unity.UI_New.Popups.Popup popup = null!;
        yield return WaitForPopup(p => popup = p);
        Assert(popup.body.Shown().Contains(Path.GetFileNameWithoutExtension(BossMode.Recent.FilePath) + "."), $"Popup about the damaged file: {popup.body.Shown()}");
        yield return ClosePopup(popup, true);

        var section = BossEditorSection.Current!;
        AssertEquals(BossHistory.UndoCount, 0, "Opening the Boss Creator starts without history");
        var start = BossMode.Options;
        var startDcm = editor!.dcm.Clone();
        editor!.dcm.startRules.cash = 5000;
        editor.ApplyDcmSettingsToUI();

        // The boss, the skulls and the custom skulls have reset buttons like the sliders
        section.BossButtons[BossType.Lych].Button.onClick.Invoke();
        section.Elite.SetChecked(true, true);
        section.ResetBossButton.Button.onClick.Invoke();
        AssertEquals((BossMode.Options.Boss, BossMode.Options.Elite), (defaults.Boss, defaults.Elite), "Reset of the boss");
        Assert(!section.Elite.Toggle.isOn, "The Elite tick must follow the reset");

        section.SkullMode.Dropdown.value = (int) SkullMode.Custom;
        section.CustomSkulls.InputField.onEndEdit.Invoke("90, 10");
        Assert(BossMode.Options.CustomSkulls != defaults.CustomSkulls, "Custom skulls changed");
        section.ResetCustomSkullsButton.Button.onClick.Invoke();
        AssertEquals(BossMode.Options.CustomSkulls, defaults.CustomSkulls, "Reset of the custom skulls");
        AssertEquals(section.CustomSkulls.InputField.text, defaults.CustomSkulls, "The skull field follows the reset");
        AssertEquals(BossMode.Options.SkullMode, SkullMode.Custom, "The custom skulls' reset keeps the mode");
        section.SkullMode.Dropdown.value = (int) SkullMode.EvenlySpaced;
        section.SkullCount.Slider.value = 7;
        section.ResetSkullsButton.Button.onClick.Invoke();
        AssertEquals((BossMode.Options.SkullMode, BossMode.Options.SkullCount), (defaults.SkullMode, defaults.SkullCount),
            "Reset of the skulls");
        AssertEquals(section.SkullMode.Dropdown.value, (int) defaults.SkullMode, "The skull list follows the reset");

        // Ctrl+Z goes back one change at a time, and a slider moved in several steps is one change. From the defaults,
        // whatever the earlier tests left
        section.ResetAll();
        BossHistory.Clear();
        var before = BossMode.Options;
        AssertEquals(before, BossOptions.NewSetup, "Reset Boss Options without asking");
        for (var tiers = 6; tiers <= 9; tiers++) section.Tiers.Slider.value = tiers;
        section.SpeedPerTier.Slider.value = 20;
        AssertEquals(BossHistory.UndoCount, 2, "A slider drag and another slider");
        AssertEquals(BossCreatorKeys.Handle(Ctrl(ShortcutKey.Z)), KeyAction.Undo, "Ctrl+Z");
        AssertEquals(BossMode.Options.SpeedPerTier, 0, "Ctrl+Z undoes the last change");
        AssertEquals(section.SpeedPerTier.Value, 0f, "The slider follows Ctrl+Z");
        BossCreatorKeys.Handle(Ctrl(ShortcutKey.Z));
        AssertEquals(BossMode.Options, before, "A second Ctrl+Z undoes the whole slider drag");
        AssertEquals(BossCreatorKeys.Handle(Ctrl(ShortcutKey.Y)), KeyAction.Redo, "Ctrl+Y");
        AssertEquals(BossMode.Options.Tiers, 9, "Ctrl+Y redoes the slider drag");
        AssertEquals(BossCreatorKeys.Handle(new KeyPress(ShortcutKey.Z, Ctrl: true, Shift: true)), KeyAction.Redo, "Ctrl+Shift+Z");
        AssertEquals(BossMode.Options.SpeedPerTier, 20, "Ctrl+Shift+Z redoes too");
        Assert(BossHistory.RedoCount == 0 && !BossHistory.Redo(editor), "Nothing left to redo");

        // The Undo and Redo buttons do one step like the shortcuts, and are greyed out without one (#185)
        section.ShowHistory();
        Assert(section.UndoButton.Button.interactable, "Undo is enabled with something to undo");
        Assert(!section.RedoButton.Button.interactable, "Redo is greyed out with nothing to redo");
        section.UndoButton.Button.onClick.Invoke();
        AssertEquals(BossMode.Options.SpeedPerTier, 0, "The Undo button undoes the last change");
        AssertEquals(BossMode.Options.Tiers, 9, "The Undo button undoes only one step");
        Assert(section.RedoButton.Button.interactable, "Redo is enabled after Undo");
        section.RedoButton.Button.onClick.Invoke();
        AssertEquals(BossMode.Options.SpeedPerTier, 20, "The Redo button redoes the change");
        Assert(!section.RedoButton.Button.interactable, "Redo is greyed out again");
        BossHistory.Clear();
        section.ShowHistory();
        Assert(!section.UndoButton.Button.interactable, "Undo is greyed out with nothing to undo");
        Assert(section.FocusStops.All(stop => stop.Name is not ("Undo" or "Redo")), "The keyboard skips greyed out Undo and Redo");
        foreach (var label in new[] {section.UndoButton, section.RedoButton}.Select(b => b.GetComponentInChildren<Il2CppTMPro.TMP_Text>()))
        {
            foreach (var c in label.text) Assert(label.font.HasCharacter(c, true, false), $"The font has '{c}' of {label.text}");
        }

        // A dragged slider lands on its step, and a reset, an arrow or a retyped value that changes nothing keeps
        // Redo (#171)
        section.BossSpeed.Reset();
        section.BossHealth.Reset();
        section.MaxParagons.Reset();
        yield return new WaitForSecondsRealtime((float) UndoHistory<BossStep>.MergeWindow.TotalSeconds + 0.2f);
        section.BossHealth.DragTo(1337);
        AssertEquals(section.BossHealth.Value, 1340f, "A dragged slider lands on its step");
        Assert(Approximately(editor.dcm.bloonModifiers.healthMultipliers.boss, 13.4f), "The challenge gets the snapped value");
        BossCreatorKeys.Handle(Ctrl(ShortcutKey.Z));
        AssertEquals(section.BossHealth.Value, 100f, "Ctrl+Z undoes the drag");
        var history = (BossHistory.UndoCount, BossHistory.RedoCount);
        section.BossSpeed.Reset();
        section.BossHealth.Reset();
        section.MaxParagons.Reset();
        section.MaxParagons.Step(1);
        section.SpawnRounds.InputField.onEndEdit.Invoke(
            TierMath.FormatRounds(BossMode.Options.EffectiveSpawnRounds).Replace(" ", ""));
        AssertEquals((BossHistory.UndoCount, BossHistory.RedoCount), history, "Changes that change nothing keep Undo and Redo");
        AssertEquals(BossMode.Options.SpawnRounds, before.SpawnRounds, "Retyped spawn rounds keep following the defaults");
        BossCreatorKeys.Handle(Ctrl(ShortcutKey.Y));
        AssertEquals(section.BossHealth.Value, 1340f, "Ctrl+Y redoes the drag");
        BossCreatorKeys.Handle(Ctrl(ShortcutKey.Z));

        // Boss Health goes from 5 % to 5000 %: steps of 5 up to 500 %, then 10 (#250)
        yield return new WaitForSecondsRealtime((float) UndoHistory<BossStep>.MergeWindow.TotalSeconds + 0.2f);
        section.BossHealth.DragTo(123);
        AssertEquals(section.BossHealth.Value, 125f, "Below 500 % Boss Health has steps of 5");
        section.BossHealth.DragTo(500);
        section.BossHealth.Step(1);
        AssertEquals(section.BossHealth.Value, 510f, "Above 500 % Boss Health has steps of 10");
        section.BossHealth.Step(-1);
        section.BossHealth.Step(-1);
        AssertEquals(section.BossHealth.Value, 495f, "Back below 500 % the steps are 5 again");
        section.BossHealth.DragTo(0);
        AssertEquals(section.BossHealth.Value, 5f, "Boss Health starts at 5 %");
        section.BossHealth.Slider.value = section.BossHealth.Slider.maxValue;
        AssertEquals(section.BossHealth.Value, 5000f, "Boss Health goes up to 5000 %");
        Assert(Approximately(editor.dcm.bloonModifiers.healthMultipliers.boss, 50f), "The challenge gets 5000 %");
        section.BossHealth.Reset();
        yield return new WaitForSecondsRealtime((float) UndoHistory<BossStep>.MergeWindow.TotalSeconds + 0.2f);

        // A change to one of the editor's own rules is a step of its own, and undoing it leaves the boss options alone
        yield return new WaitForSecondsRealtime(0.2f);
        var speed = section.BossSpeed.Value;
        var cash = editor.dcm.startRules.cash;
        section.BossSpeed.Slider.value = speed == 300 ? 400 : 300;
        var changedSpeed = section.BossSpeed.Value;
        editor.dcm.startRules.cash = 7777;
        editor.ApplyDcmSettingsToUI();
        yield return new WaitForSecondsRealtime(BossHistory.RulesCheckInterval * 2);
        var steps = BossHistory.UndoCount;
        yield return new WaitForSecondsRealtime(BossHistory.RulesCheckInterval * 3);
        AssertEquals(BossHistory.UndoCount, steps, "Nothing changing must not add steps");
        BossCreatorKeys.Handle(Ctrl(ShortcutKey.Z));
        AssertEquals(editor.dcm.startRules.cash, cash, "Ctrl+Z undoes the starting cash");
        AssertEquals(section.BossSpeed.Value, changedSpeed, "Undoing a rule leaves Boss Speed alone");
        BossCreatorKeys.Handle(Ctrl(ShortcutKey.Z));
        AssertEquals(section.BossSpeed.Value, speed, "Ctrl+Z puts Boss Speed back");
        Assert(Approximately(editor.dcm.bloonModifiers.bossSpeedMultiplier, speed / 100f), "Ctrl+Z puts Boss Speed back in the challenge");
        AssertEquals(editor.dcm.startRules.cash, cash, "Undoing Boss Speed leaves the starting cash alone");
        BossCreatorKeys.Handle(Ctrl(ShortcutKey.Y));
        BossCreatorKeys.Handle(Ctrl(ShortcutKey.Y));
        AssertEquals(editor.dcm.startRules.cash, 7777, "Ctrl+Y redoes the starting cash");
        AssertEquals(section.BossSpeed.Value, changedSpeed, "Ctrl+Y redoes Boss Speed");

        // A rule changed right before Ctrl+Z is undone, even before the history had a look at it
        yield return new WaitForSecondsRealtime(0.2f);
        editor.dcm.startRules.cash = 8888;
        editor.ApplyDcmSettingsToUI();
        BossCreatorKeys.Handle(Ctrl(ShortcutKey.Z));
        AssertEquals(editor.dcm.startRules.cash, 7777, "Ctrl+Z right after a rule changed");

        // Reset Boss Options asks first, leaves the rules alone, and is one step
        var mine = BossMode.Options;
        var map = editor.dcm.map;
        section.ResetAllButton.Button.onClick.Invoke();
        yield return WaitForPopup(p => popup = p);
        Assert(popup.body.Shows(Texts.ResetBossOptionsQuestion.T()), $"Reset popup: {popup.body.Shown()}");
        yield return ClosePopup(popup, false);
        AssertEquals(BossMode.Options, mine, "Cancel keeps the boss options");
        section.ResetAllButton.Button.onClick.Invoke();
        yield return WaitForPopup(p => popup = p);
        yield return ClosePopup(popup, true);
        AssertEquals(BossMode.Options, BossOptions.NewSetup, "Reset Boss Options gives a new setup's options (#251)");
        AssertEquals(section.Tiers.Value, (float) defaults.Tiers, "The sliders follow Reset Boss Options");
        AssertEquals(editor.dcm.startRules.cash, 7777, "Reset Boss Options keeps the starting cash");
        AssertEquals(editor.dcm.map, map, "Reset Boss Options keeps the map");
        BossCreatorKeys.Handle(Ctrl(ShortcutKey.Z));
        AssertEquals(BossMode.Options, mine, "Ctrl+Z undoes Reset Boss Options in one step");
        AssertEquals(editor.dcm.startRules.cash, 7777, "Undoing the reset keeps the starting cash");

        // A pasted setup is one step, and Ctrl+Z brings the old setup back, rules included
        var shared = new BossOptions {Boss = BossType.Phayze, Tiers = 3};
        var sharedDcm = BossMode.DefaultDcm(shared);
        sharedDcm.startRules.cash = 100;
        clipboard = SetupCode.Encode(shared, sharedDcm);
        section.PasteCode.Button.onClick.Invoke();
        yield return WaitForPopup(p => popup = p);
        yield return ClosePopup(popup, true);
        AssertEquals(BossMode.Options, shared, "Pasted setup");
        AssertEquals(editor.dcm.startRules.cash, 100, "Pasted starting cash");
        BossCreatorKeys.Handle(Ctrl(ShortcutKey.Z));
        AssertEquals(BossMode.Options, mine, "Ctrl+Z undoes a Paste");
        AssertEquals(editor.dcm.startRules.cash, 7777, "Ctrl+Z after Paste brings the old rules back");
        Assert(editor.dcm.Pointer == BossMode.Dcm!.Pointer, "The editor must keep the Boss Creator's model after Ctrl+Z");
        BossCreatorKeys.Handle(Ctrl(ShortcutKey.Y));
        AssertEquals(BossMode.Options, shared, "Ctrl+Y pastes it again");
        BossCreatorKeys.Handle(Ctrl(ShortcutKey.Z));

        // Random is one step
        editor.Randomize();
        BossCreatorKeys.Handle(Ctrl(ShortcutKey.Z));
        AssertEquals(BossMode.Options, mine, "Ctrl+Z undoes Random");
        AssertEquals(editor.dcm.startRules.cash, 7777, "Ctrl+Z after Random brings the old rules back");

        // The editor's own Undo still goes back to how the setup was opened, and Ctrl+Z brings the changes back
        editor.Undo();
        yield return null;
        AssertEquals(BossMode.Options, BossMode.OpenedOptions, "The editor's Undo");
        BossCreatorKeys.Handle(Ctrl(ShortcutKey.Z));
        AssertEquals(BossMode.Options, mine, "Ctrl+Z after the editor's Undo");

        // The history is only for this visit to the Boss Creator. The setup goes back to how it was, for the next tests.
        BossMode.Replace(editor, start, startDcm);
        Object.FindObjectOfType<CommonForegroundScreen>().backBtn.onClick.Invoke();
        yield return WaitFor(() => !BossMode.Active, "Leaving the Boss Creator");
        AssertEquals(BossHistory.UndoCount, 0, "Leaving clears the history");
        Clipboard.Reset();
        yield return ToMainMenu();
    }

    private static KeyPress Ctrl(ShortcutKey key) => new(key, Ctrl: true);

    private IEnumerator WaitForEditor(Action<ChallengeEditor> found)
    {
        ChallengeEditor? editor = null;
        yield return WaitFor(() => (editor = Object.FindObjectOfType<ChallengeEditor>()) != null &&
                                   MenuManager.instance.GetCurrentMenu()?.GetIl2CppType().Name == nameof(ChallengeEditor),
            "Opening the Challenge Editor");
        yield return new WaitForSecondsRealtime(1);
        found(editor!);
    }

    private static bool Approximately(float a, float b) => Math.Abs(a - b) < 0.0001f;

    /// <summary>
    /// The percentages of the skulls the preview shows, e.g. "75%, 50%"
    /// </summary>
    private static string ShownSkulls(BossEditorSection section) => string.Join(", ", section.Skulls.Markers
        .Where(marker => marker.Panel.gameObject.activeSelf)
        .Select(marker => marker.Percent.Text.text));
}
