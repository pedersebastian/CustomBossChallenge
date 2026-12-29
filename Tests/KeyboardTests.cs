using System;
using System.Collections;
using System.IO;
using System.Linq;
using CustomBossChallenge.Config;
using CustomBossChallenge.Creator;
using CustomBossChallenge.Menus;
using CustomBossChallenge.Persistence;
using Il2CppAssets.Scripts;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Unity;
using Il2CppAssets.Scripts.Unity.Menu;
using Il2CppAssets.Scripts.Unity.UI_New;
using Il2CppAssets.Scripts.Unity.UI_New.ChallengeEditor;
using Il2CppAssets.Scripts.Unity.UI_New.Popups;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using Object = UnityEngine.Object;

namespace CustomBossChallenge.Tests;

/// <summary>
/// The Boss Creator's keyboard: Ctrl shortcuts for share codes, saving and Play, Tab, the arrows, Enter and Space
/// through the Boss section's controls, Esc in a field only cancelling the edit, and nothing of it in the normal
/// Challenge Editor.
/// Key presses can't be faked, so the tests hand <see cref="BossCreatorKeys.Handle"/> the key press it would read.
/// </summary>
public class KeyboardTest : CustomBossTest
{
    private string clipboard = "";

    protected override IEnumerator Run()
    {
        var store = BossMode.Store;
        var saved = BossMode.Saved;
        BossMode.Store = new LastSetupStore(Path.Combine(TempFolder, "LastSetup.json"));
        BossMode.Saved = new SavedSetupsStore(Path.Combine(TempFolder, "SavedSetups.json"));
        Clipboard.Read = () => clipboard;
        Clipboard.Write = text => clipboard = text;
        try
        {
            yield return Shortcuts();
            yield return TabAndEnter();
            yield return Controls();
            yield return EscapeCancelsTheEdit();
            yield return EscapeAfterTyping();
            yield return DropdownsAndPicker();
            yield return NormalEditorIgnoresKeys();
        }
        finally
        {
            BossMode.Store = store;
            BossMode.Saved = saved;
            Clipboard.Reset();
            BossCreatorKeys.EscapePressed = () => Input.GetKeyDown(KeyCode.Escape);
        }
    }

    private static KeyPress Ctrl(ShortcutKey key) => new(key, Ctrl: true);

