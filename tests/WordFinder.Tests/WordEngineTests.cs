using System.Diagnostics;
using WordFinder.Engine;

namespace WordFinder.Tests;

public class WordEngineTests
{
    private static WordEngine MakeEngine(params string[] words) => new(words);

    // AE1
    [Fact]
    public void ContainsMode_FindsSubstringAnywhere()
    {
        var engine = MakeEngine("camera", "operatic", "stone", "era");

        var result = engine.Query("era", MatchMode.Contains);

        var all = result.Safe.Concat(result.HighValue).ToList();
        Assert.Contains("camera", all);
        Assert.Contains("operatic", all);
        Assert.Contains("era", all);
        Assert.DoesNotContain("stone", all);
    }

    // AE2
    [Fact]
    public void PrefixMode_OnlyMatchesWordStart()
    {
        var engine = MakeEngine("erase", "camera", "eraser");

        var result = engine.Query("era", MatchMode.StartsWith);

        var all = result.Safe.Concat(result.HighValue).ToList();
        Assert.Contains("erase", all);
        Assert.DoesNotContain("camera", all);
    }

    // AE3
    [Fact]
    public void MarkUsed_ExcludesWordFromResults()
    {
        var engine = MakeEngine("camera", "amber", "lamb");
        engine.MarkUsed("camera");

        var result = engine.Query("am", MatchMode.Contains);

        var all = result.Safe.Concat(result.HighValue).ToList();
        Assert.DoesNotContain("camera", all);
        Assert.Contains("amber", all);
    }

    // AE4
    [Fact]
    public void Reset_RestoresUsedWords()
    {
        var engine = MakeEngine("camera", "amber");
        engine.MarkUsed("camera");
        engine.Reset();

        var result = engine.Query("am", MatchMode.Contains);

        Assert.Contains("camera", result.Safe.Concat(result.HighValue));
    }

    [Fact]
    public void Undo_RestoresOnlyMostRecentMark()
    {
        var engine = MakeEngine("camera", "amber", "lamb");
        engine.MarkUsed("camera");
        engine.MarkUsed("amber");

        engine.UndoLastMark();

        var all = engine.Query("am", MatchMode.Contains).Safe
            .Concat(engine.Query("am", MatchMode.Contains).HighValue).ToList();
        Assert.Contains("amber", all);
        Assert.DoesNotContain("camera", all);
    }

    [Fact]
    public void MarkUsed_AcceptsTypedWordNotShownInResults()
    {
        var engine = MakeEngine("camera", "amber");

        engine.MarkUsed("  CaMeRa "); // typed directly, any casing/whitespace

        var all = engine.Query("am", MatchMode.Contains);
        Assert.DoesNotContain("camera", all.Safe.Concat(all.HighValue));
    }

    [Fact]
    public void Query_IsCaseInsensitive()
    {
        var engine = MakeEngine("camera", "erase");

        var upper = engine.Query("ERA", MatchMode.Contains);
        var lower = engine.Query("era", MatchMode.Contains);

        Assert.Equal(lower.Safe, upper.Safe);
        Assert.Equal(lower.HighValue, upper.HighValue);
        Assert.Equal(lower.TotalMatches, upper.TotalMatches);
    }

    [Fact]
    public void EmptyState_NoDictionaryMatches_ReportsTotalZero()
    {
        var engine = MakeEngine("camera", "amber");

        var result = engine.Query("xyzq", MatchMode.Contains);

        Assert.Equal(0, result.TotalMatches);
        Assert.Equal(0, result.UsedMatches);
        Assert.Empty(result.Safe);
        Assert.Empty(result.HighValue);
    }

    [Fact]
    public void EmptyState_AllMatchesUsed_ReportsTotalAndUsed()
    {
        var engine = MakeEngine("camera", "amber", "stone");
        engine.MarkUsed("camera");
        engine.MarkUsed("amber");

        var result = engine.Query("am", MatchMode.Contains);

        Assert.Equal(2, result.TotalMatches);
        Assert.Equal(2, result.UsedMatches);
        Assert.Empty(result.Safe);
        Assert.Empty(result.HighValue);
    }

    [Fact]
    public void IncrementalNarrowing_MatchesFullRescan()
    {
        var words = WordList.LoadBundled().Words;
        var narrowed = new WordEngine(words);
        narrowed.Query("e", MatchMode.Contains);
        narrowed.Query("er", MatchMode.Contains);
        var incremental = narrowed.Query("era", MatchMode.Contains);

        var fresh = new WordEngine(words).Query("era", MatchMode.Contains);

        Assert.Equal(fresh.Safe, incremental.Safe);
        Assert.Equal(fresh.HighValue, incremental.HighValue);
        Assert.Equal(fresh.TotalMatches, incremental.TotalMatches);
    }

    [Fact]
    public void QueryShrink_InvalidatesCacheAndMatchesFullRescan()
    {
        var engine = MakeEngine("era", "eras", "erase", "ergo", "camera");
        engine.Query("era", MatchMode.Contains);

        var shrunk = engine.Query("er", MatchMode.Contains);
        var fresh = MakeEngine("era", "eras", "erase", "ergo", "camera").Query("er", MatchMode.Contains);

        Assert.Equal(fresh.Safe, shrunk.Safe);
        Assert.Equal(fresh.TotalMatches, shrunk.TotalMatches);
    }

