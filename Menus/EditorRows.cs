using System;
using BTD_Mod_Helper.Api.Components;
using BTD_Mod_Helper.Api.Enums;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Unity.UI_New.Popups;
using Il2Cpp;
using Il2CppAssets.Scripts.Unity.UI_New.ChallengeEditor;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CustomBossChallenge.Menus;

/// <summary>
/// A copy of one of the Challenge Editor's slider rows, fully owned by this mod: the vanilla row component is removed
/// and all events are replaced, so the copy never writes to the editor's own settings.
/// <br/>
/// A row with <see cref="Steps"/> has steps of different sizes, like Boss Health (#250): the slider's position is the
/// number of the step, and <see cref="Value"/> the value there.
/// </summary>
public sealed class SliderRow
{
    /// <summary>The values of a slider with steps of different sizes: the value at a position, and the nearest position</summary>
    public sealed record Steps(Func<int, float> ValueAt, Func<float, int> PositionOf);

    public GameObject Row { get; }
    public Slider Slider { get; }
    public float Default { get; }

    /// <summary>The row's icon, a <see cref="VanillaSprites"/> GUID</summary>
    public string Icon { get; }

    private readonly TMP_Text valueText;
    private readonly float step;
    private readonly Steps? steps;
    private readonly Func<float, string> format;
    private readonly Action<float> changed;

    /// <summary>
    /// The value shown, with <see cref="steps"/>. A value from elsewhere that isn't on a step, like 123 % from a share
    /// code, stays as it is until the slider is moved.
    /// </summary>
    private float shown;

    private SliderRow(GameObject row, string icon, Slider slider, TMP_Text valueText, float step, Steps? steps,
        float defaultValue, Func<float, string> format, Action<float> changed)
    {
        Row = row;
        Icon = icon;
        Slider = slider;
        this.valueText = valueText;
        this.step = step;
        this.steps = steps;
        Default = defaultValue;
        this.format = format;
        this.changed = changed;
    }

    public float Value => steps == null ? Slider.value : shown;

    /// <summary>
    /// Shows a value without reporting it as a change
    /// </summary>
    public void Show(float value)
    {
        if (steps != null)
        {
            var position = steps.PositionOf(value);
            Slider.SetValueWithoutNotify(position);
            shown = Mathf.Clamp(value, steps.ValueAt(0), steps.ValueAt((int) Slider.maxValue));
            valueText.text = format(shown);
            return;
        }

        Slider.SetValueWithoutNotify(Mathf.Clamp(value, Slider.minValue, Slider.maxValue));
        valueText.text = format(Slider.value);
    }

    /// <summary>
    /// Moves one step left or right, like the row's arrow buttons
    /// </summary>
    public void Step(int direction)
    {
        if (steps == null) Set(Value + direction * step);
        else SetPosition(PositionFrom(direction));
    }

    /// <summary>
    /// Moves the slider to the step nearest <paramref name="value"/> as dragging it there would, for the tests
    /// </summary>
    public void DragTo(float value) => Slider.value = steps == null ? value : steps.PositionOf(value);

    /// <summary>
    /// Goes back to the default, like the row's reset button
    /// </summary>
    public void Reset() => Set(Default);

    private void Set(float value)
    {
        Show(value);
        changed(Value);
    }

    /// <summary>
    /// The position one step from the value shown. A value between two steps goes to the next one that way.
    /// </summary>
    private int PositionFrom(int direction)
    {
        var position = steps!.PositionOf(shown);
        var at = steps.ValueAt(position);
        if (direction > 0 ? at <= shown : at >= shown) position += direction;
        return (int) Mathf.Clamp(position, Slider.minValue, Slider.maxValue);
    }

    private void SetPosition(int position)
    {
        Slider.SetValueWithoutNotify(position);
        shown = steps!.ValueAt(position);
        valueText.text = format(shown);
        changed(shown);
    }

