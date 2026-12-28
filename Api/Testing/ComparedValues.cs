using System;
using System.Globalization;

namespace CustomBossChallenge.Api.Testing;

/// <summary>Says what two values that should have been equal are. Kept free of the game's types for the unit tests</summary>
internal static class ComparedValues
{
    internal static string Tell(object? actual, object? expected)
    {
        var (is_, should) = (Text(actual), Text(expected));
        // 5 and 5: an int and a float are never equal as objects
        return is_ == should ? $"{is_} ({Kind(actual)}), expected {should} ({Kind(expected)})" : $"{is_}, expected {should}";
    }

    private static string Text(object? value) => value switch
    {
        null => "null",
        string text => $"\"{text}\"",
        IFormattable number => number.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? ""
    };

    private static string Kind(object? value) => value?.GetType().Name ?? "null";
}
