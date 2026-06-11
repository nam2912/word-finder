---
title: "feat: Word Bomb finder — always-on-top live word search"
type: feat
status: completed
date: 2026-06-10
origin: docs/brainstorms/2026-06-10-word-bomb-finder-requirements.md
---

# feat: Word Bomb finder — always-on-top live word search

## Summary

Build a single-window C# WinForms app (.NET 10, single-file exe) that stays on top of the game, live-filters a bundled word list on every keystroke (contains-anywhere default, prefix mode), shows a mix of short "safe" and high-value words in numbered slots, and tracks used words with one-keypress mark, undo, and reset. A global hotkey focuses the window with the previous query pre-selected. All product behavior comes from the origin requirements doc; this plan settles the technical choices it deferred.

---

## Requirements

Carried from origin (see `docs/brainstorms/2026-06-10-word-bomb-finder-requirements.md`); the origin R-IDs are authoritative.

- **Matching** — R1 live filter per keystroke, R2 contains-anywhere default, R3 prefix mode, R4 case-insensitive, R12 visible mode indicator.
- **Results** — R5 mixed safe/high-value results without scrolling, R6 at-a-glance group distinction, R13 empty state distinguishing "no matches" from "all matches used".
- **Used words** — R7 one-keypress mark, R8 one-keypress match reset, R14 keyboard-selectable results (default top), R15 undo last mark, R16 mark a fully typed word.
- **Window** — R9 always-on-top (windowed/borderless game required), R10 compact footprint, R11 keyboard-only core actions, R17 global focus hotkey with previous query selected.
- **Success criteria** — no perceptible lag per keystroke (target <16ms filter+render); prompt-to-typed-word fits a real round.

---

## Key Technical Decisions

- **C# WinForms on .NET 10 LTS, published as a single-file exe.** One-line `TopMost`, textbook `RegisterHotKey` interop, a 280k-word scan costs 1–3ms. .NET 8 and 9 reach end-of-support Nov 2026, so 10 is the only sensible base. WPF rejected as more ceremony for one window; Python rejected (no native global hotkey, 10–30ms filter is borderline); AutoHotkey rejected (large-list rendering risk).
- **Bundle ENABLE1 as the default list; accept a local override file for WBED.** ENABLE1 (172,819 words) is public domain and is one of the sources Word Bomb's own dictionary is compiled from, so every suggestion is game-legal. The clean ~280k tournament lists (NASPA NWL, Collins CSW) are copyrighted and not redistributable. A `wordlist.txt` placed next to the exe replaces the bundled list, letting the user drop in the community WBED copy (~287k words) for full coverage without this repo redistributing gray-area content.
- **Brute scan with incremental narrowing; no index.** Full scan only when the query shrinks or changes mode; when a character is appended, filter the previous result set instead. At this scale an n-gram index adds complexity for no perceivable gain.
- **Static mixed ranking.** Two groups rendered together: safe = shortest matches; high-value = highest score from word length plus rare-letter weights (standard English letter frequency). Show a fixed handful per group (start at 5 + 5, tune during implementation). Per-match A–Z meter tracking stays out of scope per origin.
- **Numbered-slot selection.** Each visible result carries a digit; pressing that digit marks it used in one keypress. Slots number in reading order, continuous across groups: safe 1–5, high-value 6–9 and 0. If tuning ever exceeds ten visible results, overflow rows are display-only. Queries are letters-only, so digits are free. Arrow-key highlight rejected as a two-step interaction under a 5-second timer (kept as fallback if slots prove awkward).
- **Hotkey map.** Global: `Ctrl+Space` focuses the finder (RegisterHotKey; on registration failure, register the fallback `Ctrl+Alt+Space` and show which combo is active — or the full failure — in the status line). Local, intercepted ahead of the query `TextBox` so they never collide with letter-only input: `Tab` toggles match mode, digits `1–9` and `0` mark used (slots 1–10), `Ctrl+Z` undoes last mark, `F5` resets the match, `Ctrl+Enter` marks the typed query as used, `Esc` returns focus to the game (activates the previously focused window).

---

## High-Level Technical Design

```mermaid
flowchart TB
  HK[HotkeyManager - RegisterHotKey / WM_HOTKEY] -->|focus + select query| UI[MainForm - topmost window]
  UI -->|query, mode| ENG[WordEngine - match, rank, used-word state]
  WL[WordList loader - enable1.txt or wordlist.txt override] --> ENG
  ENG -->|top N per group + counts| UI
```

