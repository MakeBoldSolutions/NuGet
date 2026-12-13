using System.Globalization;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

var root = Path.GetFullPath(args[0]);
var output = Path.GetFullPath(args[1]);
if (!output.StartsWith(Path.Combine(root, "artifacts") + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("Generated documentation must stay in this repository's artifacts directory.");
Directory.CreateDirectory(output);
await DocumentationExamples.VerifyAsync();
var catalog = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "eng/packages.json")));
var references = new Dictionary<string, string>();
var packages = new List<PackageApi>();
foreach (var entry in catalog.RootElement.GetProperty("packages").EnumerateArray())
{
    var id = entry.GetProperty("id").GetString()!;
    var slug = entry.GetProperty("docsSlug").GetString()!;
    var assembly = Assembly.Load(new AssemblyName(id));
    var xml = XDocument.Load(Path.ChangeExtension(assembly.Location, ".xml")).Descendants("member")
        .Where(node => node.Attribute("name") is not null)
        .GroupBy(node => (string)node.Attribute("name")!)
        .ToDictionary(group => group.Key, group => group.First());
    var types = assembly.GetExportedTypes().OrderBy(type => type.FullName, StringComparer.Ordinal).ToArray();
    var package = new PackageApi(id, slug, entry.GetProperty("project").GetString()!, types, xml);
    packages.Add(package);
    foreach (var type in types)
    {
        var url = $"/api/{slug}/types/{Api.Slug(type.Name)}-{Api.Hash(Api.Id(type))}/";
        references[Api.Id(type)] = url;
        foreach (var member in Api.Members(type))
            references[Api.Id(member)] = url + "#" + Api.Anchor(member);
    }
}
string Render(XNode? node)
{
    if (node is null) return "";
    if (node is XText text) return Regex.Replace(text.Value, @"\s+", " ");
    if (node is not XElement element) return "";
    var content = string.Concat(element.Nodes().Select(Render));
    return element.Name.LocalName switch
    {
        "see" or "seealso" when element.Attribute("cref") is { } reference =>
            references.TryGetValue(reference.Value, out var link)
                ? $"[{(string.IsNullOrWhiteSpace(content) ? Api.ReferenceName(reference.Value) : content)}]({link})"
                : $"`{Api.ReferenceName(reference.Value)}`",
        "see" or "seealso" when element.Attribute("href") is { } href => $"[{(content.Length > 0 ? content : href.Value)}]({href.Value})",
        "paramref" or "typeparamref" => $"`{element.Attribute("name")?.Value}`",
        "c" => "`" + content.Trim() + "`",
        "code" => "\n\n```csharp\n" + element.Value.Trim() + "\n```\n\n",
        "para" => "\n\n" + content.Trim() + "\n\n",
        "item" => "\n- " + content.Trim(),
        "br" => "\n",
        _ => content
    };
}
string Text(XElement? node, string name) => Render(node?.Element(name)).Trim();
void Write(string relative, string title, string package, string body, string source)
{
    var path = Path.Combine(output, relative);
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    var metadata = $"---\nlayout: layouts/doc.njk\ntitle: {JsonSerializer.Serialize(title)}\npackage: {package}\nsection: api\nsource: {JsonSerializer.Serialize(source)}\ntags: [docs, api]\n---\n\n";
    File.WriteAllText(path, metadata + body, new UTF8Encoding(false));
}
var manifest = new List<object>();
var symbols = new List<object>();
foreach (var package in packages)
{
    var index = new StringBuilder($"Complete exported API for **{package.Id}**. This reference is generated from its compiled assembly and XML comments. It includes public declarations even when a source summary has not yet been written.\n\n");
    index.AppendLine($"[Package guide](/packages/{package.Slug}/) · [All package APIs](/api/)\n");
    var count = 0;
    foreach (var group in package.Types.GroupBy(type => type.Namespace ?? "(global)").OrderBy(group => group.Key))
    {
        index.AppendLine("## " + group.Key + "\n");
        index.AppendLine("| Type | Kind |\n|---|---|");
        foreach (var type in group)
        {
            var id = Api.Id(type);
            var url = references[id];
            index.AppendLine($"| [`{Api.TypeName(type)}`]({url}) | {Api.Kind(type)} |");
            package.Xml.TryGetValue(id, out var documentation);
            symbols.Add(new { title = Api.TypeName(type), url, text = type.Namespace + " " + Text(documentation, "summary"), package = package.Slug, kind = "type" });
            var body = new StringBuilder();
            body.AppendLine($"Namespace: `{type.Namespace}`  \nAssembly: `{package.Id}`\n");
            body.AppendLine($"```csharp\n{Api.Signature(type)}\n```\n");
            body.AppendLine(Text(documentation, "summary") + "\n");
            if (Text(documentation, "remarks") is { Length: > 0 } remarks)
                body.AppendLine("## Remarks\n\n" + remarks + "\n");
            body.AppendLine($"[Source]({Api.Source(root, package.Project, type)}) · [Namespace and type index](/api/{package.Slug}/)\n");
            foreach (var member in Api.Members(type))
            {
                count++;
                package.Xml.TryGetValue(Api.Id(member), out var details);
                symbols.Add(new { title = Api.TypeName(type) + "." + member.Name, url = references[Api.Id(member)], text = Api.Signature(member) + " " + Text(details, "summary"), package = package.Slug, kind = "member" });
                body.AppendLine($"<h2 id=\"{Api.Anchor(member)}\">{WebUtility.HtmlEncode(member is ConstructorInfo ? type.Name.Split('`')[0] : member.Name)}</h2>\n");
                body.AppendLine($"```csharp\n{Api.Signature(member)}\n```\n");
                body.AppendLine(Text(details, "summary") + "\n");
                var parameters = member switch
                {
                    MethodBase method => method.GetParameters(),
                    PropertyInfo property => property.GetIndexParameters(),
                    _ => []
                };
                if (parameters.Length > 0)
                {
                    body.AppendLine("| Parameter | Type | Description |\n|---|---|---|");
                    foreach (var parameter in parameters)
                    {
                        var description = Render(details?.Elements("param").FirstOrDefault(node => (string?)node.Attribute("name") == parameter.Name)).Trim();
                        body.AppendLine($"| `{parameter.Name}` | `{Api.TypeName(parameter.ParameterType)}` | {description.Replace("|", "\\|").Replace("\n", " ")} |");
                    }
                    body.AppendLine();
                }
                foreach (var name in new[] { "returns", "value", "remarks", "example" })
                    if (Text(details, name) is { Length: > 0 } value)
                        body.AppendLine($"### {CultureInfo.InvariantCulture.TextInfo.ToTitleCase(name)}\n\n{value}\n");
                foreach (var exception in details?.Elements("exception") ?? [])
                    body.AppendLine($"Throws `{Api.ReferenceName((string?)exception.Attribute("cref") ?? "")}`: {Render(exception).Trim()}\n");
            }
            Write(url.Trim('/').Replace('/', Path.DirectorySeparatorChar) + ".md", Api.TypeName(type), package.Slug, body.ToString(), package.Project);
        }
        index.AppendLine();
    }
    Write($"api/{package.Slug}.md", package.Id + " API reference", package.Slug, index.ToString(), package.Project);
    manifest.Add(new { id = package.Id, slug = package.Slug, publicTypes = package.Types.Length, declaredPublicMembers = count });
    Console.WriteLine($"{package.Id}: {package.Types.Length} public types, {count} public members.");
}
File.WriteAllText(Path.Combine(output, "api-manifest.json"), JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }) + "\n");
File.WriteAllText(Path.Combine(output, "api-symbols.json"), JsonSerializer.Serialize(symbols) + "\n");

