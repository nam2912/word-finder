using WordFinder.Engine;

namespace WordFinder;

public sealed class MainForm : Form
{
    private readonly WordListResult _wordList;

    public MainForm()
    {
        _wordList = WordList.Load();

        Text = "Word Finder";
        TopMost = true;

        var status = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            Text = $"{_wordList.Words.Count:N0} words loaded ({_wordList.SourceName})",
        };
        Controls.Add(status);
    }
}