`WordEngine` is pure logic with no WinForms references — it owns matching, ranking, and used-word state, and is the unit-tested core. `MainForm` renders and translates keys; `HotkeyManager` wraps the Win32 interop.

---

## Output Structure

```text
WordFinder.sln
src/WordFinder/
  WordFinder.csproj          (net10.0-windows, WinForms, single-file publish)
  Program.cs
  MainForm.cs
  HotkeyManager.cs
  Engine/
    WordEngine.cs            (match + rank + used-word state)
    WordList.cs              (load, normalize, override resolution)
  assets/enable1.txt         (embedded resource)
tests/WordFinder.Tests/
  WordFinder.Tests.csproj    (xUnit)
  WordEngineTests.cs
  WordListTests.cs
```

---

## Implementation Units

### U1. Scaffold and word list pipeline

- **Goal:** Compilable solution with the word list loaded into memory.
- **Requirements:** Foundation for all; directly serves R4 (normalization).
- **Dependencies:** none.
- **Files:** `WordFinder.sln`, `src/WordFinder/WordFinder.csproj`, `src/WordFinder/Program.cs`, `src/WordFinder/Engine/WordList.cs`, `src/WordFinder/assets/enable1.txt`, `tests/WordFinder.Tests/WordFinder.Tests.csproj`, `tests/WordFinder.Tests/WordListTests.cs`.
- **Approach:** Download `enable1.txt` from norvig.com/ngrams (public domain), commit it under `assets/`, and embed it as an `EmbeddedResource` read via `GetManifestResourceStream` — copy-to-output would break the single-file publish (the asset lands beside the exe instead of inside it). Resolve the optional `wordlist.txt` override against `AppContext.BaseDirectory` (`Assembly.Location` is empty in single-file apps). Loader trims, lowercases, dedups, and drops non-alphabetic entries (defensive for user-supplied override files). Surface which list loaded and its word count.
- **Test scenarios:** loads bundled list with expected count (172,819 ±dedup); override file wins when present; mixed-case and whitespace input normalizes; lines with digits/punctuation are dropped.
- **Verification:** `dotnet test` green; app starts and reports list size.

### U2. WordEngine — matching, ranking, used-word state

- **Goal:** All product logic behind a UI-free API: query → ordered results per group, plus mark/undo/reset and the counts the empty states need.
- **Requirements:** R1–R4 (matching), R5 (mixed ranking), R7, R8, R15, R16 (used-word state), R13 (match-vs-used counts).
- **Dependencies:** U1.
- **Files:** `src/WordFinder/Engine/WordEngine.cs`, `tests/WordFinder.Tests/WordEngineTests.cs`.
- **Approach:** Contains/prefix predicate over the lowercased list; incremental narrowing when the query is extended in the same mode. Empty query returns zero results, not match-all. Result split: safe group sorted by length ascending, high-value group by score descending (length + per-letter rarity weights). Used set excludes words from results; engine returns total-match and used-match counts so the UI can distinguish empty states. Mark/undo as a small stack (undo restores the most recent mark, per origin).
- **Execution note:** Implement test-first against the origin acceptance examples.
- **Test scenarios:**
  - Covers AE1. Query `era`, contains mode → includes `camera` and `operatic`.
  - Covers AE2. Query `era`, prefix mode → includes `erase`, excludes `camera`.
  - Covers AE3. Mark `camera` used → query `am` excludes `camera`.
  - Covers AE4. Reset → query `am` includes `camera` again.
  - Undo after marking two words restores only the most recent.
  - Mark-typed-word: marking `camera` via full text (not from results) excludes it thereafter.
  - Case-insensitivity: query `ERA` equals query `era`.
  - Empty-state counts: query with zero dictionary matches reports total 0; query whose matches are all used reports total N, available 0.
  - Incremental narrowing returns identical results to a full rescan for the same query.
  - Empty query returns zero results regardless of used-word state.
  - Ranking: safe group is length-ascending; high-value group ranks a rare-letter word (e.g. `quartz`) above a common-letter word of equal length.
- **Verification:** all scenarios pass via `dotnet test`; a 1-char query over the full list filters in under ~5ms in a Stopwatch-timed test (loose bound to catch regressions, not a benchmark).

### U3. Main window UI

