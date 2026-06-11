namespace WordFinder.Engine;

public enum MatchMode
{
    Contains,
    StartsWith,
}

public sealed record QueryResult(
    IReadOnlyList<string> Safe,
    IReadOnlyList<string> HighValue,
    int TotalMatches,
    int UsedMatches)
{
    public static readonly QueryResult Empty = new([], [], 0, 0);
}

public sealed class WordEngine
{
    public const int GroupSize = 5;

    // Scrabble letter values as the rarity proxy: rare letters score high.
    private static readonly int[] LetterWeights =
    {
        1, 3, 3, 2, 1, 4, 2, 4, 1, 8, 5, 1, 3, // a-m
        1, 1, 3, 10, 1, 1, 1, 1, 4, 4, 8, 4, 10, // n-z
    };

    // Longest word worth suggesting when falling back to words outside the
    // frequency list — anything longer is untypeable under a round timer.
    private const int MaxFallbackWordLength = 12;

    // Safe keys sort by (frequency rank, length); rank fits in key * 32 because
    // length is capped below 32. Unknown words sort after all known ones.
    private const int UnknownKeyBase = 10_000_000;

    private readonly string[] _words;
    private readonly int[] _safeKeys; // lower = more common, then shorter
    private readonly int[] _valueKeys; // lower = higher rare-letter score
    private readonly bool[] _known; // present in the frequency list
    private readonly HashSet<string> _used = new(StringComparer.Ordinal);
    private readonly Stack<string> _markHistory = new();

    // Cache of dictionary match indices (ignoring used-state) for incremental narrowing.
    private string _lastQuery = "";
    private MatchMode _lastMode = MatchMode.Contains;
    private List<int>? _lastMatches;

    public WordEngine(IEnumerable<string> words, IEnumerable<string>? rankedCommonWords = null)
    {
        _words = words.ToArray();
        _safeKeys = new int[_words.Length];
        _valueKeys = new int[_words.Length];
        _known = new bool[_words.Length];

        Dictionary<string, int>? ranks = null;
        if (rankedCommonWords is not null)
        {
            ranks = new Dictionary<string, int>(StringComparer.Ordinal);
            var rank = 0;
            foreach (var word in rankedCommonWords)
            {
                ranks.TryAdd(word, rank++);
            }
        }

        for (var i = 0; i < _words.Length; i++)
        {
            var word = _words[i];
            _valueKeys[i] = -Score(word);
            if (ranks is not null && ranks.TryGetValue(word, out var rank))
            {
                _known[i] = true;
                _safeKeys[i] = rank * 32 + Math.Min(word.Length, 31);
            }
            else
            {
                _safeKeys[i] = UnknownKeyBase + word.Length;
            }
        }
    }

    public QueryResult Query(string rawQuery, MatchMode mode)
    {
        var query = Normalize(rawQuery);
        if (query.Length == 0)
        {
            _lastMatches = null;
            return QueryResult.Empty;
        }

        var matches = FindMatches(query, mode);
        _lastQuery = query;
        _lastMode = mode;
        _lastMatches = matches;

        var usedCount = 0;
        if (_used.Count > 0)
        {
            foreach (var index in matches)
            {
                if (_used.Contains(_words[index]))
                {
                    usedCount++;
                }
            }
        }

        var safe = TopK(matches, except: null, _safeKeys, Filter.None);
        // High value draws from known words; obscure short words only fill leftovers.
        var highValue = TopK(matches, except: safe, _valueKeys, Filter.KnownOnly);
        if (highValue.Count < GroupSize)
        {
            var fill = TopK(matches, except: Combine(safe, highValue), _valueKeys, Filter.UnknownShortOnly,
                limit: GroupSize - highValue.Count);
            highValue.AddRange(fill);
        }
        return new QueryResult(ToWords(safe), ToWords(highValue), matches.Count, usedCount);
    }

