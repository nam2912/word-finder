using WordFinder.Engine;

namespace WordFinder;

public sealed class MainForm : Form
{
    private const int RowCount = WordEngine.GroupSize * 2;

    // Slots read top-to-bottom: safe 1-5, high-value 6-9 then 0.
    private static readonly char[] SlotDigits = ['1', '2', '3', '4', '5', '6', '7', '8', '9', '0'];

    private static readonly Color WindowBack = Color.FromArgb(24, 25, 30);
    private static readonly Color InputBack = Color.FromArgb(38, 40, 48);
    private static readonly Color TextMain = Color.FromArgb(235, 235, 240);
    private static readonly Color TextDim = Color.FromArgb(140, 142, 152);
    private static readonly Color SafeAccent = Color.FromArgb(96, 200, 130);
    private static readonly Color ValueAccent = Color.FromArgb(255, 176, 66);

    private readonly WordEngine _engine;
    private readonly string _listCaption;

    private readonly TextBox _queryBox;
    private readonly Label _modeLabel;
    private readonly Label[] _digitLabels = new Label[RowCount];
    private readonly Label[] _wordLabels = new Label[RowCount];
    private readonly Label _hintLabel;
    private readonly Label _statusLabel;

    private readonly string?[] _slotWords = new string?[RowCount];
    private MatchMode _mode = MatchMode.Contains;

    public MainForm()
    {
        var list = WordList.Load();
        _engine = new WordEngine(list.Words);
        _listCaption = $"{list.SourceName} · {list.Words.Count:N0} words";

        Text = "Word Finder";
        TopMost = true;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        BackColor = WindowBack;
        ClientSize = new Size(280, 442);
        Font = new Font("Segoe UI", 11f);

        _queryBox = new TextBox
        {
            Location = new Point(12, 12),
            Width = 168,
            Font = new Font("Segoe UI", 14f, FontStyle.Bold),
            BackColor = InputBack,
            ForeColor = TextMain,
            BorderStyle = BorderStyle.FixedSingle,
        };
        _queryBox.TextChanged += (_, _) => UpdateResults();
        Controls.Add(_queryBox);

        _modeLabel = new Label
        {
            Location = new Point(186, 12),
            Size = new Size(82, _queryBox.Height),
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            ForeColor = WindowBack,
            BackColor = TextDim,
        };
        Controls.Add(_modeLabel);

        var y = 54;
        y = AddGroup("SAFE", SafeAccent, firstRow: 0, y);
        y += 8;
        AddGroup("HIGH VALUE", ValueAccent, firstRow: WordEngine.GroupSize, y);

        _hintLabel = new Label
        {
            Location = new Point(12, 200),
            Size = new Size(256, 28),
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 10f, FontStyle.Italic),
            ForeColor = TextDim,
            BackColor = WindowBack,
            Text = "type prompt letters",
        };
        Controls.Add(_hintLabel);
        _hintLabel.BringToFront();

        _statusLabel = new Label
        {
            Location = new Point(12, 414),
            Size = new Size(256, 20),
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = TextDim,
            BackColor = WindowBack,
        };
        Controls.Add(_statusLabel);

        UpdateModeLabel();
        UpdateResults();
    }

    private int AddGroup(string title, Color accent, int firstRow, int y)
    {
        var header = new Label
        {
            Location = new Point(12, y),
            Size = new Size(256, 18),
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            ForeColor = accent,
            BackColor = WindowBack,
            Text = title,
        };
        Controls.Add(header);
        y += 20;

        for (var i = 0; i < WordEngine.GroupSize; i++)
        {
            var row = firstRow + i;
            _digitLabels[row] = new Label
            {
                Location = new Point(12, y),
                Size = new Size(22, 24),
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = accent,
                BackColor = WindowBack,
                Text = SlotDigits[row].ToString(),
            };
            _wordLabels[row] = new Label
            {
                Location = new Point(38, y),
                Size = new Size(230, 24),
                Font = new Font("Segoe UI", 12f),
                ForeColor = TextMain,
                BackColor = WindowBack,
                AutoEllipsis = true,
            };
            Controls.Add(_digitLabels[row]);
            Controls.Add(_wordLabels[row]);
            y += 26;
        }
        return y;
    }

    private void UpdateResults()
    {
        var result = _engine.Query(_queryBox.Text, _mode);
        var emptyQuery = _queryBox.Text.Trim().Length == 0;

        for (var row = 0; row < RowCount; row++)
        {
            var group = row < WordEngine.GroupSize ? result.Safe : result.HighValue;
            var indexInGroup = row % WordEngine.GroupSize;
            var word = indexInGroup < group.Count ? group[indexInGroup] : null;
            _slotWords[row] = word;
            _wordLabels[row].Text = word ?? "";
            _digitLabels[row].Visible = word is not null;
        }

        _hintLabel.Visible = emptyQuery;
        _statusLabel.Text = emptyQuery
            ? _listCaption
            : result.TotalMatches == 0
                ? "no matches in the list"
                : result.Safe.Count == 0 && result.HighValue.Count == 0
                    ? $"all {result.TotalMatches:N0} matches already used"
                    : $"{result.TotalMatches:N0} matches · {result.UsedMatches:N0} used";
    }

    private void UpdateModeLabel()
    {
        _modeLabel.Text = _mode == MatchMode.Contains ? "CONTAINS" : "STARTS WITH";
        _modeLabel.BackColor = _mode == MatchMode.Contains ? TextDim : ValueAccent;
    }
}
