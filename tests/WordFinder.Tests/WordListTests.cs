using WordFinder.Engine;

namespace WordFinder.Tests;

public class WordListTests
{
    [Fact]
    public void FromLines_NormalizesCaseAndWhitespace()
    {
        var result = WordList.FromLines(["  Hello ", "WORLD", "\tmixedCase\t"], "test");

        Assert.Equal(["hello", "world", "mixedcase"], result.Words);
    }

    [Fact]
    public void FromLines_DropsNonAlphabeticEntries()
    {
        var result = WordList.FromLines(["valid", "with1digit", "hyphen-ated", "apostrophe's", "", "   "], "test");

        Assert.Equal(["valid"], result.Words);
    }

    [Fact]
    public void FromLines_DedupsAfterNormalization()
    {
        var result = WordList.FromLines(["word", "Word", "WORD ", "other"], "test");

        Assert.Equal(["word", "other"], result.Words);
    }

    [Fact]
    public void LoadBundled_LoadsEnable1WithExpectedSize()
    {
        var result = WordList.LoadBundled();

        Assert.Equal("enable1 (bundled)", result.SourceName);
        Assert.InRange(result.Words.Count, 170_000, 175_000);
        Assert.Contains("camera", result.Words);
        Assert.Contains("quartz", result.Words);
    }

    [Fact]
    public void Load_PrefersOverrideFileWhenPresent()
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            File.WriteAllLines(Path.Combine(dir, WordList.OverrideFileName), ["Alpha", "beta", "beta", "x9"]);

            var result = WordList.Load(dir);

            Assert.Equal(WordList.OverrideFileName, result.SourceName);
            Assert.Equal(["alpha", "beta"], result.Words);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Load_FallsBackToBundledWhenNoOverride()
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var result = WordList.Load(dir);

            Assert.Equal("enable1 (bundled)", result.SourceName);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
