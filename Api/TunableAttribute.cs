using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;

namespace CustomBossChallenge.Api;

/// <summary>
/// A number of your boss that you try out: put it on a static field or property of your mod, and change it from Mod Helper's
/// console while the game runs. <c>boss set MyBoss</c> lists them, and <c>boss set MyBoss StealShare 0.2</c> changes one. What a hook
/// reads changes at once; what its models are made with, such as <see cref="ModCustomBoss.TierHealth"/>, at the next match.
/// Nothing is saved: when it is right, write it in the code. Not for a <c>const</c> or <c>readonly</c> one, which the compiler
/// has built in. Since CBC 2.19.0.
/// <code>
/// [Tunable] internal static float StealShare = 0.1f;
/// </code>
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class TunableAttribute : Attribute
{
}

/// <summary>The values of a mod with <see cref="TunableAttribute"/>, and the change of one from text</summary>
internal sealed class TunableValue
{
    private static readonly Dictionary<MemberInfo, object?> First = [];

    private readonly MemberInfo member;

    private TunableValue(MemberInfo member)
    {
        this.member = member;
        First.TryAdd(member, Now);
    }

    public string Name => member.Name;

    /// <summary>With its class, for two of the same name</summary>
    public string FullName => $"{member.DeclaringType?.Name}.{member.Name}";

    public Type Type => member is FieldInfo found ? found.FieldType : ((PropertyInfo) member).PropertyType;

    public object? Now => member is FieldInfo found ? found.GetValue(null) : ((PropertyInfo) member).GetValue(null);

    public bool Changed => !Equals(Now, First[member]);

    public string Text => Write(Now);

    public string FirstText => Write(First[member]);

    private void Put(object? value)
    {
        if (member is FieldInfo found) found.SetValue(null, value);
        else ((PropertyInfo) member).SetValue(null, value);
    }

    public void Reset() => Put(First[member]);

    /// <summary>Changes it to what a text says</summary>
    /// <returns>Null, or why it can't be</returns>
    public string? Set(string text)
    {
        if (Read(Type, text) is not { } value) return $"\"{text}\" is no {NameOf(Type)}" + (text.Contains(',') ? ": write the decimals after a point" : "");
        try
        {
            Put(value);
            return null;
        }
        catch (TargetInvocationException e)
        {
            return $"{FullName} didn't take it: {e.InnerException?.Message}";
        }
    }

    /// <summary>All of an assembly, by name; and why one that has the attribute can't be changed</summary>
    public static List<TunableValue> In(Assembly assembly, out List<string> problems) => In(TypesOf(assembly), out problems);

    internal static List<TunableValue> In(IEnumerable<Type> types, out List<string> problems)
    {
        var found = new List<TunableValue>();
        problems = [];
        const BindingFlags all = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        foreach (var member in types.SelectMany(type => type.GetFields(all).Cast<MemberInfo>().Concat(type.GetProperties(all))))
        {
            if (!member.IsDefined(typeof(TunableAttribute), false)) continue;
            if (Problem(member) is { } problem) problems.Add($"{member.DeclaringType?.Name}.{member.Name} {problem}");
            else found.Add(new TunableValue(member));
        }

        found.Sort((one, other) => string.CompareOrdinal(one.FullName, other.FullName));
        return found;
    }

    private static string? Problem(MemberInfo member)
    {
        var type = member is FieldInfo {FieldType: var fieldType} ? fieldType : ((PropertyInfo) member).PropertyType;
        if (member.DeclaringType?.ContainsGenericParameters == true) return "is in a generic class";
        if (member is FieldInfo {IsLiteral: true}) return "is const: make it a static field";
        if (member is FieldInfo {IsInitOnly: true}) return "is readonly";
        if (member is FieldInfo {IsStatic: false} || member is PropertyInfo {GetMethod.IsStatic: false}) return "isn't static";
        if (member is PropertyInfo property && (property.GetMethod == null || property.SetMethod == null)) return "has no get and set";
        return NameOf(type) == null ? "is no number, true/false, text or enum" : null;
    }

    private static string? NameOf(Type type) =>
        type.IsEnum ? type.Name + " (" + string.Join(", ", Enum.GetNames(type)) + ")" :
        type == typeof(int) || type == typeof(long) ? "whole number" :
        type == typeof(float) || type == typeof(double) ? "number" :
        type == typeof(bool) ? "true or false" :
        type == typeof(string) ? "text" : null;

    private static object? Read(Type type, string text)
    {
        var plain = CultureInfo.InvariantCulture;
        if (type == typeof(string)) return text;
        if (type == typeof(bool)) return bool.TryParse(text, out var yes) ? yes : null;
        if (type == typeof(int)) return int.TryParse(text, NumberStyles.AllowLeadingSign, plain, out var whole) ? whole : null;
        if (type == typeof(long)) return long.TryParse(text, NumberStyles.AllowLeadingSign, plain, out var big) ? big : null;
        if (type == typeof(float)) return float.TryParse(text, NumberStyles.Float, plain, out var single) && float.IsFinite(single) ? single : null;
        if (type == typeof(double)) return double.TryParse(text, NumberStyles.Float, plain, out var real) && double.IsFinite(real) ? real : null;
        return type.IsEnum && Enum.TryParse(type, text, true, out var named) && Enum.IsDefined(type, named!) ? named : null;
    }

    private static string Write(object? value) => value switch
    {
        null => "null",
        bool yes => yes ? "true" : "false",
        IFormattable number => number.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? ""
    };

    private static IEnumerable<Type> TypesOf(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException e)
        {
            return e.Types.OfType<Type>();
        }
    }
}
