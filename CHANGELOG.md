# Changelog

All notable changes to OpenTail.TUI. Versions follow the git tags (`vMAJOR.MINOR.PATCH`). The
platform limits that are still open are listed in the README under
[Platform notes and known limits](README.md#platform-notes-and-known-limits).

## Unreleased

### Fixed

- Wide glyphs are kept intact when widgets overlap, submodels are clipped, or text cursors change their style.
  Clipped halves and stale combining marks are cleared.
- Terminal output filters control characters from cell marks as well as base characters.
- **Linux and macOS keys.** `Delete`, `Home` and `End` no longer arrive with Alt, Shift or Control, because the number in
  `ESC [ n ~` was read as a modifier. A modifier is read only after a `;`, as in `ESC [ 1 ; 5 A`.
- **Linux and macOS keys.** PageUp, PageDown, Insert, Shift+Tab (`ESC [ Z`) and F1 to F12 are decoded, so `Viewport`,
  `Paginator` and `LiveLog` receive their page keys there. Modifiers come from the `;` form (`ESC [ 5 ; 5 ~` is
  Ctrl+PageUp). The letter form of F1 to F4 with a modifier (`ESC [ 1 ; 5 P`) is not read.
- **Wide characters.** The wide set is the Unicode 15.1 East Asian Width W and F table, so symbols such as ✅, ❌, ⭐
  and ⌚ take two columns, as they do in a terminal. Narrow symbols in the emoji block, such as U+1F321, take one.
- **Modals.** `MessageModal` and `ListSelectModal` lay their text out inside the modal they draw. A modal in a container
  smaller than the one requested no longer writes past it. A bordered message no longer overwrites the bottom border of
  a three-row modal.
- **Bordered `Table`.** A table one row high no longer writes its header below its area.
- **`TextArea`.** The cursor is placed after the last character when the horizontal scroll cuts through a wide glyph.
- **`CheckboxList`.** The selection stays inside the items when they shrink, so keys, clicks and the highlight act on
  the same row.
- **Layout.** A percentage constraint on a very wide area no longer overflows.
- **Windows output.** The console writer is taken when each write happens, not when the app is built, so the output is
  written after the console is set to UTF-8. This is the cause of the `?` characters listed under the 1.1.0 known
  issues. Tests cover the writer only; this was not checked in a Windows console.

## 1.1.0 (changes since v1.0.1)

### Added

- **Copy-on-select**, an option that is off by default. `TextInputState.CopyOnSelect` and
  `FormInputs.CopyOnSelect` return a command when keyboard selection changes the selected text.
  Typing, collapsing a selection and moving focus copy nothing.
- **Time and paging widgets**, each a state type the model owns plus a stateless view:
  `PaginatorState` and `PaginatorView`, `StopwatchState` and `StopwatchView`, `TimerState` and
  `TimerView`.
- **Diff options** on `DiffBlock` (`DiffOptions`): a tinted row for each added and removed line,
  folding of unchanged context around each change (`ContextLines`), and a height cap with an
  expandable "… N more rows" footer (`MaxRows`). Also `DiffBlock.Describe` for a header line and
  `DiffBlock.TintOf` for deriving a tint from any color.
- **`FoldedText`**: text that shows its first lines and an expandable "… +N lines" footer.
- **Text fields and forms**: selection with Shift and a movement key or Ctrl+A, cut, copy and paste
  through the clipboard, `FormInputs` (a form of text fields a model keeps as one value), and
  `FocusRing` (focus as an immutable model value).
- **Clipboard**: `IClipboard`, `TerminalClipboard` (the Windows system clipboard; OSC 52 elsewhere,
  off over SSH unless enabled), `Cmds.SetClipboard` and `Cmds.ReadClipboardAsPaste`.
- **Input on Linux and macOS**: keys are read as bytes, bracketed paste arrives as one `PasteMsg`,
  and Alt with a letter keeps its modifier.
- **Terminal modes**: `TuiMode.Inline` (a block below the cursor, with earlier output kept above it)
  and `SuspendAsync` (hand the terminal to another program, then take it back).
- **`TuiTestHost`**: tests a whole screen without a terminal.
- **`WindowsFolderPicker.PickAsync`**: a folder dialog that does not block the calling thread.
- **`Calendar`** takes a culture for month and day names.
- **Demo modes**: `--smoke`, `--paste-probe <log>` and `--inline`.
- **Continuous integration**: build and tests on Linux, Windows and macOS; pseudo-terminal checks on
  Linux and macOS; NativeAOT publish on Linux and Windows.
- **Target**: .NET 11 (`net11.0`) alongside .NET 10 (`net10.0`).
- **License**: Apache-2.0.

### Changed

- A character typed with Alt and no Control is a shortcut, so it is no longer inserted into a text
  field. A character typed with Control and Alt (AltGr on Windows) is still inserted.
- Pasting text with nothing usable in it (only control characters) keeps the selection.
- `FocusRing` collections are immutable, and two rings compare by content.
- The Windows clipboard opens for a window it owns, not a null owner.

### Fixed

- `FoldedText` keeps its footer when its area is shorter than its limit.
- `Paginator.ForItems` no longer overflows for totals near `int.MaxValue`.
- `TimerState` settles a clock that is already past its duration.
- Page keys did nothing in a zero-height `Viewport`.
- `Tree` walks its nodes with an explicit stack, not recursion.
- The folder picker reports real failures instead of treating them as a cancel.
- `Tabs` hit-testing, long CJK words in `Paragraph`, and a null-state crash in `CheckboxList`.
- A narrow character that overwrites half of a wide glyph blanks the other half.
- Password masking counts one character per text element.
- A held key keeps its repeat count on Windows.
- Negative layout sizes and weights are read as zero.
- Text is measured and cut by grapheme cluster.
- The color mode is chosen from the terminal profile.
- The terminal's Ctrl+C handling and saved console state are restored exactly on exit.
- Output is not read from the keyboard or drawn when it is not a terminal.

### Known issues

- **Windows console output:** some box-drawing characters and symbols can show as `?`. The cause is
  known: the output writer is captured before the output encoding is set to UTF-8. The fix is
  pending.
- **Mouse:** read in full-screen mode on Windows only. Inline mode turns it off.
- **Paste on Windows** arrives as key messages, not as `PasteMsg`.
- **Clipboard reading** works on Windows only.
- **Text areas** have no selection, so copy-on-select does not apply to them.
- **Not yet checked in a real terminal emulator:** OSC 52 copy, `SuspendAsync`, and inline-mode
  redraw on resize and the cursor position after exit.
