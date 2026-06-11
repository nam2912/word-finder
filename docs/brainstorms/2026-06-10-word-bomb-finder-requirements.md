---
date: 2026-06-10
topic: word-bomb-finder
---

# Word Bomb Finder — Requirements

## Summary

A small always-on-top Windows window: type the prompt letters and matching words from a Scrabble/tournament word list appear instantly on every keystroke. Results mix short safe words with high-value long/rare-letter words. One keypress marks a word as used; the player types the word into the game themselves.

---

## Key Decisions

- **Scrabble/tournament word list (~280k words)** over Word Bomb's exact dictionary. Mostly-real words with broad coverage; an occasional suggestion may be rejected in-game. Accepted for simplicity over hunting down the game's own list.
- **Always-on-top mini window** over a terminal app or web page. The real bottleneck under a 5-second timer is focus switching; a floating window keeps results visible over the game after the player switches back.
- **Fully manual on the game side.** The player reads the prompt and types the word themselves. No screen reading, no auto-typing — simpler to build and nothing ban-risky.
- **Mixed result ranking.** Neither pure shortest-first nor longest-first: the list surfaces a few short "safe" words plus a few high-value words (long, or using rare letters that help Word Bomb's A–Z alphabet bonus).
- **Prefix mode kept alongside contains-anywhere.** Starts-with search was an explicit part of the original request — it serves start-with-style prompts in games beyond Word Bomb's contains-anywhere prompts.

---

## Requirements

**Matching**

- R1. Typing in the query box filters the word list live on every keystroke — no Enter required.
- R2. Default match mode is "contains anywhere" (matches Word Bomb prompts).
- R3. A starts-with (prefix) mode is available and quickly switchable without leaving the keyboard.
- R4. Matching is case-insensitive.
- R12. The active match mode is always visibly indicated in the window.

**Results display and ranking**

- R5. Results show a mix: a few short easy-to-type words and a few high-value words (long length and/or rare letters), visible without scrolling.
- R6. The list distinguishes safe picks from high-value picks at a glance (e.g., grouping or visual treatment — exact form decided in planning).
- R13. When zero results remain, an explicit empty state distinguishes "no matches in the list" from "all matches already used".

**Used-word tracking**

- R7. A single keypress marks a result word as used; used words disappear from all future results.
- R8. A single keypress resets the used-word list for a new match.
- R14. Results are keyboard-selectable, defaulting to the top result; the mark-used keypress applies to the selected word.
- R15. A single keypress undoes the most recent mark-used.
- R16. A fully typed word can be marked used directly from the query box, without picking it from results.

**Window and interaction**

- R9. The window stays on top of other windows, including the game (requires the game to run windowed or borderless — exclusive fullscreen renders above topmost windows).
- R10. The window is small enough to leave visible beside or over the game without blocking play.
- R11. All core actions (focus finder, query, switch mode, select result, mark used, undo last mark, reset) work keyboard-only.
- R17. A global hotkey focuses the finder from the game and places the cursor in the query box with the previous query selected, so the next keystrokes start a fresh search.

---

## Key Flows

- F1. Mid-round lookup
  - **Trigger:** Game shows a prompt (e.g., "ERA") and the timer starts.
  - **Steps:** Player presses the focus hotkey (finder gains focus, previous query selected for overwrite); types `era`; results appear and refine with each keystroke; player selects a word, presses the mark-used key, switches back to the game, and types the word.
  - **Outcome:** Word accepted in-game; that word never appears in finder results again this match.
- F2. New match
  - **Trigger:** A new Word Bomb match starts.
  - **Steps:** Player presses the reset key.
  - **Outcome:** All previously used words are eligible again.

---

## Acceptance Examples

- AE1. **Covers R2.** Given query `era`, the results include `camera` and `operatic`, not only words starting with "era".
- AE2. **Covers R3.** Given prefix mode and query `era`, results include `erase` but not `camera`.
- AE3. **Covers R7.** Given `camera` was marked used, when the player later types `am`, `camera` does not appear.
- AE4. **Covers R8.** Given `camera` was marked used, when the player presses reset and types `am`, `camera` appears again.

---

## Success Criteria

- Results update feels instant on every keystroke — no perceptible lag while typing (target well under one screen frame, ~16ms per update).
- In a real Word Bomb round, the player can go from seeing the prompt to typing a valid word within the timer using the tool.

---

## Scope Boundaries

- No screen capture / OCR of the game prompt.
- No auto-typing into the game.
- No support for other puzzle modes (anagrams, letter trades, etc.).
- English only, single word list shipped; no list management UI.
- No tracking of opponents' used words — unobservable without screen reading. Occasional rejected suggestions are an accepted failure mode; R16 gives a manual channel for words the tool didn't suggest.

---

## Outstanding Questions

**Deferred to planning**

- GUI toolkit / language choice for the always-on-top window.
- Exact ranking formula and how many words per group (safe vs high-value) to show.
- Specific hotkeys for focus-finder, mode switch, select, mark-used, undo, and reset (note: finder-local keys collide with letter input in the query box, so non-character keys or modifiers are likely required).
- Exact result-selection mechanism for R14 (e.g., numbered slots vs highlight navigation).
- Which Scrabble-style list to bundle (e.g., a tournament word list available for download) and its licensing.