    private IEnumerator Shortcuts()
    {
        BossMode.Enter();
        yield return WaitForEditor();
        var section = BossEditorSection.Current!;

        // Ctrl+C copies the setup
        AssertEquals(BossCreatorKeys.Handle(Ctrl(ShortcutKey.C)), KeyAction.Copy, "Ctrl+C");
        Popup popup = null!;
        yield return WaitForPopup(p => popup = p);

        // Nothing reacts while a popup is open
        var copied = clipboard;
        AssertEquals(BossCreatorKeys.Handle(Ctrl(ShortcutKey.V)), KeyAction.None, "Ctrl+V with a popup open");
        yield return ClosePopup(popup, true);
        Assert(SetupCode.TryDecode(copied, out var options, out _, out _) && options == BossMode.Options,
            $"Ctrl+C must copy the setup: {copied}");

        // Ctrl+V asks before loading a shared setup
        var theirDcm = Il2CppAssets.Scripts.Models.ServerEvents.DailyChallengeModel.CreateDefaultEditorModel();
        theirDcm.name = "Keyboard Lych";
        clipboard = SetupCode.Encode(new BossOptions {Boss = BossType.Lych}, theirDcm);
        AssertEquals(BossCreatorKeys.Handle(Ctrl(ShortcutKey.V)), KeyAction.Paste, "Ctrl+V");
        yield return WaitForPopup(p => popup = p);
        Assert(popup.body.Shows("Keyboard Lych"), $"Paste popup: {popup.body.Shown()}");
        yield return ClosePopup(popup, false);

        // Ctrl+S saves the setup under the challenge's name
        AssertEquals(BossCreatorKeys.Handle(Ctrl(ShortcutKey.S)), KeyAction.Save, "Ctrl+S");
        yield return WaitForPopup(p => popup = p);
        yield return ClosePopup(popup, true);
        section.Editor.ApplyUiSettingsToDCM();
        Assert(BossMode.Saved.All.Any(entry => entry.Name == SavedSetupsStore.NameOf(BossMode.Options, section.Editor.dcm)),
            "Ctrl+S must save the setup");

        // Ctrl+Enter presses Play, which explains a setup it can't play instead of starting it
        var mine = BossMode.Options;
        BossMode.Options = mine with {Boss = (BossType) 99};
        AssertEquals(BossCreatorKeys.Handle(Ctrl(ShortcutKey.Enter)), KeyAction.Play, "Ctrl+Enter");
        yield return WaitForPopup(p => popup = p);
        Assert(popup.body.Shows(Texts.BossUnavailable.T(BossMode.Options.BossId(1))), $"Play popup: {popup.body.Shown()}");
        yield return ClosePopup(popup, true);
        BossMode.Options = mine;
        Assert(BossMode.Active, "Ctrl+Enter must not start a game it can't play");

        // Shortcuts leave a focused text field alone, so copy and paste work in it
        yield return Focus(section.SpawnRounds.InputField);
        clipboard = "untouched";
        AssertEquals(BossCreatorKeys.Handle(Ctrl(ShortcutKey.C)), KeyAction.None, "Ctrl+C in a text field");
        AssertEquals(clipboard, "untouched", "Ctrl+C in a text field must not copy a share code");
        var unchanged = BossMode.Options;
        section.Tiers.Step(section.Tiers.Value < section.Tiers.Slider.maxValue ? 1 : -1);
        var changed = BossMode.Options;
        AssertEquals(BossCreatorKeys.Handle(Ctrl(ShortcutKey.Z)), KeyAction.None, "Ctrl+Z in a text field");
        AssertEquals(BossCreatorKeys.Handle(new KeyPress(ShortcutKey.Delete)), KeyAction.None, "Delete in a text field");
        AssertEquals(BossCreatorKeys.Handle(new KeyPress(ShortcutKey.Backspace)), KeyAction.None, "Backspace in a text field");
        AssertEquals(BossMode.Options, changed, "Ctrl+Z and Delete in a text field must leave the boss options alone");
        yield return Unfocus();
        AssertEquals(BossCreatorKeys.Handle(Ctrl(ShortcutKey.Z)), KeyAction.Undo, "Ctrl+Z outside a text field");
        AssertEquals(BossMode.Options, unchanged, "Ctrl+Z outside a text field undoes");

        yield return Leave();
    }