    public static SliderRow Clone(ChallengeEditorSliderPanel template, Transform parent, string name, string label,
        string icon, float min, float max, float step, float defaultValue, Func<float, string> format,
        Action<float> changed) =>
        Clone(template, parent, name, label, icon, min, max, step, null, defaultValue, format, changed);

    /// <summary>
    /// A row whose slider stops at <paramref name="steps"/>' values, from position 0 to <paramref name="lastPosition"/>
    /// </summary>
    public static SliderRow Clone(ChallengeEditorSliderPanel template, Transform parent, string name, string label,
        string icon, int lastPosition, Steps steps, float defaultValue, Func<float, string> format,
        Action<float> changed) =>
        Clone(template, parent, name, label, icon, 0, lastPosition, 1, steps, defaultValue, format, changed);

    private static SliderRow Clone(ChallengeEditorSliderPanel template, Transform parent, string name, string label,
        string icon, float min, float max, float step, Steps? steps, float defaultValue, Func<float, string> format,
        Action<float> changed)
    {
        var row = EditorRows.CloneRow(template, parent, name, label, icon, out var panel);
        var slider = panel.slider;
        var valueText = panel.valueTxt;
        var left = panel.leftBtn;
        var right = panel.rightBtn;
        var reset = panel.defaultBtn;
        var notch = panel.defNotch;
        Object.DestroyImmediate(panel);

        slider.onValueChanged = new Slider.SliderEvent();
        slider.wholeNumbers = true;
        slider.minValue = min;
        slider.maxValue = max;

        var result = new SliderRow(row, icon, slider, valueText, step, steps, defaultValue, format, changed);
        slider.onValueChanged.AddListener(Listeners.Wrap<float>(value =>
        {
            if (steps != null)
            {
                result.SetPosition((int) Mathf.Clamp(Mathf.Round(value), min, max));
                return;
            }

            // Dragging lands on the step too, like the arrows, Random and the share codes (#171)
            var snapped = Mathf.Clamp(min + Mathf.Round((value - min) / step) * step, min, max);
            if (!Mathf.Approximately(snapped, value)) slider.SetValueWithoutNotify(snapped);
            valueText.text = format(snapped);
            changed(snapped);
        }));

        left.onClick = new Button.ButtonClickedEvent();
        left.onClick.AddListener(Listeners.Wrap(() => result.Step(-1)));
        right.onClick = new Button.ButtonClickedEvent();
        right.onClick.AddListener(Listeners.Wrap(() => result.Step(1)));
        reset.onClick = new Button.ButtonClickedEvent();
        reset.onClick.AddListener(Listeners.Wrap(result.Reset));

        if (notch != null)
        {
            var notchRect = notch.GetComponent<RectTransform>();
            var at = steps == null ? defaultValue : steps.PositionOf(defaultValue);
            var normalized = (at - min) / (max - min);
            notchRect.anchorMin = notchRect.anchorMax = new Vector2(normalized, 0.5f);
            notchRect.anchoredPosition = new Vector2(0, notchRect.anchoredPosition.y);
        }

        result.Show(defaultValue);
        return result;
    }
}

/// <summary>
/// Helpers for building rows that look like the Challenge Editor's own
/// </summary>
public static class EditorRows
{
    /// <summary>
    /// Where the slider sits in a row, used to place other controls in the same column
    /// </summary>
    public const float ControlX = -1328;

    /// <summary>
    /// The icon of every speed row (Boss Speed, Speed per Tier, a tier's own speed) and of every health row: arrows and
    /// a heart, like the website's Studio, so the two kinds can't be mixed up at a glance (#306)
    /// </summary>
    public const string SpeedIcon = VanillaSprites.GoFastForwardIcon;
    public const string HealthIcon = VanillaSprites.LivesIcon;
    public const float ControlWidth = 1990;
    public const float RowHeight = 200;