sealed record PackageApi(string Id, string Slug, string Project, Type[] Types, Dictionary<string, XElement> Xml);

static class Api
{
    static readonly BindingFlags Flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
    static readonly Dictionary<Type, string> Aliases = new()
    {
        [typeof(void)] = "void", [typeof(string)] = "string", [typeof(object)] = "object", [typeof(bool)] = "bool",
        [typeof(int)] = "int", [typeof(long)] = "long", [typeof(double)] = "double", [typeof(float)] = "float",
        [typeof(decimal)] = "decimal", [typeof(byte)] = "byte", [typeof(char)] = "char", [typeof(short)] = "short"
    };
    public static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)))[..12].ToLowerInvariant();
    public static string Slug(string value) => Regex.Replace(value.Replace('`', '-').ToLowerInvariant(), @"[^a-z0-9-]+", "-").Trim('-');
    public static string ReferenceName(string id) => Regex.Replace(id.Length > 2 && id[1] == ':' ? id[2..] : id, @"`\d+", "");
    public static IEnumerable<MemberInfo> Members(Type type) => type.GetMembers(Flags)
        .Where(member => member is ConstructorInfo or PropertyInfo or FieldInfo or EventInfo ||
            member is MethodInfo method && (!method.IsSpecialName || method.Name.StartsWith("op_", StringComparison.Ordinal)))
        .Where(member => member is not FieldInfo field || !field.IsSpecialName)
        .OrderBy(member => member.Name, StringComparer.Ordinal).ThenBy(Id, StringComparer.Ordinal);
    static string XmlType(Type type)
    {
        if (type.IsGenericParameter) return (type.DeclaringMethod is null ? "`" : "``") + type.GenericParameterPosition;
        if (type.IsByRef) return XmlType(type.GetElementType()!) + "@";
        if (type.IsPointer) return XmlType(type.GetElementType()!) + "*";
        if (type.IsArray) return XmlType(type.GetElementType()!) + (type.GetArrayRank() == 1 ? "[]" : "[" + string.Join(",", Enumerable.Repeat("0:", type.GetArrayRank())) + "]");
        if (type.IsConstructedGenericType)
            return Regex.Replace(type.GetGenericTypeDefinition().FullName!.Replace('+', '.'), @"`\d+", "") + "{" + string.Join(",", type.GetGenericArguments().Select(XmlType)) + "}";
        return (type.FullName ?? type.Name).Replace('+', '.');
    }
    public static string Id(MemberInfo member)
    {
        if (member is Type type) return "T:" + XmlType(type);
        var owner = XmlType(member.DeclaringType!);
        if (member is MethodBase method)
        {
            var name = method is ConstructorInfo ? "#ctor" : method.Name.Replace('.', '#');
            if (method.IsGenericMethod) name += "``" + method.GetGenericArguments().Length;
            var parameters = method.GetParameters();
            return "M:" + owner + "." + name + (parameters.Length == 0 ? "" : "(" + string.Join(",", parameters.Select(parameter => XmlType(parameter.ParameterType))) + ")")
                + (method is MethodInfo conversion && conversion.Name is "op_Implicit" or "op_Explicit" ? "~" + XmlType(conversion.ReturnType) : "");
        }
        return (member is PropertyInfo ? "P:" : member is FieldInfo ? "F:" : "E:") + owner + "." + member.Name
            + (member is PropertyInfo property && property.GetIndexParameters().Length > 0 ? "(" + string.Join(",", property.GetIndexParameters().Select(parameter => XmlType(parameter.ParameterType))) + ")" : "");
    }
    public static string Anchor(MemberInfo member) => "member-" + Hash(Id(member));
    public static string TypeName(Type type)
    {
        if (Aliases.TryGetValue(type, out var alias)) return alias;
        if (type.IsByRef) return TypeName(type.GetElementType()!);
        if (type.IsArray) return TypeName(type.GetElementType()!) + "[" + new string(',', type.GetArrayRank() - 1) + "]";
        if (type.IsPointer) return TypeName(type.GetElementType()!) + "*";
        if (Nullable.GetUnderlyingType(type) is { } underlying) return TypeName(underlying) + "?";
        return type.Name.Split('`')[0] + (type.IsGenericType ? "<" + string.Join(", ", type.GetGenericArguments().Select(TypeName)) + ">" : "");
    }
    public static string Kind(Type type) => type.IsEnum ? "enum" : type.IsInterface ? "interface" : typeof(MulticastDelegate).IsAssignableFrom(type) ? "delegate" : type.IsValueType ? "struct" : "class";
    static string Parameters(IEnumerable<ParameterInfo> parameters) => string.Join(", ", parameters.Select(parameter =>
    {
        var prefix = parameter.IsOut ? "out " : parameter.ParameterType.IsByRef ? "ref " : parameter.GetCustomAttributesData().Any(attribute => attribute.AttributeType == typeof(ParamArrayAttribute)) ? "params " : "";
        var optional = parameter.IsOptional ? " = " + Constant(parameter.DefaultValue, parameter.ParameterType) : "";
        return prefix + TypeName(parameter.ParameterType) + " " + parameter.Name + optional;
    }));
    static string Constant(object? value, Type type) => value switch
    {
        null => type.IsValueType && Nullable.GetUnderlyingType(type) is null ? "default" : "null",
        string text => JsonSerializer.Serialize(text),
        char character => "'" + character.ToString().Replace("'", "\\'") + "'",
        bool boolean => boolean ? "true" : "false",
        Enum enumeration => TypeName(type) + "." + enumeration,
        Missing => "default",
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "default"
    };
    static string Constraints(Type[] arguments) => string.Concat(arguments.Where(argument => argument.IsGenericParameter).Select(argument =>
    {
        var constraints = new List<string>();
        var flags = argument.GenericParameterAttributes;
        if (flags.HasFlag(GenericParameterAttributes.ReferenceTypeConstraint)) constraints.Add("class");
        if (flags.HasFlag(GenericParameterAttributes.NotNullableValueTypeConstraint)) constraints.Add("struct");
        constraints.AddRange(argument.GetGenericParameterConstraints().Where(type => type != typeof(ValueType)).Select(TypeName));
        if (flags.HasFlag(GenericParameterAttributes.DefaultConstructorConstraint) && !flags.HasFlag(GenericParameterAttributes.NotNullableValueTypeConstraint)) constraints.Add("new()");
        return constraints.Count == 0 ? "" : "\n    where " + argument.Name + " : " + string.Join(", ", constraints);
    }));
    public static string Signature(MemberInfo member) => member switch
    {
        Type type => "public " + (type.IsAbstract && type.IsSealed ? "static " : "") + Kind(type) + " " + TypeName(type)
            + (type.BaseType is { } parent && parent != typeof(object) && parent != typeof(ValueType) && !type.IsEnum && Kind(type) != "delegate" ? " : " + TypeName(parent) : "")
            + Constraints(type.IsGenericTypeDefinition ? type.GetGenericArguments() : []),
        ConstructorInfo constructor => "public " + TypeName(constructor.DeclaringType!).Split('<')[0] + "(" + Parameters(constructor.GetParameters()) + ");",
        MethodInfo method => "public " + (method.IsStatic ? "static " : "") + TypeName(method.ReturnType) + " " + method.Name
            + (method.IsGenericMethod ? "<" + string.Join(", ", method.GetGenericArguments().Select(argument => argument.Name)) + ">" : "") + "(" + Parameters(method.GetParameters()) + ")" + Constraints(method.IsGenericMethodDefinition ? method.GetGenericArguments() : []) + ";",
        PropertyInfo property => "public " + ((property.GetMethod ?? property.SetMethod)?.IsStatic == true ? "static " : "") + TypeName(property.PropertyType) + " "
            + (property.GetIndexParameters().Length > 0 ? "this[" + Parameters(property.GetIndexParameters()) + "]" : property.Name)
            + " { " + (property.GetMethod?.IsPublic == true ? "get; " : "") + (property.SetMethod?.IsPublic == true ? "set; " : "") + "}",
        FieldInfo field => "public " + (field.IsLiteral ? "const " : field.IsStatic ? "static " : "") + (field.IsInitOnly ? "readonly " : "") + TypeName(field.FieldType) + " " + field.Name + (field.IsLiteral ? " = " + Constant(field.GetRawConstantValue(), field.FieldType) : "") + ";",
        EventInfo @event => "public event " + TypeName(@event.EventHandlerType!) + " " + @event.Name + ";",
        _ => member.Name
    };
    static readonly Dictionary<string, (string Path, int Line)?> SourceCache = new();
    public static string Source(string root, string project, Type type)
    {
        var folder = Path.GetDirectoryName(Path.Combine(root, project))!;
        var outer = type;
        while (outer.DeclaringType is not null) outer = outer.DeclaringType;
        var name = outer.Name.Split('`')[0];
        var key = folder + "|" + name;
        if (!SourceCache.TryGetValue(key, out var found))
        {
            found = null;
            foreach (var file in Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories)
                .Where(file => !file.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) && !file.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar)))
            {
                var lines = File.ReadAllLines(file);
                var line = Array.FindIndex(lines, text => Regex.IsMatch(text, @"\b(class|interface|struct|record|enum|delegate)\s+" + Regex.Escape(name) + @"\b"));
                if (line < 0) continue;
                found = (Path.GetRelativePath(root, file).Replace('\\', '/'), line + 1);
                break;
            }
            SourceCache[key] = found;
        }
        return found is { } location ? "https://github.com/MakeBoldSolutions/NuGet/blob/main/" + location.Path + "#L" + location.Line
            : "https://github.com/MakeBoldSolutions/NuGet/tree/main/" + Path.GetDirectoryName(project)!.Replace('\\', '/');
    }
}