    private IEnumerator TabAndEnter()
    {
        BossMode.Enter();
        yield return WaitForEditor();
        var section = BossEditorSection.Current!;
        var rounds = section.SpawnRounds.InputField;
        var skulls = section.CustomSkulls.InputField;

        section.SkullMode.Dropdown.value = (int) SkullMode.Custom;
        yield return null;
        AssertEquals(section.InputFields.Count, 2, "Text fields with Custom skulls");

        // Tab applies the typed value and moves on to the next control; Shift+Tab goes back
        yield return Focus(rounds);
        rounds.text = "30, 50";
        AssertEquals(BossCreatorKeys.Handle(new KeyPress(ShortcutKey.Tab)), KeyAction.NextField, "Tab");
        yield return WaitFor(() => !rounds.isFocused, "Tab leaving the spawn rounds");
        AssertEquals(BossCreatorKeys.Current?.Name, "ResetRounds", "Tab after the spawn rounds");
        AssertEquals(BossMode.Options.SpawnRounds, "30, 50", "Tab must apply the spawn rounds");
        AssertEquals(BossCreatorKeys.Handle(new KeyPress(ShortcutKey.Tab, Shift: true)), KeyAction.PreviousField, "Shift+Tab");
        yield return WaitFor(() => rounds.isFocused, "Shift+Tab focusing the spawn rounds");

        // Tab never types a tab character
        var shownRounds = rounds.text;
        rounds.ProcessEvent(new Event {type = EventType.KeyDown, character = '\t'});
        AssertEquals(rounds.text, shownRounds, "Tab character");

        // Digits and commas of a Japanese or Chinese keyboard are read as the plain ones
        rounds.SetTextWithoutNotify("");
        rounds.caretPosition = 0;
        rounds.Append("３０，６０");
        AssertEquals(rounds.text, "３０，６０", "Full width characters reach the field");
        AssertEquals(BossCreatorKeys.Handle(new KeyPress(ShortcutKey.Tab)), KeyAction.NextField, "Tab after full width characters");
        yield return WaitFor(() => !rounds.isFocused, "Tab leaving the spawn rounds again");
        AssertEquals(BossMode.Options.SpawnRounds, "30, 60", "Spawn rounds typed in full width");
        AssertEquals(BossCreatorKeys.Handle(new KeyPress(ShortcutKey.Tab, Shift: true)), KeyAction.PreviousField, "Shift+Tab again");
        yield return WaitFor(() => rounds.isFocused, "Shift+Tab focusing the spawn rounds again");
        rounds.text = "30, 50";

        // Tab goes from the skull mode, past its reset button, on to the skull field, which takes the keyboard
        yield return TabTo("SkullMode");
        AssertEquals(BossCreatorKeys.Handle(new KeyPress(ShortcutKey.Tab)), KeyAction.NextField, "Tab after the skull mode");
        AssertEquals(BossCreatorKeys.Current?.Name, "ResetSkulls", "Tab after the skull mode");
        AssertEquals(BossCreatorKeys.Handle(new KeyPress(ShortcutKey.Tab)), KeyAction.NextField, "Tab after the skulls' reset");
        yield return WaitFor(() => skulls.isFocused, "Tab focusing the skull field");

        // Enter applies the value and moves on to the next control
        skulls.text = "80, 20";
        skulls.onSubmit.Invoke(skulls.text);
        yield return WaitFor(() => !skulls.isFocused, "Enter ending the skull field's edit");
        AssertEquals(BossMode.Options.CustomSkulls, "80, 20", "Enter must apply the skulls");
        Assert(BossCreatorKeys.Current != null && BossCreatorKeys.Current.Name != "CustomSkulls",
            $"Enter must move on, not stay on {BossCreatorKeys.Current?.Name}");
        yield return Unfocus();

        yield return Leave();
    }