    /// <summary>
    /// A round reset button at the end of a row, where the slider rows have theirs
    /// </summary>
    public static ModHelperButton ResetButton(GameObject row, string name, Action action)
    {
        var button = ModHelperButton.Create(new Info(name, -132, 0, 180, 180)
        {
            Anchor = new Vector2(1, 0.5f), Pivot = new Vector2(0.5f, 0.5f)
        }, VanillaSprites.RestartBtn, Listeners.Wrap(action));
        button.transform.SetParent(row.transform, false);
        return button;
    }

    /// <summary>
    /// Copies a slider row, relabels it and gives it a new icon. The vanilla row component is returned so the caller
    /// can take what it needs before removing it.
    /// </summary>
    internal static GameObject CloneRow(ChallengeEditorSliderPanel template, Transform parent, string name, string label,
        string icon, out ChallengeEditorSliderPanel panel)
    {
        var row = Object.Instantiate(template.gameObject, parent, false);
        row.name = name;
        row.SetActive(true);
        panel = row.GetComponent<ChallengeEditorSliderPanel>();

        SetText(row.transform.Find("Lbl")?.GetComponent<TMP_Text>(), label);
        row.transform.Find("Image")?.GetComponent<Image>()?.SetSprite(icon);
        return row;
    }

    /// <summary>
    /// A row with only the label and icon of a slider row, for custom controls
    /// </summary>
    public static GameObject LabelRow(ChallengeEditorSliderPanel template, Transform parent, string name, string label,
        string icon)
    {
        var row = CloneRow(template, parent, name, label, icon, out var panel);
        Object.DestroyImmediate(panel);
        foreach (var child in new[] {"LeftBtn", "RightBtn", "DefaultBtn", "Slider"})
        {
            var transform = row.transform.Find(child);
            if (transform != null) Object.DestroyImmediate(transform.gameObject);
        }

        return row;
    }

    /// <summary>
    /// Turns the game's localizer off for a text that is already translated: it would take the text for a key, change
    /// it back or space out its letters ("CHIMPS", a colour like #C8D8FF). The text gets the language's font, which
    /// the localizer would have given it (#244).
    /// </summary>
    public static void KeepAsIs(TMP_Text text)
    {
        var nkText = text.TryCast<NK_TextMeshProUGUI>();
        if (nkText == null) return;
        nkText.AutoLocalize = false;
        nkText.localizeKey = "";
        LanguageText.UseLanguageFont(text);
    }

    /// <summary>
    /// Sets the text of a (possibly localized) game text without the localizer changing it back, with its tags
    /// working in Arabic too
    /// </summary>
    public static void SetText(TMP_Text? text, string value)
    {
        if (text == null) return;
        KeepAsIs(text);
        text.text = value;
        LanguageText.FixTags(text, value);
    }

    /// <summary>
    /// Adds a small info button on the row's icon that explains the option in a popup. Clicking the icon works too.
    /// </summary>
    public static ModHelperButton AddInfo(GameObject row, string titleKey, string textKey)
    {
        var action = Listeners.Wrap(() => ShowInfo(titleKey, textKey));
        var icon = row.transform.Find("Image");
        var button = ModHelperButton.Create(new Info(InfoName, 0, 0, 100, 100)
        {
            Anchor = new Vector2(0, 0.5f), Pivot = new Vector2(0.5f, 0.5f)
        }, VanillaSprites.InfoBtn2, action);
        button.transform.SetParent(icon != null ? icon : row.transform, false);
        if (icon != null)
        {
            // Top right corner of the icon
            var rect = button.RectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(1, 1);
            rect.anchoredPosition = new Vector2(-15, -15);
            var iconButton = icon.gameObject.GetComponent<Button>() ?? icon.gameObject.AddComponent<Button>();
            iconButton.onClick = new Button.ButtonClickedEvent();
            iconButton.onClick.AddListener(action);
        }

        return button;
    }

