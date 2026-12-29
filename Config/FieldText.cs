using System.Linq;

namespace CustomBossChallenge.Config;

/// <summary>
/// What is typed in the Boss Creator's lists of numbers (Spawn Rounds, Custom Skulls). Keyboards for other scripts have
/// digits, commas and points of their own, which look like the plain ones but are read as no number, so the list would
/// quietly lose them. Read as a whole when the edit ends, not as each character is typed: a filter on the field
/// (onValidateInput) gets its character through Il2Cpp's delegates, which only bring those of the computer's own code page.
/// </summary>
public static class FieldText
{
    /// <summary>The text with plain characters</summary>
    public static string Plain(string typed) => string.Concat(typed.Select(Plain));

    /// <summary>The plain character for one of another script or of full width; any other is itself</summary>
    public static char Plain(char typed) => typed switch
    {
        // Full width, as Japanese and Chinese keyboards type them
        >= '\uFF01' and <= '\uFF5E' => (char) (typed - '\uFF01' + '!'),
        '\u3000' => ' ',
        '\u3001' => ',',
        '\u3002' => '.',
        // Arabic and Persian
        >= '\u0660' and <= '\u0669' => (char) (typed - '\u0660' + '0'),
        >= '\u06F0' and <= '\u06F9' => (char) (typed - '\u06F0' + '0'),
        '\u060C' => ',',
        '\u066A' => '%',
        '\u066B' => '.',
        // The minus sign
        '\u2212' => '-',
        _ => typed
    };
}