    /// <summary>
    /// Tab through all the controls, with a frame around the one that has the keyboard, the arrows changing it and
    /// Enter or Space pressing it
    /// </summary>
    private IEnumerator Controls()
    {
        BossMode.Enter();
        yield return WaitForEditor();
        var section = BossEditorSection.Current!;
        yield return Unfocus();

        // Tab starts at Reset Boss Options on the section's title line, then the first boss; Shift+Tab starts at Play.
        // Undo and Redo before it are skipped while there is nothing to undo or redo (#185)
        var bosses = Enum.GetValues<BossType>();
        BossHistory.Clear();
        const string first = "ResetBossOptions";
        AssertEquals(BossCreatorKeys.Handle(new KeyPress(ShortcutKey.Tab)), KeyAction.NextField, "Tab without a control");
        AssertEquals(BossCreatorKeys.Current?.Name, first, "First control");
        BossCreatorKeys.Handle(new KeyPress(ShortcutKey.Tab));
        AssertEquals(BossCreatorKeys.Current?.Name, "Mode", "Tab after Reset Boss Options");
        BossCreatorKeys.Handle(new KeyPress(ShortcutKey.Tab));
        AssertEquals(BossCreatorKeys.Current?.Name, $"Boss{bosses[0]}", "Tab after the mode tabs");
        var frame = AssertNotNull(FocusFrame.Current, "No keyboard frame")!;
        AssertEquals(frame.transform.parent.gameObject.name, section.BossButtons[bosses[0]].gameObject.name,
            "The frame must be around the first boss");
        yield return Unfocus();
        BossCreatorKeys.Handle(new KeyPress(ShortcutKey.Tab, Shift: true));
        AssertEquals(BossCreatorKeys.Current?.Name, "Play", "Shift+Tab without a control");
        BossCreatorKeys.Handle(new KeyPress(ShortcutKey.Tab));
        AssertEquals(BossCreatorKeys.Current?.Name, first, "Tab after Play wraps to the start");

        // With a step to undo, the keyboard reaches Undo first, and Enter on it undoes one step (#185)
        yield return Unfocus();
        var tiers = section.Tiers.Value;
        section.Tiers.Slider.value = tiers == 3 ? 4 : 3;
        BossCreatorKeys.Handle(new KeyPress(ShortcutKey.Tab));
        AssertEquals(BossCreatorKeys.Current?.Name, "Undo", "Tab reaches Undo when there is a step to undo");
        AssertEquals(BossCreatorKeys.Handle(new KeyPress(ShortcutKey.Enter)), KeyAction.Activate, "Enter on Undo");
        AssertEquals(section.Tiers.Value, tiers, "Enter on Undo undoes the change");
        AssertEquals(section.RedoButton.Button.interactable, true, "Redo is enabled after Undo");
        yield return Unfocus();
        BossCreatorKeys.Handle(new KeyPress(ShortcutKey.Tab));
        AssertEquals(BossCreatorKeys.Current?.Name, "Redo", "Tab reaches Redo when there is a step to redo");
        BossCreatorKeys.Handle(new KeyPress(ShortcutKey.Enter));
        AssertEquals(section.Tiers.Value, tiers == 3 ? 4f : 3f, "Enter on Redo redoes the change");
        yield return Unfocus();
        section.Tiers.Slider.value = tiers;
        BossHistory.Clear();

        // Every boss is a control of its own, picked with Enter or Space
        var boss = BossMode.Options.Boss;
        var other = bosses.First(b => b != boss);
        yield return TabTo($"Boss{other}");
        AssertEquals(BossCreatorKeys.Handle(new KeyPress(ShortcutKey.Enter)), KeyAction.Activate, "Enter on a boss");
        AssertEquals(BossMode.Options.Boss, other, "Enter must pick the boss with the frame");
        yield return TabTo($"Boss{boss}");
        BossCreatorKeys.Handle(new KeyPress(ShortcutKey.Space));
        AssertEquals(BossMode.Options.Boss, boss, "Space must pick the boss with the frame");

        // Space and Enter toggle Elite
        yield return TabTo("Elite");
        var elite = BossMode.Options.Elite;
        AssertEquals(BossCreatorKeys.Handle(new KeyPress(ShortcutKey.Space)), KeyAction.Activate, "Space on Elite");
        AssertEquals(BossMode.Options.Elite, !elite, "Space must toggle Elite");
        BossCreatorKeys.Handle(new KeyPress(ShortcutKey.Enter));
        AssertEquals(BossMode.Options.Elite, elite, "Enter must toggle Elite back");

        // Delete puts the boss with the frame back to the default, Elite included
        section.Elite.SetChecked(true, true);
        AssertEquals(BossCreatorKeys.Handle(new KeyPress(ShortcutKey.Delete)), KeyAction.ResetOption, "Delete on Elite");
        AssertEquals((BossMode.Options.Boss, BossMode.Options.Elite), (new BossOptions().Boss, false), "Delete resets the boss");
        AssertEquals(BossCreatorKeys.Handle(Ctrl(ShortcutKey.Z)), KeyAction.Undo, "Ctrl+Z after Delete");
        Assert(BossMode.Options.Elite, "Ctrl+Z undoes the reset");

        // The arrows move a slider by its step, Up and Down move between controls
        BossCreatorKeys.Handle(new KeyPress(ShortcutKey.Tab));
        AssertEquals(BossCreatorKeys.Current?.Name, "ResetBoss", "Tab after Elite");
        BossCreatorKeys.Handle(new KeyPress(ShortcutKey.Tab));
        AssertEquals(BossCreatorKeys.Current?.Name, "BossSpeed", "Tab after the boss's reset");

        // The frame goes around everything the row shows, its info button too
        yield return null;
        var frameRect = FocusFrame.Current!.GetComponent<RectTransform>();
        var info = section.BossSpeed.Row.GetComponentsInChildren<RectTransform>().First(r => r.name == EditorRows.InfoName);
        Vector2 infoCenter = frameRect.InverseTransformPoint(info.TransformPoint(info.rect.center));
        Assert(frameRect.rect.Contains(infoCenter), "The frame must go around the row's info button");

        var speed = section.BossSpeed.Value;
        BossCreatorKeys.Handle(new KeyPress(speed < section.BossSpeed.Slider.maxValue ? ShortcutKey.Right : ShortcutKey.Left));
        var changed = section.BossSpeed.Value;
        AssertEquals(Math.Abs(changed - speed), 10f, "An arrow must move Boss Speed by one step");
        section.Editor.ApplyUiSettingsToDCM();
        Assert(Math.Abs(section.Editor.dcm.bloonModifiers.bossSpeedMultiplier - changed / 100f) < 0.0001f,
            "Boss Speed in the challenge");
        // Backspace puts the slider back to its default, like its reset button
        AssertEquals(BossCreatorKeys.Handle(new KeyPress(ShortcutKey.Backspace)), KeyAction.ResetOption, "Backspace on Boss Speed");
        AssertEquals(section.BossSpeed.Value, section.BossSpeed.Default, "Backspace resets Boss Speed");
        BossCreatorKeys.Handle(new KeyPress(ShortcutKey.Down));
        AssertEquals(BossCreatorKeys.Current?.Name, "BossHealth", "Down after Boss Speed");

        // The frame stays clear of the next row, whose value stands in the gap above it
        yield return null;
        var healthFrame = FocusFrame.Current!.GetComponent<RectTransform>();

        // While the frame stays on one control, it is measured again only every FitInterval, not every frame (#183)
        yield return new WaitForSecondsRealtime(0.2f);
        var fits = FocusFrame.Fits;
        var frames = Time.frameCount;
        yield return new WaitForSecondsRealtime(0.5f);
        var measured = FocusFrame.Fits - fits;
        Assert(measured <= 0.5f / FocusFrame.FitInterval + 1, $"The frame was measured {measured} times in 0.5 s ({Time.frameCount - frames} frames)");
        foreach (var graphic in section.MaxParagons.Row.GetComponentsInChildren<UnityEngine.UI.Graphic>())
        {
            var rect = graphic.rectTransform;
            var text = graphic.TryCast<TMP_Text>();
            var middle = text != null && text.textBounds.size.x > 0 ? (Vector2) text.textBounds.center : rect.rect.center;
            Vector2 center = healthFrame.InverseTransformPoint(rect.TransformPoint(middle));
            Assert(!healthFrame.rect.Contains(center), $"The Boss Health frame covers {graphic.name} of the next row");
        }

        BossCreatorKeys.Handle(new KeyPress(ShortcutKey.Up));
        AssertEquals(BossCreatorKeys.Current?.Name, "BossSpeed", "Up after Boss Health");

        // The arrows pick the next skull mode, which shows its own rows
        yield return TabTo("SkullMode");
        var mode = BossMode.Options.SkullMode;
        BossCreatorKeys.Handle(new KeyPress(mode == SkullMode.Custom ? ShortcutKey.Left : ShortcutKey.Right));
        yield return null;
        Assert(BossMode.Options.SkullMode != mode, "An arrow must change the skull mode");
        AssertEquals(section.FocusStops.Any(stop => stop.Name == "SkullCount"),
            BossMode.Options.SkullMode == SkullMode.EvenlySpaced, "Skull Count is a control only while it is shown");
        AssertEquals(BossCreatorKeys.Handle(new KeyPress(ShortcutKey.Delete)), KeyAction.ResetOption, "Delete on the skull mode");
        AssertEquals(BossMode.Options.SkullMode, new BossOptions().SkullMode, "Delete resets the skulls");
        section.SkullMode.Dropdown.value = (int) mode;
        yield return null;

        // Enter presses a button
        yield return TabTo("CopyCode");
        clipboard = "";
        AssertEquals(BossCreatorKeys.Handle(new KeyPress(ShortcutKey.Enter)), KeyAction.Activate, "Enter on Copy");
        Popup popup = null!;
        yield return WaitForPopup(p => popup = p);
        yield return ClosePopup(popup, true);
        Assert(clipboard.StartsWith("CBC"), $"Enter on Copy must copy a code: {clipboard}");

        // Esc takes the frame away instead of leaving the Boss Creator
        BossCreatorKeys.EscapePressed = () => true;
        MenuManager.instance.Back();
        yield return new WaitForSecondsRealtime(1);
        BossCreatorKeys.EscapePressed = () => Input.GetKeyDown(KeyCode.Escape);
        Assert(BossMode.Active, "Esc with the keyboard frame left the Boss Creator");
        AssertEquals(BossCreatorKeys.Current, null, "Esc must take the keyboard frame away");
        AssertEquals(FocusFrame.Current, null, "Esc must hide the keyboard frame");

        yield return Leave();
    }

