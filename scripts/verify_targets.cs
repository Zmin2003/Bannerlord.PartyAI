#:package System.Reflection.MetadataLoadContext@9.0.0
#:property Nullable=enable
#:property PublishAot=false

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

var repoRoot = Directory.GetCurrentDirectory();
var versionsPath = Path.Combine(repoRoot, "supported-game-versions.txt");
if (!File.Exists(versionsPath))
{
    Console.Error.WriteLine($"supported-game-versions.txt not found in {repoRoot}");
    return 1;
}

var rawVersion = File.ReadAllLines(versionsPath)
    .Select(l => l.Trim())
    .FirstOrDefault(l => !string.IsNullOrEmpty(l));
if (string.IsNullOrEmpty(rawVersion))
{
    Console.Error.WriteLine("supported-game-versions.txt is empty");
    return 1;
}

var gameVersion = rawVersion.TrimStart('v', 'V');
var nugetRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");
var refPackages = new[]
{
    "bannerlord.referenceassemblies.core",
    "bannerlord.referenceassemblies.sandbox",
    "bannerlord.referenceassemblies.native",
    "bannerlord.referenceassemblies.storymode",
    "bannerlord.referenceassemblies.birthanddeath",
    "bannerlord.referenceassemblies.navaldlc"
};

var blDllPaths = new List<string>();
foreach (var pkg in refPackages)
{
    var pkgDir = Path.Combine(nugetRoot, pkg);
    if (!Directory.Exists(pkgDir)) continue;
    var verDir = Directory.GetDirectories(pkgDir, $"{gameVersion}*")
        .OrderByDescending(d => d, StringComparer.OrdinalIgnoreCase)
        .FirstOrDefault();
    if (verDir is null) continue;
    var refDir = Path.Combine(verDir, "build", "_references");
    var searchDir = Directory.Exists(refDir) ? refDir : verDir;
    blDllPaths.AddRange(Directory.GetFiles(searchDir, "*.dll", SearchOption.AllDirectories));
}

if (blDllPaths.Count == 0)
{
    Console.Error.WriteLine($"No Bannerlord.ReferenceAssemblies found in {nugetRoot} for version {gameVersion}. Run dotnet build first.");
    return 1;
}

var runtimeDir = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
var allDlls = blDllPaths
    .Concat(Directory.GetFiles(runtimeDir, "*.dll"))
    .GroupBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
    .Select(g => g.First())
    .ToArray();

using var mlc = new MetadataLoadContext(new PathAssemblyResolver(allDlls));
var blAssemblies = blDllPaths
    .GroupBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
    .Select(g => mlc.LoadFromAssemblyPath(g.First()))
    .ToArray();

var allTypes = blAssemblies
    .SelectMany(a =>
    {
        try { return a.GetTypes(); }
        catch (ReflectionTypeLoadException ex) { return ex.Types.OfType<Type>(); }
        catch { return Array.Empty<Type>(); }
    })
    .Where(t => t.FullName is not null)
    .ToArray();

const BindingFlags AllFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.FlattenHierarchy;
const BindingFlags DeclaredFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

if (args.Length >= 2 && args[0] == "--dump")
{
    var query = args[1];
    var matches = allTypes.Where(t =>
        string.Equals(t.Name, query, StringComparison.OrdinalIgnoreCase)
        || string.Equals(t.FullName, query, StringComparison.OrdinalIgnoreCase)).ToArray();
    if (matches.Length == 0)
    {
        Console.Error.WriteLine($"No type matching '{query}' found in Bannerlord {gameVersion} assemblies.");
        return 1;
    }

    foreach (var t in matches)
    {
        Console.WriteLine($"=== {t.FullName} ({t.Assembly.GetName().Name}) ===");
        foreach (var p in t.GetProperties(DeclaredFlags).OrderBy(x => x.Name))
            Console.WriteLine($"  PROP {p.PropertyType.Name} {p.Name}");
        foreach (var f in t.GetFields(DeclaredFlags).OrderBy(x => x.Name))
            Console.WriteLine($"  FIELD {f.FieldType.Name} {f.Name}");
        foreach (var m in t.GetMethods(DeclaredFlags).Where(m => !m.IsSpecialName).OrderBy(x => x.Name))
            Console.WriteLine($"  METHOD {m.ReturnType.Name} {m.Name}({string.Join(", ", m.GetParameters().Select(p => $"{p.ParameterType.Name} {p.Name}"))})");
    }
    return 0;
}

Type? FindType(string typeName)
{
    return allTypes.FirstOrDefault(t => t.FullName == typeName)
        ?? allTypes.FirstOrDefault(t => t.Name == typeName);
}