    public const string InfoName = "Info";

    /// <summary>How big the i next to a choice is</summary>
    public const float ChoiceInfoSize = 120;

    /// <summary>
    /// Adds an info button on <paramref name="row"/> at <paramref name="x"/> (from the row's right edge, like
    /// <see cref="ControlInfo"/>) that explains a choice of the row's control in more detail than the row's own i,
    /// like what each CHIMPS round set tests (#157)
    /// </summary>
    public static ModHelperButton AddChoiceInfo(GameObject row, string name, float x, string titleKey, string textKey)
    {
        var button = ModHelperButton.Create(new Info(name, x, 0, ChoiceInfoSize, ChoiceInfoSize)
        {
            Anchor = new Vector2(1, 0.5f), Pivot = new Vector2(0.5f, 0.5f)
        }, VanillaSprites.InfoBtn2, Listeners.Wrap(() => ShowInfo(titleKey, textKey)));
        button.transform.SetParent(row.transform, false);
        return button;
    }

    /// <summary>The width of the frame around an opened dropdown list</summary>
    public const float ListFrame = 8;

    /// <summary>The radius of the opened list's rounded corners</summary>
    public const int ListFrameRadius = 28;

    /// <summary>The name of the frame's object, the last child of the dropdown's list</summary>
    public const string ListFrameName = "ListFrame";

    private static Sprite? listFillSprite;
    private static Sprite? listFrameSprite;

    /// <summary>
    /// Rounded corners and a white frame for the dropdown's opened list, so it stands out from the rows behind it. The
    /// list masks its entries with its own shape, so the entries get the rounded corners too and the frame lies just
    /// inside the edge.
    /// </summary>
    public static void FrameList(ModHelperDropdown dropdown)
    {
        var list = dropdown.TemplatePanel.gameObject;
        // The game's canvas counts far fewer pixels per unit than a sprite's 100, which would shrink the corners to
        // a few units: this gives them their size in units
        var unitScale = (list.GetComponentInParent<Canvas>()?.referencePixelsPerUnit ?? 100) / 100f;
        var background = list.GetComponent<Image>();
        if (background != null)
        {
            background.sprite = listFillSprite ??= RoundedSprite(false);
            background.type = Image.Type.Sliced;
            background.pixelsPerUnitMultiplier = unitScale;
        }

        var frame = new GameObject(ListFrameName);
        frame.transform.SetParent(list.transform, false);
        var rect = frame.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        var image = frame.AddComponent<Image>();
        image.sprite = listFrameSprite ??= RoundedSprite(true);
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = unitScale;
        image.color = Color.white;
        image.raycastTarget = false;
        frame.transform.SetAsLastSibling();

        // The entries keep clear of the frame
        var text = dropdown.Dropdown.itemText;
        if (text != null) text.margin = new Vector4(ListFrame * 3, 0, ListFrame * 3, 0);

        // The shown entry keeps clear of the arrow: a longer one ran into it in every language (#267)
        var caption = dropdown.Dropdown.captionText;
        var arrow = dropdown.transform.Find("Arrow")?.GetComponent<RectTransform>();
        if (caption != null && arrow != null)
        {
            var arrowLeft = caption.transform.InverseTransformPoint(arrow.TransformPoint(new Vector3(arrow.rect.xMin, 0))).x;
            var room = Mathf.Max(0, caption.rectTransform.rect.xMax - arrowLeft + ListFrame);
            caption.margin = new Vector4(ListFrame * 3, caption.margin.y, room, caption.margin.w);
        }
    }

    /// <summary>A white square with rounded corners, sliced, for a panel of any size</summary>
    internal static Sprite RoundedFill => listFillSprite ??= RoundedSprite(false);