    /// <summary>
    /// Presses Tab until <c>name</c> has the keyboard
    /// </summary>
    /// <summary>
    /// Enter opens every dropdown stop, an open list keeps the arrows and Esc to itself, and Back with the tier picker
    /// open leaves no picker behind (#175)
    /// </summary>
    private IEnumerator DropdownsAndPicker()
    {
        BossMode.Enter();
        yield return WaitForEditor();
        var section = BossEditorSection.Current!;
        var editor = section.Editor;
        yield return Unfocus();

        foreach (var (name, dropdown) in new[] {("SkullMode", section.SkullMode.Dropdown), ("SavedList", section.SavedList.Dropdown)})
        {
            yield return TabTo(name);
            var value = dropdown.value;
            AssertEquals(BossCreatorKeys.Handle(new KeyPress(ShortcutKey.Enter)), KeyAction.Activate, $"Enter on {name}");
            yield return null;
            Assert(dropdown.IsExpanded, $"Enter must open the {name} list");

            // The list has the arrows: the frame stays and the value behind the list doesn't change
            AssertEquals(BossCreatorKeys.Handle(new KeyPress(ShortcutKey.Down)), KeyAction.None, $"Down with the {name} list open");
            AssertEquals(BossCreatorKeys.Handle(new KeyPress(ShortcutKey.Right)), KeyAction.None, $"Right with the {name} list open");
            AssertEquals(BossCreatorKeys.Current?.Name, name, $"The frame stays on {name} while its list is open");
            AssertEquals(dropdown.value, value, $"{name} keeps its value while its list is open");

            // Esc closes the list, not the Boss Creator
            BossCreatorKeys.EscapePressed = () => true;
            Assert(BossCreatorKeys.EscapeEndsFocus(), $"Esc with the {name} list open");
            BossCreatorKeys.EscapePressed = () => Input.GetKeyDown(KeyCode.Escape);
            yield return WaitFor(() => !dropdown.IsExpanded, $"Esc closing the {name} list");
            Assert(BossMode.Active, $"Esc on the {name} list must not leave the Boss Creator");
            yield return Unfocus();
        }

        // Ctrl+Z in a tier's picker takes back a change made there, and Ctrl+Y makes it again
        section.SetAdvanced(true);
        yield return null;
        var picker = AssertNotNull(section.OpenPicker(1), "The tier picker didn't open")!;
        yield return null;
        picker.Speed.Slider.value = 150;
        AssertEquals(BossMode.Options.EntryOf(1).Speed, 150, "The tier's speed");
        picker.Reset();
        AssertEquals(BossMode.Options.EntryOf(1).Speed, 100, "The tier's speed after Reset Tier");
        BossCreatorKeys.HandleInPicker(picker, new KeyPress(ShortcutKey.Z, Ctrl: true));
        AssertEquals(BossMode.Options.EntryOf(1).Speed, 150, "Ctrl+Z after Reset Tier");
        AssertEquals(picker.Speed.Slider.value, 150f, "The picker shows it");
        AssertEquals(TierBossPicker.Current, picker, "The picker stays open");
        BossCreatorKeys.HandleInPicker(picker, new KeyPress(ShortcutKey.Y, Ctrl: true));
        AssertEquals(BossMode.Options.EntryOf(1).Speed, 100, "Ctrl+Y after Ctrl+Z");

        // Back with a tier's picker open
        Object.FindObjectOfType<CommonForegroundScreen>().backBtn.onClick.Invoke();
        yield return WaitFor(() => !BossMode.Active, "Leaving the Boss Creator with the picker open");
        yield return null;
        AssertEquals(TierBossPicker.Current, null, "No picker after Back");
        Assert(editor == null || editor.transform.Find(TierBossPicker.Name) == null, "The picker's shade and panel must be gone after Back");
        yield return ToMainMenu();
        BossMode.Options = BossMode.Options with {TierBosses = null};
    }

