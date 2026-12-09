// Keeps only the boss API in CustomBossChallenge.xml (#400): the public and protected types and members of
// CustomBossChallenge.Api and CustomBossChallenge.Api.Testing, read from the built DLL's metadata without loading it.
// The compiler documents everything, the mod's insides too, and an author's editor would show internal types and
// Config.* as if a boss mod could use them. tools/ApiDocs.targets runs this on a Release build; running it again
// changes nothing.
//
//   dotnet fsi tools/Filter-ApiDocs.fsx <CustomBossChallenge.dll> <CustomBossChallenge.xml>

open System
open System.Collections.Generic
open System.IO
open System.Reflection
open System.Reflection.Metadata
open System.Reflection.PortableExecutable
open System.Xml.Linq

let args = fsi.CommandLineArgs |> Array.skip 1
if args.Length <> 2 then
    eprintfn "Usage: dotnet fsi tools/Filter-ApiDocs.fsx <dll> <xml>"
    exit 2
let dll, docs = args[0], args[1]

let visibleMethod (attributes: MethodAttributes) =
    match attributes &&& MethodAttributes.MemberAccessMask with
    | MethodAttributes.Public | MethodAttributes.Family | MethodAttributes.FamORAssem -> true
    | _ -> false

/// Visible types by their documentation name (nested types joined with '.'), with their visible members' names
let visible = Dictionary<string, HashSet<string>>(StringComparer.Ordinal)
do
    use stream = File.OpenRead dll
    use pe = new PEReader(stream)
    let md = pe.GetMetadataReader()

    let rec name (t: TypeDefinition) =
        let own = md.GetString t.Name
        let outer = t.GetDeclaringType()
        if outer.IsNil then md.GetString t.Namespace + "." + own else name (md.GetTypeDefinition outer) + "." + own

    let rec typeVisible (t: TypeDefinition) =
        let access = t.Attributes &&& TypeAttributes.VisibilityMask
        let outer = t.GetDeclaringType()
        if outer.IsNil then access = TypeAttributes.Public
        else
            (access = TypeAttributes.NestedPublic || access = TypeAttributes.NestedFamily || access = TypeAttributes.NestedFamORAssem)
            && typeVisible (md.GetTypeDefinition outer)

    for handle in md.TypeDefinitions do
        let t = md.GetTypeDefinition handle
        let full = name t
        if full.StartsWith("CustomBossChallenge.Api.", StringComparison.Ordinal) && typeVisible t then
            let members = HashSet<string>(StringComparer.Ordinal)
            for m in t.GetMethods() do
                let method = md.GetMethodDefinition m
                // The documentation writes .ctor as #ctor
                if visibleMethod method.Attributes then members.Add((md.GetString method.Name).Replace('.', '#')) |> ignore
            for f in t.GetFields() do
                let field = md.GetFieldDefinition f
                match field.Attributes &&& FieldAttributes.FieldAccessMask with
                | FieldAttributes.Public | FieldAttributes.Family | FieldAttributes.FamORAssem ->
                    members.Add(md.GetString field.Name) |> ignore
                | _ -> ()
            for p in t.GetProperties() do
                let property = md.GetPropertyDefinition p
                let accessors = property.GetAccessors()
                let seen (h: MethodDefinitionHandle) = not h.IsNil && visibleMethod (md.GetMethodDefinition h).Attributes
                if seen accessors.Getter || seen accessors.Setter then members.Add(md.GetString property.Name) |> ignore
            for e in t.GetEvents() do
                let ev = md.GetEventDefinition e
                let adder = ev.GetAccessors().Adder
                if not adder.IsNil && visibleMethod (md.GetMethodDefinition adder).Attributes then
                    members.Add(md.GetString ev.Name) |> ignore
            visible[full] <- members

/// Whether a documentation id ("M:Ns.Type.Member(System.Int32)") is of the API
let keep (id: string) =
    if id.Length < 3 || id[1] <> ':' then false
    else
        let mutable path = id.Substring 2
        let paren = path.IndexOf '('
        if paren >= 0 then path <- path.Substring(0, paren)
        let generic = path.IndexOf("``", StringComparison.Ordinal)
        if generic >= 0 then path <- path.Substring(0, generic)
        if id[0] = 'T' then visible.ContainsKey path
        else
            let dot = path.LastIndexOf '.'
            dot > 0
            && (match visible.TryGetValue(path.Substring(0, dot)) with
                | true, members -> members.Contains(path.Substring(dot + 1))
                | _ -> false)

let document = XDocument.Load docs
let members = document.Root.Element(XName.Get "members")
let gone = members.Elements(XName.Get "member") |> Seq.filter (fun m -> not (keep (m.Attribute(XName.Get "name").Value))) |> Seq.toList
for m in gone do m.Remove()
if not gone.IsEmpty then document.Save docs
printfn "Filter-ApiDocs: kept %d members of the boss API, removed %d" (Seq.length (members.Elements(XName.Get "member"))) gone.Length