- **Goal:** The compact always-on-top window rendering engine output.
- **Requirements:** R5, R6 (grouped display), R9, R10 (window behavior), R12 (mode indicator), R13 (empty states), R14 (numbered slots, top default).
- **Dependencies:** U2.
- **Files:** `src/WordFinder/MainForm.cs`.
- **Approach:** Small fixed-size `TopMost` form: query `TextBox`, mode indicator label ("CONTAINS" / "STARTS WITH"), two stacked sections with short colored headers ("SAFE" / "HIGH VALUE"), the header color carried into each row's slot digit so grouping reads at a glance, rows prefixed with their slot digit (`1 quartz`), status line for list name + empty states ("no matches" vs "all N matches used"). Empty query renders no rows and a one-line hint ("type prompt letters"). Render only the displayed handful of rows — no virtualized list needed. Update on `TextChanged`.
- **Test expectation:** none — rendering shell over the tested engine; behavior verified manually in U4's end-to-end pass.
- **Verification:** window stays above a windowed game; typing updates results with no perceptible lag; empty query shows the hint instead of results. (Empty-state and mode-indicator checks need key wiring — verified in U4.)

### U4. Hotkeys and interaction wiring

- **Goal:** The full keyboard loop from in-game to typed word.
- **Requirements:** R7, R8, R11, R14–R17; flows F1 (mid-round lookup) and F2 (new match).
- **Dependencies:** U3.
- **Files:** `src/WordFinder/HotkeyManager.cs`, `src/WordFinder/MainForm.cs`.
- **Approach:** `RegisterHotKey` for `Ctrl+Space`; on `WM_HOTKEY`, remember the foreground window, activate the finder, focus the query box, select existing text (R17). `Esc` re-activates the remembered game window; if none was remembered or it no longer exists (`IsWindow` fails), `Esc` deactivates the finder instead of doing nothing. If registration fails, register the fallback `Ctrl+Alt+Space` and show which combo is active — or the full failure — in the status line rather than silently running without a hotkey. Intercept `Tab`, `Ctrl+Z`, and digit keys ahead of the `TextBox` (override `ProcessCmdKey`, or `KeyPreview` + `SuppressKeyPress`) so native focus traversal, text undo, and character insertion never fire; the TextBox's built-in text undo is knowingly sacrificed (queries are short and retyped each round). Wire `Tab`/digits/`Ctrl+Z`/`F5`/`Ctrl+Enter` to engine calls.
- **Test scenarios:** engine-level wiring is covered by U2; hotkey/focus behavior is OS-interactive — `Test expectation: none -- Win32 focus interop is verified manually below.`
- **Verification:** from a windowed game: hotkey focuses finder with old query selected; typing a prompt, pressing a digit, `Esc`, and typing the word in-game completes F1 within a ~5s round; `F5` restores marked words (F2); `Tab` flips the mode indicator without moving focus; `Ctrl+Z` undoes a mark without altering query text; both empty states ("no matches" vs "all N matches used") reachable and distinguishable; simulated registration failure surfaces the fallback/failure message.

---

## Scope Boundaries

Carried from origin: no screen capture/OCR, no auto-typing, no other puzzle modes, English only with no list-management UI, no tracking of opponents' words (R16 is the manual channel).

### Deferred to Follow-Up Work

- WBED auto-download or updater (override file is manual by design).
- Meter-aware dynamic ranking (per-match A–Z letter state).
- Configurable hotkeys / settings UI — constants in code for now.

---

## Risks & Dependencies

- **Global hotkey collision:** `RegisterHotKey` fails if another app owns the combo. Mitigated by fallback combo + visible failure (U4).
- **Exclusive fullscreen:** topmost windows are hidden by exclusive-fullscreen games; Roblox must run windowed/borderless (origin R9 precondition — also worth a line in the README).
- **Override file quality:** the community WBED file's format/freshness is unverified; the loader's defensive normalization (U1) is the guard.
- **Build-time asset:** `enable1.txt` must be fetched once from norvig.com/ngrams before first build; it is public domain and committed thereafter.

---

## Sources & Research

- ENABLE1 (public domain, 172,819 words): norvig.com/ngrams/enable1.txt
- Word Bomb dictionary composition (WBED, ~286,594 words; sources incl. CSW + ENABLE1): omg.fandom.com/wiki/Word_Bomb_English_Dictionary; community copy: github.com/Artzified/WordBombDictionary
- NWL/CSW licensing (copyrighted, membership-gated): scrabbleplayers.org/w/Licensing
- .NET 10 LTS (Nov 2025 – Nov 2028; 8/9 EOL Nov 2026): dotnet.microsoft.com support policy
- Global hotkey pattern (`RegisterHotKey` + `WM_HOTKEY` in WinForms/WPF) and topmost-vs-fullscreen behavior: blog.magnusmontin.net WPF global hotkeys; Stack Overflow discussions on topmost over fullscreen apps