    private IEnumerator TabTo(string name)
    {
        for (var i = 0; i < 80 && BossCreatorKeys.Current?.Name != name; i++)
        {
            BossCreatorKeys.Handle(new KeyPress(ShortcutKey.Tab));
            yield return null;
        }

        AssertEquals(BossCreatorKeys.Current?.Name, name, $"Tabbing to {name}");
    }

    private IEnumerator EscapeCancelsTheEdit()
    {
        BossMode.Enter();
        yield return WaitForEditor();
        var section = BossEditorSection.Current!;

        // Esc while typing only ends the edit
        BossCreatorKeys.EscapePressed = () => true;
        yield return Focus(section.SpawnRounds.InputField);
        MenuManager.instance.Back();
        yield return new WaitForSecondsRealtime(1);
        Assert(BossMode.Active && MenuManager.instance.GetCurrentMenu()?.GetIl2CppType().Name == nameof(ChallengeEditor),
            "Esc in a text field left the Boss Creator");

        // Without a field it leaves as before
        yield return Unfocus();
        yield return new WaitForSecondsRealtime(0.2f);
        MenuManager.instance.Back();
        yield return WaitFor(() => !BossMode.Active, "Esc leaving the Boss Creator");
        BossCreatorKeys.EscapePressed = () => Input.GetKeyDown(KeyCode.Escape);
        yield return ToMainMenu();
    }