    /// <summary>
    /// A white square with rounded corners, or only its <see cref="ListFrame"/> wide edge, sliced so the corners keep
    /// their shape at any size
    /// </summary>
    private static Sprite RoundedSprite(bool ring)
    {
        const int size = ListFrameRadius * 2 + 4;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontUnloadUnusedAsset
        };
        var half = size / 2f;
        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            var point = new Vector2(x + 0.5f - half, y + 0.5f - half);
            var alpha = Mathf.Clamp01(0.5f - RoundedBox(point, half, ListFrameRadius));
            if (ring) alpha -= Mathf.Clamp01(0.5f - RoundedBox(point, half - ListFrame, ListFrameRadius - ListFrame));
            texture.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(alpha)));
        }
        texture.Apply();
        var border = ListFrameRadius + 1;
        var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0,
            SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        sprite.name = ring ? "CbcListFrame" : "CbcListFill";
        sprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
        return sprite;
    }

    /// <summary>How far <paramref name="point"/> is outside a square of half size <paramref name="half"/> with rounded corners</summary>
    private static float RoundedBox(Vector2 point, float half, float radius)
    {
        var qx = Mathf.Abs(point.x) - half + radius;
        var qy = Mathf.Abs(point.y) - half + radius;
        return new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - radius;
    }

    /// <summary>Where the right edge of a control made with <see cref="ControlInfo"/> and no offset is</summary>
    public static float ControlRight(float width) => ControlX - (ControlWidth - width) / 2 + width / 2;

    public static void ShowInfo(string titleKey, string textKey) =>
        PopupScreen.instance.SafelyQueue(screen =>
            screen.ShowOkPopup(LanguageText.ForGameText($"<b>{titleKey.T()}</b>\n\n{textKey.T()}"), null));

    /// <summary>The name of the i on a boss's icon, with the boss's name after it; not <see cref="InfoName"/></summary>
    public const string BossInfoName = "BossInfo";

    /// <summary>
    /// A small i in the top right corner of a boss's icon that tells what the boss does and how to beat it (#305). It is
    /// a button of its own, so pressing it doesn't pick the boss. There is none on Random, so a boss that is still a
    /// secret is never given away.
    /// </summary>
    public static ModHelperButton AddBossInfo(Transform icon, BossType boss, float size)
    {
        var button = ModHelperButton.Create(new Info($"{BossInfoName}{boss}", 0, 0, size, size)
        {
            Anchor = new Vector2(1, 1), Pivot = new Vector2(1, 1)
        }, VanillaSprites.InfoBtn2, Listeners.Wrap(() => ShowBossInfo(boss)));
        button.transform.SetParent(icon, false);
        return button;
    }

    /// <summary>
    /// The game's own description of the boss, so it is the game's words in the player's language, and then a short tip
    /// of ours on what counters it. A boss the game has no description for gets the tip alone.
    /// </summary>
    public static void ShowBossInfo(BossType boss) =>
        PopupScreen.instance.SafelyQueue(screen =>
            screen.ShowOkPopup(LanguageText.ForGameText(BossInfoText(boss)), null));

    /// <summary>The text of <see cref="ShowBossInfo"/>: the boss's name, the game's description and the tip</summary>
    public static string BossInfoText(BossType boss)
    {
        var key = $"{boss}InfoPanelDescription";
        var description = key.T();
        var text = $"<b>{boss}</b>";
        if (!string.IsNullOrWhiteSpace(description) && description != key) text += $"\n\n{description.Trim()}";
        if (Texts.BossTip(boss) is { } tip) text += $"\n\n<b>{Texts.BossTipLabel.T()}</b> {tip.T()}";
        return text;
    }

    /// <summary>
    /// Info for a control placed where a row's slider would be
    /// </summary>
    public static Info ControlInfo(string name, float width = ControlWidth, float height = 160, float offset = 0) =>
        new(name, ControlX - (ControlWidth - width) / 2 + offset, 0, width, height)
        {
            Anchor = new Vector2(1, 0.5f), Pivot = new Vector2(0.5f, 0.5f)
        };
}