    [Fact]
    public void ModeSwitch_InvalidatesCacheAndMatchesFullRescan()
    {
        // StartsWith first: a stale cache would only hold "erase" and lose the
        // contains-only matches on the switch back to Contains.
        var engine = MakeEngine("erase", "camera", "operatic");
        engine.Query("era", MatchMode.StartsWith);

        var switched = engine.Query("era", MatchMode.Contains);

        Assert.Equal(3, switched.TotalMatches);
        Assert.Contains("camera", switched.Safe.Concat(switched.HighValue));
    }

    [Fact]
    public void EmptyQuery_ReturnsZeroResults()
    {
        var engine = MakeEngine("camera", "amber");
        engine.MarkUsed("camera");

        foreach (var query in new[] { "", "   " })
        {
            var result = engine.Query(query, MatchMode.Contains);
            Assert.Equal(0, result.TotalMatches);
            Assert.Empty(result.Safe);
            Assert.Empty(result.HighValue);
        }
    }

    [Fact]
    public void Ranking_SafeGroupIsShortestFirst()
    {
        var engine = MakeEngine("operatic", "era", "erase", "eras");

        var result = engine.Query("era", MatchMode.Contains);

        Assert.Equal("era", result.Safe[0]);
        Assert.Equal(["era", "eras", "erase", "operatic"], result.Safe);
    }

    [Fact]
    public void Ranking_HighValuePrefersRareLetters()
    {
        // Same length: "quartz" (q, z) must outrank "raters" (all common letters).
        Assert.True(WordEngine.Score("quartz") > WordEngine.Score("raters"));
    }

    [Fact]
    public void Groups_DoNotOverlap()
    {
        var words = WordList.LoadBundled().Words;
        var engine = new WordEngine(words);

        var result = engine.Query("era", MatchMode.Contains);

        Assert.Empty(result.Safe.Intersect(result.HighValue));
        Assert.Equal(5, result.Safe.Count);
        Assert.Equal(5, result.HighValue.Count);
    }

    [Fact]
    public void Safe_PrefersCommonWordsOverShortObscureOnes()
    {
        var engine = new WordEngine(
            ["aa", "ab", "ad", "apple", "and", "at"],
            rankedCommonWords: ["and", "at", "apple"]);

        var result = engine.Query("a", MatchMode.Contains);

        // Common words first (in frequency order), obscure two-letter words last.
        Assert.Equal(["and", "at", "apple", "aa", "ab"], result.Safe);
    }

    [Fact]
    public void HighValue_OnlySuggestsKnownWordsWhenAvailable()
    {
        var engine = new WordEngine(
            ["electroencephalographically", "quartz", "jazz", "rat", "tar", "art", "star", "rats", "arts"],
            rankedCommonWords: ["rat", "tar", "art", "star", "rats", "arts", "jazz", "quartz"]);

        var result = engine.Query("a", MatchMode.Contains);

        Assert.DoesNotContain("electroencephalographically", result.HighValue);
        Assert.Contains("quartz", result.HighValue);
    }

    [Fact]
    public void HighValue_FallsBackToShortObscureWordsWhenNothingKnownMatches()
    {
        var engine = new WordEngine(
            ["zyzzyva", "electroencephalographically"],
            rankedCommonWords: ["the"]);

        var result = engine.Query("z", MatchMode.Contains);

        // Unknown fallback fills the group but never with untypeable monsters.
        Assert.Contains("zyzzyva", result.Safe.Concat(result.HighValue));
        Assert.DoesNotContain("electroencephalographically", result.HighValue);
    }

    [Fact]
    public void BundledListWithFrequencies_GivesMeaningfulSuggestions()
    {
        var words = WordList.LoadBundled().Words;
        var common = FrequencyList.LoadBundled();
        var engine = new WordEngine(words, common);
        var top2000 = new HashSet<string>(common.Take(2000), StringComparer.Ordinal);
        var known = new HashSet<string>(common, StringComparer.Ordinal);

        var result = engine.Query("a", MatchMode.Contains);

        Assert.All(result.Safe, word => Assert.Contains(word, top2000));
        Assert.All(result.HighValue, word => Assert.Contains(word, known));
    }

    [Fact]
    public void Performance_SingleCharQueryUnder5ms()
    {
        var words = WordList.LoadBundled().Words;
        var engine = new WordEngine(words);
        engine.Query("z", MatchMode.Contains); // JIT warmup on a different query

        var best = double.MaxValue;
        for (var i = 0; i < 3; i++)
        {
            var fresh = new WordEngine(words);
            var sw = Stopwatch.StartNew();
            fresh.Query("e", MatchMode.Contains); // worst case: most common letter, full scan
            sw.Stop();
            best = Math.Min(best, sw.Elapsed.TotalMilliseconds);
        }

        Assert.True(best < 5.0, $"1-char full scan took {best:F2}ms (best of 3); expected < 5ms");
    }
}
