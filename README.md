# Word Finder

A tiny always-on-top Windows app for word games like Roblox **Word Bomb**: type the prompt letters and instantly see words that contain them (or start with them), mark words you've used, and get back to the game — all keyboard-only.

![status](https://img.shields.io/badge/platform-Windows-blue)

## Features

- **Live search** over 172k+ words on every keystroke (well under a frame, no lag)
- **Two match modes**: contains-anywhere (default) and starts-with
- **Meaningful suggestions**: results are ranked by real-world word frequency (Google web corpus), so you get `and`, `apple`, `quartz` — not `aa` or 25-letter chemistry terms
- **Mixed results**: 5 common "safe" picks + 5 high-value rare-letter words you actually know, each on a numbered slot
- **Used-word tracking**: one keypress to mark, undo, or reset between matches
- **Global hotkey** to jump from the game to the finder and back

## Keys

| Key | Action |
|-----|--------|
| `Ctrl+Space` | Focus the finder from anywhere (falls back to `Ctrl+Alt+Space` if taken; active combo shown in the status line) |
| letters | Search — the previous query is pre-selected, just type |
| `Tab` | Toggle CONTAINS / STARTS WITH |
| `1–9`, `0` | Mark the numbered word as used (safe 1–5, high value 6–0) |
| `Ctrl+Z` | Undo the last mark |
| `Ctrl+Enter` | Mark the typed query itself as used |
| `F5` | Reset all used words (new match) |
| `Esc` | Return focus to the game |
| `F1` | Show/hide the key legend panel |

## Word list

The public-domain **ENABLE1** list (~172,800 words) is built into the exe. Word Bomb's own dictionary is compiled from ENABLE1 among other sources, so suggestions are game-legal.

To use a bigger list (e.g. a community Word Bomb dictionary), drop a plain-text `wordlist.txt` (one word per line) next to `WordFinder.exe` — it replaces the bundled list. The status line shows which list is loaded. Frequency ranking applies to any list.

## Important: run the game windowed

The finder stays on top of other windows, but **exclusive fullscreen** games render above everything. Run Roblox in windowed or borderless mode.

## Build

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
dotnet test WordFinder.slnx                                   # run the test suite
dotnet run --project src/WordFinder                           # run from source
dotnet publish src/WordFinder -p:PublishProfile=win-x64       # single-file exe -> publish/WordFinder.exe
```