var modDir = Path.Combine(repoRoot, "Bannerlord.PartyAI");
var csFiles = Directory.GetFiles(modDir, "*.cs", SearchOption.AllDirectories)
    .Where(p => !p.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
             && !p.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
    .OrderBy(p => p, StringComparer.Ordinal)
    .ToArray();

var errors = new List<string>();
int checkedCount = 0;

var patchChainRe = new Regex(@"Patch<([A-Za-z0-9_.]+)>\s*\(\s*\)([^;]+);", RegexOptions.Singleline);
var methodNameRe = new Regex(@"\.Method\s*\(\s*""([^""]+)""\s*\)", RegexOptions.Singleline);
var accessToolsMethodRe = new Regex(@"AccessTools2?\.Method\s*\(\s*typeof\(\s*([A-Za-z0-9_.]+)\s*\)\s*,\s*""([^""]+)""", RegexOptions.Singleline);
var accessToolsFieldRe = new Regex(@"AccessTools2?\.Field\s*\(\s*typeof\(\s*([A-Za-z0-9_.]+)\s*\)\s*,\s*""([^""]+)""", RegexOptions.Singleline);
var accessToolsPropRe = new Regex(@"AccessTools2?\.Property\s*\(\s*typeof\(\s*([A-Za-z0-9_.]+)\s*\)\s*,\s*""([^""]+)""", RegexOptions.Singleline);
var nestedTypeRe = new Regex(@"typeof\(\s*([A-Za-z0-9_.]+)\s*\)\s*\.GetNestedType\s*\(\s*""([^""]+)""", RegexOptions.Singleline);
var typeByNameRe = new Regex(@"AccessTools2?\.TypeByName\s*\(\s*""(TaleWorlds\.[^""]+)""\s*\)", RegexOptions.Singleline);
var mixinRe = new Regex(@"\[ViewModelMixin\s*\(\s*(?:nameof\([^.)]+\.([A-Za-z0-9_]+)\)|""([^""]+)"")\s*\)\][\s\S]*?:\s*BaseViewModelMixin<([A-Za-z0-9_.]+)>", RegexOptions.Multiline);

foreach (var file in csFiles)
{
    var relPath = Path.GetRelativePath(repoRoot, file);
    var src = File.ReadAllText(file);
    var cleanSrc = Regex.Replace(src, @"//.*", "");

    foreach (Match chain in patchChainRe.Matches(cleanSrc))
    {
        var typeName = chain.Groups[1].Value;
        var type = FindType(typeName);
        foreach (Match m in methodNameRe.Matches(chain.Groups[2].Value))
        {
            var methodName = m.Groups[1].Value;
            checkedCount++;
            if (type is null)
            {
                errors.Add($"{relPath}: Patch<{typeName}> type not found in Bannerlord {gameVersion}");
            }
            else if (!type.GetMethods(AllFlags).Any(mi => mi.Name == methodName))
            {
                errors.Add($"{relPath}: Patch<{typeName}>.Method(\"{methodName}\") not found in Bannerlord {gameVersion}");
            }
        }
    }

    foreach (Match m in accessToolsMethodRe.Matches(cleanSrc))
    {
        var typeName = m.Groups[1].Value;
        var member = m.Groups[2].Value;
        var type = FindType(typeName);
        checkedCount++;
        if (type is null)
            errors.Add($"{relPath}: AccessTools.Method type '{typeName}' not found in Bannerlord {gameVersion}");
        else if (!type.GetMethods(AllFlags).Any(mi => mi.Name == member))
            errors.Add($"{relPath}: AccessTools.Method({typeName}, \"{member}\") not found in Bannerlord {gameVersion}");
    }

    foreach (Match m in accessToolsFieldRe.Matches(cleanSrc))
    {
        var typeName = m.Groups[1].Value;
        var member = m.Groups[2].Value;
        var type = FindType(typeName);
        checkedCount++;
        if (type is null)
            errors.Add($"{relPath}: AccessTools.Field type '{typeName}' not found in Bannerlord {gameVersion}");
        else if (type.GetField(member, AllFlags) is null)
            errors.Add($"{relPath}: AccessTools.Field({typeName}, \"{member}\") not found in Bannerlord {gameVersion}");
    }

    foreach (Match m in accessToolsPropRe.Matches(cleanSrc))
    {
        var typeName = m.Groups[1].Value;
        var member = m.Groups[2].Value;
        var type = FindType(typeName);
        checkedCount++;
        if (type is null)
            errors.Add($"{relPath}: AccessTools.Property type '{typeName}' not found in Bannerlord {gameVersion}");
        else if (type.GetProperty(member, AllFlags) is null)
            errors.Add($"{relPath}: AccessTools.Property({typeName}, \"{member}\") not found in Bannerlord {gameVersion}");
    }

    foreach (Match m in nestedTypeRe.Matches(cleanSrc))
    {
        var typeName = m.Groups[1].Value;
        var nestedName = m.Groups[2].Value;
        var type = FindType(typeName);
        checkedCount++;
        if (type is null)
            errors.Add($"{relPath}: GetNestedType parent '{typeName}' not found in Bannerlord {gameVersion}");
        else if (type.GetNestedType(nestedName, AllFlags) is null)
            errors.Add($"{relPath}: {typeName}.GetNestedType(\"{nestedName}\") not found in Bannerlord {gameVersion}");
    }

    foreach (Match m in typeByNameRe.Matches(cleanSrc))
    {
        var fullName = m.Groups[1].Value;
        checkedCount++;
        if (FindType(fullName) is null)
            errors.Add($"{relPath}: AccessTools.TypeByName(\"{fullName}\") not found in Bannerlord {gameVersion}");
    }

    foreach (Match m in mixinRe.Matches(cleanSrc))
    {
        var methodName = !string.IsNullOrEmpty(m.Groups[1].Value) ? m.Groups[1].Value : m.Groups[2].Value;
        var vmTypeName = m.Groups[3].Value;
        var type = FindType(vmTypeName);
        checkedCount++;
        if (type is null)
            errors.Add($"{relPath}: ViewModelMixin target '{vmTypeName}' not found in Bannerlord {gameVersion}");
        else if (!type.GetMethods(AllFlags).Any(mi => mi.Name == methodName))
            errors.Add($"{relPath}: [ViewModelMixin(\"{methodName}\")] on {vmTypeName} not found in Bannerlord {gameVersion}");
    }
}

if (errors.Count > 0)
{
    Console.Error.WriteLine($"Harmony/Reflection target metadata verification FAILED ({errors.Count} error(s) across {checkedCount} checks for Bannerlord {gameVersion}):");
    foreach (var err in errors)
    {
        Console.Error.WriteLine($"  - {err}");
    }
    return 1;
}

Console.WriteLine($"Harmony/Reflection target metadata verification PASSED ({checkedCount} targets verified against Bannerlord {gameVersion}).");
return 0;