    /// <summary>
    /// Esc in the Past Events search or the tier picker's skull list only ends the edit; once the keyboard has moved on,
    /// Esc closes the window (#233). Enter and Space reach whatever the game still has selected, so an ended field
    /// that stayed selected started its edit again, and Esc never got past ending it.
    /// </summary>
    private IEnumerator EscapeAfterTyping()
    {
        BossMode.Enter();
        yield return WaitForEditor();
        var section = BossEditorSection.Current!;

        var browser = section.OpenPastEvents();
        yield return null;
        yield return Focus(browser.Search.InputField);
        yield return EscapeEndsTheEditThenCloses("the Past Events search", browser.Search.InputField,
            () => browser.Handle(ShortcutKey.Down), () => PastEventsBrowser.Current == null);

        section.SetAdvanced(true);
        yield return null;
        var picker = AssertNotNull(section.OpenPicker(1), "The tier picker didn't open")!;
        // The skull list is shown for custom skulls
        picker.SkullMode.Dropdown.value = (int) SkullMode.Custom;
        yield return null;
        Assert(picker.CustomSkulls.gameObject.activeInHierarchy, "The tier picker's skull list must show for custom skulls");
        yield return Focus(picker.CustomSkulls.InputField);
        yield return EscapeEndsTheEditThenCloses("the tier picker's skull list", picker.CustomSkulls.InputField,
            () => picker.Handle(ShortcutKey.Up), () => TierBossPicker.Current == null);
        section.SetAdvanced(false);

        yield return Leave();
        BossMode.Options = BossMode.Options with {TierBosses = null};
    }

