using WordFinder.Engine;

namespace WordFinder;

public sealed class MainForm : Form
{
    private const int RowCount = WordEngine.GroupSize * 2;
    private const int MainWidth = 280;
    private const int HelpWidth = 184;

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
    private readonly Label[] _groupHeaders;
    private readonly Panel _helpPanel;

    private readonly string?[] _slotWords = new string?[RowCount];
    private MatchMode _mode = MatchMode.Contains;

    private bool _helpVisible = true;
    private HotkeyManager? _hotkeys;
    private IntPtr _gameWindow;
    private string _hotkeySuffix = "";

    public MainForm()
    {
        var list = WordList.Load();
        _engine = new WordEngine(list.Words, FrequencyList.LoadBundled());
        // First token only ("enable1", "wordlist.txt") — the status line also carries the hotkey.
        _listCaption = $"{list.SourceName.Split(' ')[0]} · {list.Words.Count:N0} words";

        Text = "Word Finder";
        TopMost = true;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        BackColor = WindowBack;
        ClientSize = new Size(MainWidth + HelpWidth, 442);
        Font = new Font("Segoe UI", 11f);

        _helpPanel = BuildHelpPanel();
        Controls.Add(_helpPanel);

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
        y = AddGroup("SAFE", SafeAccent, firstRow: 0, y, out var safeHeader);
        y += 8;
        AddGroup("HIGH VALUE", ValueAccent, firstRow: WordEngine.GroupSize, y, out var valueHeader);
        _groupHeaders = [safeHeader, valueHeader];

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

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        _hotkeys = new HotkeyManager(Handle);
        var combo = _hotkeys.Register();
        _hotkeySuffix = combo is not null ? $" · {combo}" : " · hotkey unavailable";
        UpdateResults();
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        // Unregister while the handle is still alive — after destruction the
        // registration would leak for the thread's lifetime.
        _hotkeys?.Dispose();
        _hotkeys = null;
        base.OnHandleDestroyed(e);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == HotkeyManager.WmHotkey)
        {
            OnFocusHotkey();
            return;
        }
        base.WndProc(ref m);
    }

    private void OnFocusHotkey()
    {
        var foreground = HotkeyManager.ForegroundWindow();
        if (foreground != Handle && HotkeyManager.IsLiveWindow(foreground))
        {
            _gameWindow = foreground;
        }
        if (WindowState == FormWindowState.Minimized)
        {
            WindowState = FormWindowState.Normal;
        }
        Activate();
        _queryBox.Focus();
        _queryBox.SelectAll(); // previous query stays visible but the next keystroke replaces it (R17)
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Tab:
                _mode = _mode == MatchMode.Contains ? MatchMode.StartsWith : MatchMode.Contains;
                UpdateModeLabel();
                UpdateResults();
                return true;
            case Keys.Escape:
                ReturnToGame();
                return true;
            case Keys.F5:
                _engine.Reset();
                UpdateResults();
                return true;
            case Keys.F1:
                ToggleHelp();
                return true;
            case Keys.Control | Keys.Z: // intercepted ahead of the TextBox: engine undo, not text undo
                _engine.UndoLastMark();
                UpdateResults();
                return true;
            case Keys.Control | Keys.Enter:
                if (_queryBox.Text.Trim().Length > 0)
                {
                    _engine.MarkUsed(_queryBox.Text);
                    UpdateResults();
                }
                return true;
        }

        var slot = SlotFromKey(keyData);
        if (slot >= 0)
        {
            if (_slotWords[slot] is { } word)
            {
                _engine.MarkUsed(word);
                UpdateResults();
            }
            return true; // swallow digits even on empty slots — queries are letters-only
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    private static int SlotFromKey(Keys keyData) => keyData switch
    {
        >= Keys.D1 and <= Keys.D9 => keyData - Keys.D1,
        Keys.D0 => 9,
        >= Keys.NumPad1 and <= Keys.NumPad9 => keyData - Keys.NumPad1,
        Keys.NumPad0 => 9,
        _ => -1,
    };

    private void ReturnToGame()
    {
        if (HotkeyManager.IsLiveWindow(_gameWindow))
        {
            HotkeyManager.FocusWindow(_gameWindow);
        }
        else
        {
            // No game window to return to — get out of the way; the focus
            // hotkey restores from minimized.
            WindowState = FormWindowState.Minimized;
        }
    }

    private Panel BuildHelpPanel()
    {
        var panel = new Panel
        {
            Location = new Point(MainWidth, 0),
            Size = new Size(HelpWidth, ClientSize.Height),
            BackColor = Color.FromArgb(30, 32, 38),
        };

        panel.Controls.Add(new Label
        {
            Location = new Point(14, 16),
            Size = new Size(HelpWidth - 24, 18),
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            ForeColor = TextDim,
            BackColor = Color.Transparent,
            Text = "KEYS",
        });

        (string Key, string Action)[] rows =
        [
            ("Ctrl+Space", "focus finder"),
            ("letters", "search"),
            ("Tab", "contains / starts"),
            ("1-9, 0", "mark word used"),
            ("Ctrl+Z", "undo mark"),
            ("Ctrl+Enter", "mark typed word"),
            ("F5", "new match"),
            ("Esc", "back to game"),
            ("F1", "hide this panel"),
        ];

        var y = 44;
        foreach (var (key, action) in rows)
        {
            panel.Controls.Add(new Label
            {
                Location = new Point(14, y),
                Size = new Size(HelpWidth - 28, 16),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = SafeAccent,
                BackColor = Color.Transparent,
                Text = key,
            });
            panel.Controls.Add(new Label
            {
                Location = new Point(14, y + 17),
                Size = new Size(HelpWidth - 28, 16),
                Font = new Font("Segoe UI", 9f),
                ForeColor = TextDim,
                BackColor = Color.Transparent,
                Text = action,
            });
            y += 42;
        }
        return panel;
    }

    private void ToggleHelp()
    {
        _helpVisible = !_helpVisible;
        _helpPanel.Visible = _helpVisible;
        ClientSize = new Size(_helpVisible ? MainWidth + HelpWidth : MainWidth, ClientSize.Height);
        UpdateResults(); // status line shows "F1 help" while the panel is hidden
    }

    private int AddGroup(string title, Color accent, int firstRow, int y, out Label header)
    {
        header = new Label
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
        foreach (var header in _groupHeaders)
        {
            header.Visible = !emptyQuery;
        }
        var status = emptyQuery
            ? _listCaption
            : result.TotalMatches == 0
                ? "no matches in the list"
                : result.Safe.Count == 0 && result.HighValue.Count == 0
                    ? $"all {result.TotalMatches:N0} matches already used"
                    : $"{result.TotalMatches:N0} matches · {result.UsedMatches:N0} used";
        _statusLabel.Text = status + _hotkeySuffix + (_helpVisible ? "" : " · F1 help");
    }

    private void UpdateModeLabel()
    {
        _modeLabel.Text = _mode == MatchMode.Contains ? "CONTAINS" : "STARTS WITH";
        _modeLabel.BackColor = _mode == MatchMode.Contains ? TextDim : ValueAccent;
    }
}
