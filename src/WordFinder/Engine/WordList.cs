using System.Reflection;

namespace WordFinder.Engine;

public sealed record WordListResult(IReadOnlyList<string> Words, string SourceName);

public static class WordList
{
    public const string OverrideFileName = "wordlist.txt";
    private const string BundledResourceName = "WordFinder.assets.enable1.txt";

    /// <summary>
    /// Loads the override file next to the exe when present, otherwise the bundled ENABLE1 list.
    /// </summary>
    public static WordListResult Load(string? baseDirectory = null)
    {
        // AppContext.BaseDirectory, not Assembly.Location — the latter is empty in single-file apps.
        var dir = baseDirectory ?? AppContext.BaseDirectory;
        var overridePath = Path.Combine(dir, OverrideFileName);
        if (File.Exists(overridePath))
        {
            return FromLines(File.ReadLines(overridePath), OverrideFileName);
        }
        return LoadBundled();
    }

    public static WordListResult LoadBundled()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(BundledResourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{BundledResourceName}' not found.");
        using var reader = new StreamReader(stream);
        return FromLines(ReadAllLines(reader), "enable1 (bundled)");
    }

    /// <summary>
    /// Normalizes raw lines: trim, lowercase, drop non-alphabetic entries, dedup.
    /// Defensive because the override file is user-supplied.
    /// </summary>
    public static WordListResult FromLines(IEnumerable<string> lines, string sourceName)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var words = new List<string>();
        foreach (var line in lines)
        {
            var word = line.Trim().ToLowerInvariant();
            if (word.Length == 0 || !IsAllLetters(word))
            {
                continue;
            }
            if (seen.Add(word))
            {
                words.Add(word);
            }
        }
        return new WordListResult(words, sourceName);
    }

    private static bool IsAllLetters(string word)
    {
        foreach (var c in word)
        {
            if (c is < 'a' or > 'z')
            {
                return false;
            }
        }
        return true;
    }

    private static IEnumerable<string> ReadAllLines(StreamReader reader)
    {
        while (reader.ReadLine() is { } line)
        {
            yield return line;
        }
    }
}