    public void MarkUsed(string rawWord)
    {
        var word = Normalize(rawWord);
        if (word.Length > 0 && _used.Add(word))
        {
            _markHistory.Push(word);
        }
    }

    public void UndoLastMark()
    {
        if (_markHistory.TryPop(out var word))
        {
            _used.Remove(word);
        }
    }

    public void Reset()
    {
        _used.Clear();
        _markHistory.Clear();
    }

    public static int Score(string word)
    {
        var score = word.Length;
        foreach (var c in word)
        {
            score += LetterWeights[c - 'a'];
        }
        return score;
    }

    private static string Normalize(string raw) => raw.Trim().ToLowerInvariant();

    private List<int> FindMatches(string query, MatchMode mode)
    {
        // Appending characters in the same mode can only shrink the match set,
        // so narrow the cached matches instead of rescanning the dictionary.
        if (_lastMatches is not null && mode == _lastMode && query.StartsWith(_lastQuery, StringComparison.Ordinal))
        {
            var narrowed = new List<int>(_lastMatches.Count);
            foreach (var index in _lastMatches)
            {
                if (IsMatch(_words[index], query, mode))
                {
                    narrowed.Add(index);
                }
            }
            return narrowed;
        }

        var matches = new List<int>(_words.Length / 8);
        for (var i = 0; i < _words.Length; i++)
        {
            if (IsMatch(_words[i], query, mode))
            {
                matches.Add(i);
            }
        }
        return matches;
    }

    private static bool IsMatch(string word, string query, MatchMode mode) =>
        mode == MatchMode.Contains
            ? word.Contains(query, StringComparison.Ordinal)
            : word.StartsWith(query, StringComparison.Ordinal);

    private enum Filter
    {
        None,
        KnownOnly,
        UnknownShortOnly,
    }

    /// <summary>
    /// Best unused words by the given key, without sorting the full match list
    /// (1-char queries can match ~100k words). Lower key wins; ties break
    /// alphabetically.
    /// </summary>
    private List<int> TopK(List<int> matches, List<int>? except, int[] allKeys, Filter filter, int limit = GroupSize)
    {
        var top = new List<int>(limit + 1);
        var keys = new List<int>(limit + 1);
        var checkUsed = _used.Count > 0;

        foreach (var index in matches)
        {
            if (filter == Filter.KnownOnly && !_known[index])
            {
                continue;
            }
            if (filter == Filter.UnknownShortOnly && (_known[index] || _words[index].Length > MaxFallbackWordLength))
            {
                continue;
            }

            var key = allKeys[index];

            // Fast reject against the current worst before any expensive checks.
            if (top.Count == limit)
            {
                var worstKey = keys[limit - 1];
                if (key > worstKey ||
                    (key == worstKey && string.CompareOrdinal(_words[index], _words[top[limit - 1]]) >= 0))
                {
                    continue;
                }
            }

            if (checkUsed && _used.Contains(_words[index]))
            {
                continue;
            }
            if (except is not null && except.Contains(index))
            {
                continue;
            }

            var i = top.Count;
            while (i > 0 &&
                   (key < keys[i - 1] ||
                    (key == keys[i - 1] && string.CompareOrdinal(_words[index], _words[top[i - 1]]) < 0)))
            {
                i--;
            }
            top.Insert(i, index);
            keys.Insert(i, key);
            if (top.Count > limit)
            {
                top.RemoveAt(limit);
                keys.RemoveAt(limit);
            }
        }
        return top;
    }

    private static List<int> Combine(List<int> a, List<int> b)
    {
        var combined = new List<int>(a.Count + b.Count);
        combined.AddRange(a);
        combined.AddRange(b);
        return combined;
    }

    private string[] ToWords(List<int> indices)
    {
        var words = new string[indices.Count];
        for (var i = 0; i < indices.Count; i++)
        {
            words[i] = _words[indices[i]];
        }
        return words;
    }
}
