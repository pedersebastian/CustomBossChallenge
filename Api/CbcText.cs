namespace CustomBossChallenge.Api;

/// <summary>
/// What a boss mod can ask of CBC's text layer (#372). The mod's own texts are Mod Helper localization keys of its own
/// (<c>ModContent.Localize&lt;TheMod&gt;(key, english)</c>, with its own <c>Localization/</c> files), which CBC doesn't
/// translate; the only thing it adds is the Arabic shaping the game's own texts have.
/// </summary>
public static class CbcText
{
    /// <summary>
    /// A translated text as the game keeps its own Arabic: letters joined and in the order they are shown, numbers, Latin
    /// words and <c>{0}</c> left to right. Mod Helper shows a mod's translations as they are written, which in Arabic is
    /// backwards with loose letters: pass a text through this before it goes on screen. Other languages come back as they are.
    /// </summary>
    public static string Shape(string text) => Menus.LanguageText.Shape(text);
}
