using System.Reflection;

namespace WordFinder.Engine;

/// <summary>
/// The 100k most common English words from the Google web corpus
/// (norvig.com/ngrams/count_1w.txt), most common first.
/// </summary>
public static class FrequencyList
{
    private const string BundledResourceName = "WordFinder.assets.count_1w.txt";

    public static IReadOnlyList<string> LoadBundled()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(BundledResourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{BundledResourceName}' not found.");
        using var reader = new StreamReader(stream);

        var words = new List<string>(100_000);
        while (reader.ReadLine() is { } line)
        {
            var word = line.Trim();
            if (word.Length > 0)
            {
                words.Add(word);
            }
        }
        return words;
    }
}