    private IEnumerator EscapeEndsTheEditThenCloses(string what, TMP_InputField field, Action move, Func<bool> closed)
    {
        BossCreatorKeys.EscapePressed = () => true;
        Assert(BossCreatorKeys.EscapeEndsFocus(), $"Esc in {what}");
        BossCreatorKeys.EscapePressed = () => Input.GetKeyDown(KeyCode.Escape);
        for (var i = 0; i < 3; i++) yield return null;
        Assert(!field.isFocused, $"Esc must end the edit of {what}");
        Assert(!closed(), $"The first Esc in {what} must only end the edit");

        // Enter on an event, or Space, goes to what the game has selected, like a real key press would
        var selected = EventSystem.current.currentSelectedGameObject;
        Assert(selected != field.gameObject, $"{what} is still selected after its edit ended");
        selected?.GetComponent<TMP_InputField>()?.OnSubmit(new BaseEventData(EventSystem.current));
        move();
        for (var i = 0; i < 3; i++) yield return null;
        Assert(!field.isFocused, $"Enter must not start the edit of {what} again");

        BossCreatorKeys.EscapePressed = () => true;
        Assert(BossCreatorKeys.EscapeEndsFocus(), $"The second Esc after {what}");
        BossCreatorKeys.EscapePressed = () => Input.GetKeyDown(KeyCode.Escape);
        yield return null;
        Assert(closed(), $"The second Esc after {what} must close the window");
    }

    private IEnumerator NormalEditorIgnoresKeys()
    {
        var model = Game.Player.Data.challengeEditorModel ??
                    Il2CppAssets.Scripts.Models.ServerEvents.DailyChallengeModel.CreateDefaultEditorModel();
        MenuManager.instance.OpenMenu(SceneNames.ChallengeEditor, model);
        yield return WaitForEditor();

        clipboard = "untouched";
        AssertEquals(BossCreatorKeys.Handle(Ctrl(ShortcutKey.C)), KeyAction.None, "Ctrl+C in the normal editor");
        AssertEquals(BossCreatorKeys.Handle(Ctrl(ShortcutKey.S)), KeyAction.None, "Ctrl+S in the normal editor");
        yield return new WaitForSecondsRealtime(0.5f);
        AssertEquals(clipboard, "untouched", "The normal editor must not copy a share code");
        AssertEquals(PopupScreen.instance.GetFirstActivePopup(), null, "The normal editor must not show a popup");

        MenuManager.instance.Back();
        yield return ToMainMenu();
    }

    private IEnumerator Focus(TMP_InputField field)
    {
        EventSystem.current.SetSelectedGameObject(field.gameObject);
        field.ActivateInputField();
        yield return WaitFor(() => field.isFocused, $"Focusing {field.name}");
    }

    private static IEnumerator Unfocus()
    {
        EventSystem.current.SetSelectedGameObject(null);
        BossCreatorKeys.ClearFocus();
        yield return new WaitForSecondsRealtime(0.2f);
    }

    private IEnumerator Leave()
    {
        Object.FindObjectOfType<CommonForegroundScreen>().backBtn.onClick.Invoke();
        yield return WaitFor(() => !BossMode.Active, "Leaving the Boss Creator");
        yield return ToMainMenu();
    }

    private IEnumerator WaitForEditor()
    {
        yield return WaitFor(() => Object.FindObjectOfType<ChallengeEditor>() != null &&
                                   MenuManager.instance.GetCurrentMenu()?.GetIl2CppType().Name == nameof(ChallengeEditor),
            "Opening the Challenge Editor");
        yield return new WaitForSecondsRealtime(1);
    }
}
