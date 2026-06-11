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

    private readonly string[] _words;
    private readonly int[] _scores; // precomputed so ranking passes do integer compares only
    private readonly HashSet<string> _used = new(StringComparer.Ordinal);
    private readonly Stack<string> _markHistory = new();

    // Cache of dictionary match indices (ignoring used-state) for incremental narrowing.
    private string _lastQuery = "";
    private MatchMode _lastMode = MatchMode.Contains;
    private List<int>? _lastMatches;

    public WordEngine(IEnumerable<string> words)
    {
        _words = words.ToArray();
        _scores = new int[_words.Length];
        for (var i = 0; i < _words.Length; i++)
        {
            _scores[i] = Score(_words[i]);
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

        var safe = TopK(matches, except: null, byScore: false);
        var highValue = TopK(matches, except: safe, byScore: true);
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

    /// <summary>
    /// Best <see cref="GroupSize"/> unused words by the given key, without sorting
    /// the full match list (1-char queries can match ~100k words). Lower key wins;
    /// ties break alphabetically.
    /// </summary>
    private List<int> TopK(List<int> matches, List<int>? except, bool byScore)
    {
        var top = new List<int>(GroupSize + 1);
        var keys = new List<int>(GroupSize + 1);
        var checkUsed = _used.Count > 0;

        foreach (var index in matches)
        {
            var key = byScore ? -_scores[index] : _words[index].Length;

            // Fast reject against the current worst before any expensive checks.
            if (top.Count == GroupSize)
            {
                var worstKey = keys[GroupSize - 1];
                if (key > worstKey ||
                    (key == worstKey && string.CompareOrdinal(_words[index], _words[top[GroupSize - 1]]) >= 0))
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
            if (top.Count > GroupSize)
            {
                top.RemoveAt(GroupSize);
                keys.RemoveAt(GroupSize);
            }
        }
        return top;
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
