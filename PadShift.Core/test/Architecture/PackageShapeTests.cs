using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace PadShift.Core.Tests.Architecture;

/// <summary>Holds the layout and size rules from CLAUDE.md for every package in the repository.</summary>
public partial class PackageShapeTests {
    private const int MaximumLines = 500;

    public static TheoryData<string> SourceFiles() {
        return [.. FindSources()];
    }

    public static IEnumerable<string> FindSources() {
        var root = RepositoryRoot();
        return Directory.EnumerateDirectories(root, "PadShift.*")
                        .SelectMany(package => new[] { Path.Combine(package, "src"), Path.Combine(package, "test") })
                        .Where(Directory.Exists)
                        .SelectMany(folder => Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories))
                        .Select(file => Path.GetRelativePath(root, file).Replace('\\', '/'))
                        .Where(file => !file.Contains("/obj/") && !file.Contains("/bin/"));
    }

    [Theory]
    [MemberData(nameof(SourceFiles))]
    public void FileFollowsPackageShape(string file) {
        var text = ReadSource(file);
        var parts = file.Split('/');
        Assert.True(parts.Length >= 4, "Classes sit in a subfolder of src or test.");
        var package = parts[1] == "test" ? parts[0] + ".Tests" : parts[0];
        Assert.Equal(string.Join('.', parts[2..^1].Prepend(package)), NamespaceLine().Match(text).Groups[1].Value);
        Assert.True(text.Count(c => c == '\n') < MaximumLines, $"Split this file. The limit is {MaximumLines} lines.");
    }

    public static string ReadSource(string file) {
        return File.ReadAllText(Path.Combine(RepositoryRoot(), file));
    }

    private static string RepositoryRoot([CallerFilePath] string here = "") {
        return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "../../.."));
    }

    [GeneratedRegex(@"^namespace ([\w.]+);", RegexOptions.Multiline)]
    private static partial Regex NamespaceLine();
}
