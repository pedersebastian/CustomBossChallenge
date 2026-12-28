using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace CustomBossChallenge.Api;

/// <summary>
/// What a boss mod's DLL uses of the boss API, and the newest release any of it came with (Api/Members.txt). A mod that uses
/// something newer than its <c>MinCbcVersion</c> loads on the older Custom Boss Challenge it says it runs on, and fails there in
/// the middle of a match, which its author, who has the newest, never sees.
/// </summary>
internal static class ApiUse
{
    private const string Resource = "CustomBossChallenge.Members.txt";
    private const string Testing = "CustomBossChallenge.Api.Testing.";
    private const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private static Dictionary<string, Version>? members;

    /// <summary>The members of the API by their documentation id, with the release each came with</summary>
    internal static IReadOnlyDictionary<string, Version> Members => members ??= Read(ListOf(typeof(ApiUse).Assembly));

    private static string ListOf(Assembly cbc)
    {
        using var stream = cbc.GetManifestResourceStream(Resource);
        if (stream == null) return "";
        using var reader = new System.IO.StreamReader(stream);
        return reader.ReadToEnd();
    }

    internal static Dictionary<string, Version> Read(string list) => list.Split('\n')
        .Select(line => line.Trim()).Where(line => line.Length > 0 && line[0] != '#').Select(line => line.Split(' ', 2))
        .ToDictionary(parts => parts[1], parts => Version.Parse(parts[0]), StringComparer.Ordinal);

    /// <summary>
    /// What is wrong with the lowest version a boss mod says it runs on, or null: the names of what it uses that is newer
    /// </summary>
    internal static string? Problem(Assembly mod, string? minCbcVersion, IReadOnlyDictionary<string, Version> since)
    {
        if (!Version.TryParse(minCbcVersion, out var min)) min = new Version(0, 0, 0);
        var newer = UsedIds(mod, since).Distinct().Where(id => since[id] > min).OrderBy(id => id[2..], StringComparer.Ordinal).ToList();
        if (newer.Count == 0) return null;
        var needed = newer.Max(id => since[id]);
        var names = newer.Select(Name).Distinct().ToList();
        return $"MinCbcVersion is {minCbcVersion ?? "not set"}, but the mod uses what came with {needed}: {string.Join(", ", names.Take(5))}" +
               $"{(names.Count > 5 ? $" and {names.Count - 5} more" : "")}. Set MinCbcVersion to \"{needed}\", or players with an older version get errors in a match.";
    }

    private static string Name(string id)
    {
        var name = id[2..].Split('(')[0];
        var type = name.LastIndexOf('.', name.LastIndexOf('.') - 1);
        return id[0] == 'T' ? name[(name.LastIndexOf('.') + 1)..] : name[(type + 1)..];
    }

    /// <summary>The ids in <paramref name="since"/> that the DLL refers to, or has a member of its own in place of</summary>
    private static IEnumerable<string> UsedIds(Assembly mod, IReadOnlyDictionary<string, Version> since)
    {
        foreach (var member in References(mod).Concat(Overridden(mod)))
        {
            foreach (var id in IdsOf(member))
            {
                // The tests of a mod are in its Debug build only, which its author runs with the newest
                if (since.ContainsKey(id) && !id[2..].StartsWith(Testing, StringComparison.Ordinal)) yield return id;
            }
        }
    }

    /// <summary>The types and members of other DLLs that this one names: its TypeRef and MemberRef tables, whole</summary>
    private static IEnumerable<MemberInfo> References(Assembly mod)
    {
        foreach (var table in new[] {0x01000000, 0x0A000000})
        {
            for (var row = 1; row < 0x00FFFFFF; row++)
            {
                MemberInfo? member = null;
                try
                {
                    member = mod.ManifestModule.ResolveMember(table | row);
                }
                catch (ArgumentOutOfRangeException)
                {
                    break;
                }
                catch (Exception)
                {
                    // Of a DLL that isn't here, or a generic one that needs its type's arguments: not this API's
                }

                if (member != null) yield return member;
            }
        }
    }

    /// <summary>What the mod's own types put in place of: a hook that an older version would never call</summary>
    private static IEnumerable<MemberInfo> Overridden(Assembly mod)
    {
        Type[] types;
        try
        {
            types = mod.GetTypes();
        }
        catch (ReflectionTypeLoadException e)
        {
            types = e.Types.Where(type => type != null).ToArray()!;
        }

        foreach (var method in types.SelectMany(type => type.GetMethods(Declared)))
        {
            if (method.IsVirtual && method.GetBaseDefinition() is { } first && first != method && first.Module != method.Module) yield return first;
        }
    }

    /// <summary>The documentation ids of a member: its own, that of the property it is an accessor of, and its type's</summary>
    internal static IEnumerable<string> IdsOf(MemberInfo member)
    {
        if (member is Type type)
        {
            yield return "T:" + NameOf(type);
            yield break;
        }

        if (member.DeclaringType is not { } owner) yield break;
        yield return "T:" + NameOf(owner);
        var prefix = NameOf(owner) + ".";
        switch (member)
        {
            case FieldInfo:
                yield return "F:" + prefix + member.Name;
                break;
            case MethodBase method:
                if (method.IsSpecialName && (method.Name.StartsWith("get_") || method.Name.StartsWith("set_"))) yield return "P:" + prefix + method.Name[4..];
                if (method.IsSpecialName && (method.Name.StartsWith("add_") || method.Name.StartsWith("remove_"))) yield return "E:" + prefix + method.Name[(method.Name.IndexOf('_') + 1)..];
                // The one the mod calls may be for its own types: the documentation has the one with the type parameters
                if (method is MethodInfo {IsGenericMethod: true, IsGenericMethodDefinition: false} made) method = made.GetGenericMethodDefinition();
                var parameters = method.GetParameters();
                yield return "M:" + prefix + method.Name.Replace('.', '#') + (method.IsGenericMethodDefinition ? "``" + method.GetGenericArguments().Length : "") +
                             (parameters.Length == 0 ? "" : "(" + string.Join(",", parameters.Select(parameter => NameOf(parameter.ParameterType))) + ")");
                break;
        }
    }

    private static string NameOf(Type type)
    {
        if (type.IsByRef) return NameOf(type.GetElementType()!) + "@";
        if (type.IsArray) return NameOf(type.GetElementType()!) + (type.GetArrayRank() == 1 ? "[]" : "[" + string.Join(",", Enumerable.Repeat("0:", type.GetArrayRank())) + "]");
        if (type.IsGenericParameter) return (type.DeclaringMethod != null ? "``" : "`") + type.GenericParameterPosition;
        if (type.IsGenericType && !type.IsGenericTypeDefinition)
        {
            var name = type.GetGenericTypeDefinition().FullName!;
            return name[..name.IndexOf('`')].Replace('+', '.') + "{" + string.Join(",", type.GetGenericArguments().Select(NameOf)) + "}";
        }

        return (type.FullName ?? type.Name).Replace('+', '.');
    }
}
