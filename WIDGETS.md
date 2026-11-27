# Widget catalog — find it before you hand-roll it

Organized by **problem**, not alphabetically — the failure mode this file exists to prevent
is "I need X, let me write it" instead of "I need X, let me check what already handles it."
If you're about to compute a centered rect by hand, reinvent a scrollbar, or write your own
`(area.Width - w) / 2`, there's almost certainly something below that already does it —
correctly, and shared with every other screen.

Everything lives in `OpenTail.TUI.Widgets` unless noted. Every widget implements `IWidget`
(`void Render(Rect area, CellBuffer buffer)`) and is a **stateless renderer** — construct it
fresh each frame with whatever data/style it needs, don't retain it as UI state. Where a widget
needs cross-frame state (cursor position, scroll offset), that state is a separate `readonly
record struct` (e.g. `TextInputState`, `ViewportState`) that your `IModel` owns and mutates in
`Update`, then hands to the widget in `View`. This split is what makes `IModel.Update` testable
without a real terminal.

## Text & typography

| Need | Use |
|---|---|
| Plain styled text | `Text(content, style)` |
| A styled run to compose into a line | `Span(text, style)` + `InlineText.Render(buffer, x, y, maxRight, spans)` |
| Pulsing/glowing text (color oscillates over time) | `GlowText(text, phase, low, high, speed)` |
| Text cycling through hue (rainbow) | `RainbowText(text, phase, spread, style)` |
| A clickable hyperlink (app-detected, not a native OSC 8 terminal link) | `Link(text, style)` — always renders underlined; hit-test with `Link.HitTest(area, clickX, clickY)`, then launch it with `Link.TryOpen(url)`. Only for read-only display text — a widget that already owns clicks for its area (`TextInput`, `Table`, ...) keeps owning them, see WIDGETS.md's Conventions section |
| A clickable folder path that opens in the OS file manager — never runs anything at that path | `Link.TryOpenFolder(path)` — refuses unless `Directory.Exists(path)` first (a file, executable or not, is rejected before any process starts) and launches the file manager by name (`explorer.exe`/`open`/`xdg-open`) rather than shell-executing the path, so there's no file-association lookup that could run something instead of browsing it |
| Text that reveals character-by-character on a timer | `TypewriterText(text, visibleTextElements, style)` |
| Text with a pulsing indent (breathing effect) | `PulseRevealText(text, phase, style, maxIndent, speed)` |
| Text scrolling horizontally (marquee/ticker) | `Marquee(text, phase, style)` |
| Markdown with headers/bold/lists/links | `MarkdownBlock(markdownText, ...)` — `[text](url)` renders as a `Link` (label only, underlined); hit-test a click with `MarkdownBlock.HitTest(area, clickX, clickY)` (or `.FindLinks(area)` for the full list) |
| Syntax-highlighted code (strings/numbers/keywords) | `CodeBlock(code, ...)` |
| Unified diff / patch display: added, removed, context and header styling, line numbers, and row hit-testing. `DiffOptions` adds a tinted row for each added and removed line (`RowBackground`, derived from the theme's success and error colors; `AddedBackground` and `RemovedBackground` override them), folding of unchanged context around each change (`ContextLines`), and a height cap with a "… N more rows" footer (`MaxRows`). The caller owns `ExpandedFolds` and `ShowAllRows`, and flips them on `FoldAt(area, x, y)` and `IsMoreAt(area, y)` clicks | `DiffBlock(DiffBlock.ParseUnified(diff), theme, new DiffOptions(...))`; the older `(lines, theme, showLineNumbers)` form still works. `DiffBlock.Summarize(lines)` gives counts, `DiffBlock.Describe(summary)` a header such as "Added 9 lines, removed 2 lines", `DiffBlock.HitTest(...)` hit-tests plain rows, `DiffBlock.TintOf(color)` derives a tint from any color, and `RowCount` is the number of rows drawn at the current options |
| A one-shot color flash on an event (e.g. "just passed") | `VisualEffects.Flash(baseStyle, flashBg, flashFg, opacity)` — decays to `baseStyle` as the caller drives `opacity` toward 0 |
| A continuous glow style without a whole widget | `VisualEffects.Glow(low, high, phase, speed)` |

## Layout & structure

| Need | Use |
|---|---|
| Split a `Rect` into columns/rows (fixed, percentage, weighted-fill) | `Layout.Horizontal()/.Vertical().Constraints(...).Split(area)` — constraints: `Length`, `Percentage`, `Min`, `Max`, `Fill(weight)` |
| A two-pane master/detail or editor/log split with a drawable divider, ratio state, min sizes, hit-testing, and mouse resizing math | `SplitPane.Compute(...)` / `SplitPane(...).Render(...)` + `SplitPaneState.FromMouse(...)` |
| A bordered box with a title | `Box(title, borderStyle, titleStyle)`; inner content area via `Box.Inner(area)` |
| A border with more style/alignment control | `Panel(title, BorderType, TitleAlignment, ...)` — `BorderType`: Rounded/Square/Double/Heavy/Ascii |
| A horizontal rule/divider, optionally labeled | `Rule(label, style)` |
| A breadcrumb trail (`Home > Settings > Profile`) | `Breadcrumbs(path, ...)`; hit-test a click with `Breadcrumbs.HitTest(area, path, separator, clickX)` — clicking segment `i` means "go up to this level," i.e. the caller truncates its own path/state to `i + 1` entries, same as a native breadcrumb; the widget only reports which segment was clicked |
| Tab headers with an active tab | `Tabs(titles, activeIndex, ...)` |
| An expand/collapse section with nested content | `Collapsible(title, expanded, content, ...)` — content is any `IWidget` |
| Long text that shows its first lines and an expandable "… +N lines" footer | `FoldedText(lines, maxLines, expanded, ...)` — the caller flips `expanded` when `IsFooterAt(area, y)` reports a click |
| Copy a selection to the clipboard as it is made (an option, off by default) | `TextInputState.CopyOnSelect(enabled, before, after, clipboard)` for a text field, or `FormInputs.CopyOnSelect(enabled, before, after, clipboard)` for a form's focused field. Pass the state before and after the key; each returns a `Cmd` for the model to return, or null. Only keyboard selection counts (Shift with a movement key, Ctrl+A). Typing, collapsing a selection, or moving focus copies nothing. `TextArea` has no selection yet, so it has no copy-on-select |
| A centered empty/loading/error state with optional message and action hint | `Placeholder(title, message, theme, kind, actionHint)` — keeps empty panels and transient states visually consistent without hand-centering strings |

## Lists, tables & trees

| Need | Use |
|---|---|
| A scrollable single-column list with a selected row | `ListView(items, selectedIndex, itemStyle, selectedStyle)`; hit-test a click with `ListView.HitTest(area, itemCount, selectedIndex, clickY)` (auto-centers the window on the selection) |
| **Click a row to select it, click the selected row again to activate** | `RowClick.Index(clickY, listTopY, scrollOffset, visibleCount, rowHeight)` + `RowClick.IsActivate(clickedIndex, selectedIndex)` — centralizes the index math only; you still own whatever windowing/scroll policy you're using (linear scroll, cursor-centered, pagination, none) |
| A multi-column table (fixed/star-weighted widths, optional borders/zebra striping) | `Table(columns, rows, headerStyle, ...)` — `TableColumn(header, ColumnWidth.Fixed(n)/.Star(weight))` |
| Filter a list/table/command source while preserving original indexes and keeping selection valid | `FilterList.Apply(items, query, selector, mode)` + `FilterState(query, selectedIndex)` — use contains or fuzzy matching, then feed the resulting items to `ListView`, `Table`, or `CommandMenu` |
| A checkbox list | `CheckboxList(items, selectedIndex, ...)` — `CheckboxItem(label, isChecked)` |
| An expandable tree | `Tree(root, style)` — `TreeNode(label) { Children, Expanded }` |
| A file/directory picker | `FilePicker(entries, selectedIndex, itemStyle, selectedStyle, directoryStyle)` — `FileEntry(name, isDirectory, depth)`; caller owns directory listing/expand state, mirroring `Tree` |
| A command palette / fuzzy-pickable menu with groups and badges | `CommandMenu(items, selectedIndex, theme, marker)` — `CommandMenuItem(group, label, shortcut, badge, active, detail)`; hit-test rows with `CommandMenu.HitTest(area, items, clickX, clickY)` |
| A command palette backed by ids, aliases, shortcuts, fuzzy search, and stable registration order | `CommandRegistry(commands).Search(query)` + `CommandRegistry.ToMenuItems(matches)` feeding `CommandMenu` — the registry owns discovery/filtering; the menu stays a renderer |

## Scrolling & live content

| Need | Use |
|---|---|
| A plain scrollable block of lines | `Viewport(lines, ViewportState, style)` — `ViewportState.HandleKey(key, contentHeight, visibleHeight)` already handles Up/Down/PageUp/PageDown/Home/End; don't hand-roll offset arithmetic |
| A scrollable chat/transcript with user/assistant/tool/error blocks, wrapped bodies, collapsed entries, and role styling | `TranscriptView(entries, ViewportState, theme)` — `TranscriptEntry(role, text, title?, collapsed?)` measures wrapped height with `TranscriptView.MeasureHeight(...)`; map mouse clicks back to source entries with `TranscriptView.HitTest(...)` |
| A scrollable log with per-line keyword highlighting + scrollbar | `LogViewport(lines, ViewportState, style, highlights)` — `LogHighlightRule(text, style)` |
| **A live, growing log that auto-follows the tail** (streaming output, run logs) | `LiveLogState` (bottom-anchored: `LinesBack` counts back from the tail, so "following" is just `LinesBack == 0` — no recomputation as lines keep arriving) + `LiveLog(visibleLines, formatter, pinnedBottomLine?)`. Use `LiveLogState.HandleKey(...)` for scroll keys and `.VisibleWindow(lines, height)` to get what to pass to `LiveLog` |
| A bounded preview for pasted text before accepting it into a prompt/editor | `PasteSummary.FromText(text)` + `PastePreview(summary, theme)` — normalizes line endings, counts logical lines/chars, and shows a safe clipped preview with an overflow row |
| A standalone scrollbar to pair with your own scrolling content | `Scrollbar(totalItems, viewportSize, currentScroll, style, thumbStyle)` |

## Input

| Need | Use |
|---|---|
| A single-line text field (cursor, selection, paste) | `TextInputState` (pure key-handling: arrows, Shift+arrows and Ctrl+A to select, Home/End, Backspace/Delete, Unicode grapheme-aware; `Insert(text)` for pasted text; `SelectedText`) + `TextInput(state, style, cursorStyle)`; hit-test clicks with `TextInput.HitTest(area, state, clickX)`. Copy, cut and paste: model commands `Cmds.SetClipboard(clipboard, text)` and `Cmds.ReadClipboardAsPaste(clipboard)` (see "Reaching outside the terminal"). Alt with a letter is a shortcut and is not inserted; a character typed with Control and Alt (AltGr on Windows) is inserted |
| A multi-line text field | `TextAreaState` (adds Up/Down/Enter to `TextInputState`'s key handling, lines delimited by `'\n'`) + `TextArea(state, style, cursorStyle)` |
| A labeled settings/form panel composed from existing input widgets, with focus marker, help text, validation errors, disabled labels, and field hit-testing | `FormLayout(fields, focus, theme)` — each `FormField(label, editor, help?, error?, disabled?, id?)` accepts any `IWidget`. The focus is a `FocusRing` the model owns: `FormLayout.CreateFocus(fields)`, `FormLayout.MoveFocus(ring, key)` for Tab and Shift+Tab, `FormLayout.Click(ring, fields, area, rowGap, x, y)`. The older `FormLayout(fields, FormState, theme)` still works |
| A form of single-line text fields the model keeps as one value: focus, typing, paste, selection, copy and cut | `FormInputs.Create(new[] { new FormInputField(id, label, value) })`; in `Update`, `Inputs = Inputs.Update(msg)` (Tab moves focus, keys and paste go to the focused field); in `View`, `new FormLayout(Inputs.Fields(theme), Inputs.Focus, theme).Render(area, buffer)`; `Inputs.ValueOf(id)`, `Inputs.SelectedText`, `Inputs.Cut()` |

## Progress, status & charts

| Need | Use |
|---|---|
| A progress bar with a label beside/over it | `ProgressBar(fraction, filledStyle, emptyStyle).WithLabel(text, ProgressLabelMode)` — don't build one out of `new string('=', n)` |
| A percentage bar with the label centered *inside* the fill, inverted | `Gauge(fraction, filledStyle, emptyStyle, label?)` — the ratatui look, distinct from `ProgressBar` |
| A countdown line ("Starting in 5s (Esc cancel \| any key go now)") | `CountdownLine(remainingSeconds, action, style, cancelHint, proceedHint)` — plain via `.Render`, pulsing via `.RenderGlowing(area, buffer, phase, low, high)` |
| A spinner | `Spinner(frame, style)` — drive `frame` from your own phase/tick counter |
| Paging through a list (page dots or "2/3") | `PaginatorState` (owned by the model; `ForItems(total, perPage)`, `HandleKey(key)` for Left/Right/PageUp/PageDown/Home/End, `ItemRange(total, perPage)` for the slice to show) + `PaginatorView(state, PaginatorForm.Dots or Numeric, style)`. Use `Numeric` for long lists: dots do not shrink |
| An elapsed-time clock that can pause | `StopwatchState` (model-owned; `Start(now)`, `Stop(now)`, `Tick(now)`, `Reset()`, where `now` is the time of a `TickMsg`) + `StopwatchView(state, style)`. The state never reads the system clock, so tests use fixed times |
| A countdown that stops at zero | `TimerState(duration)` (model-owned; same `Start/Stop/Tick/Reset`; `Finished` once it reaches zero) + `TimerView(state, style, finishedStyle?)`. Start on a finished timer does nothing until `Reset()` |
| A list of background tasks with per-item state + inline progress | `TaskList(items, spinnerFrame, theme, progressWidth)` — `TaskListItem(name, progress?, TaskListItemState, detail?)`; states: Pending/Running/Succeeded/Warning/Failed |
| A bottom/top status bar with left- and right-aligned segments | `StatusBar(left, right, backgroundStyle)` |
| A compact status/usage dashboard with label/value/detail rows and optional gauges | `MetricGrid(metrics, theme)` — `MetricItem(label, value, state, fraction?, detail?)` plus `MetricGrid.Summarize(metrics)` for overall health; hit-test metric rows with `MetricGrid.HitTest(...)` |
| A bar chart | `BarChart(data, ...)` — `BarData(label, value)` |
| A compact inline trend chart | `Sparkline(data, style, min?, max?)` |
| A month calendar grid | `Calendar(date, ...)` — the week starts on Sunday. Month and day names follow the culture passed as the last argument, or the current culture: `Calendar(date, culture: CultureInfo.GetCultureInfo("de-DE"))` |
| A traffic-light color for a pass/fail ratio (all/some/none passed) | `Theme.ForRatio(passed, total)` on your `Theme` instance — don't write another `passed == total ? Success : ...` ternary chain |

## Toggles & sliders

| Need | Use |
|---|---|
| An on/off switch | `ToggleSwitch(isOn, offStyle, onStyle?)` |
| A draggable value slider | `Slider(value, min, max, trackStyle, thumbStyle?)`; hit-test with `Slider.HitTest(area, min, max, clickX)` |

## Modals & popups

| Need | Use |
|---|---|
| **Center a popup in its container and clear its background** | `ModalHelper.FillCentered(container, width, height, fillStyle, buffer)` — returns the resulting `Rect` to draw content into. Don't hand-write `mx = (area.Width - mw) / 2` — every occurrence of that formula in this codebase turned out to disagree with a sibling copy eventually |
| Just the centered rect, no fill (e.g. you're drawing a `Box` border instead) | `ModalHelper.CenterRect(container, width, height)` — clamps so it never overflows the container, unlike hand-rolled centering |
| A drop-shadow effect under a popup | `ModalHelper.RenderShadow(popupRect, buffer)` |
| An action-required / permission prompt with severity, detail lines, selectable actions, keyboard state, and mouse hit-testing | `ActionRequiredPanel(title, summary, actions, state, theme, severity, details)` + `ActionRequiredState.HandleKey(...)` / `ActionRequiredPanel.HitTest(...)` — keeps approval policy in your app while centralizing the terminal layout |
| **If a modal needs mouse hit-testing, compute its size/rect with a method your `Update` and `View` both call** — not two independently-typed copies of the same `mw`/`mh` formula. They will drift. |

## Errors

| Need | Use |
|---|---|
| Pretty-print an exception (Spectre-style: bold header, dimmed frames, colored `in file:line`) | `ExceptionView(exception, ...)` |
| Render review/lint/check findings with severity, message, file/line/rule, selection, hit-testing, and summary counts | `FindingList(findings, selectedIndex, theme)` + `FindingList.Summarize(findings)` + `FindingList.HitTest(...)` — reusable for code review findings, diagnostics, failed checks, and search results |

## Shortcuts & mouse

| Need | Use |
|---|---|
| **A clickable `[Key] Action` shortcut bar** (bottom of screen) | `ClickableShortcutBar(theme, placement = default)`, where `BarPlacement(leftInset, rightInset, bottomOffset)` moves the bar — `.Render(buffer, shortcuts)` in `View`, `.OnMouse(mouse)` in `Update` returns a synthesized `KeyMsg?` to dispatch. Handles rect placement, hit-testing, and the `ConsoleKey → char` remap in one place; don't reconstruct any piece of this by hand |
| Just the bar's rendering/hit-test primitives (no click-to-KeyMsg wiring) | `ShortcutBar(shortcuts, theme)` + static `ShortcutBar.HitTest(area, shortcuts, x, y)` |
| Map keyboard input to stable command ids and derive shortcut-bar / command-palette items from the same source | `KeyMap(bindings).Match(key)` with `KeyBinding(commandId, key, label, action, char?, modifiers...)`; use `.ToShortcuts()` for `ShortcutBar` and `.ToCommands()` for `CommandRegistry` |
| The shortcut data type | `Shortcut(key, label, action, char?)` |

## Pixel/image rendering

| Need | Use |
|---|---|
| Freehand pixel drawing (braille-cell dot matrix, 2×4 pixels/cell) | `CanvasWidget(pixelWidth, pixelHeight, style)` + `.SetPixel(x, y)` |
| Render an actual bitmap (half-block technique, 1×2 pixels/cell, full color) | `ImageWidget(Color[,] pixels)` — or `ImageWidget.FromBmpFile(path)` to decode an uncompressed 24/32-bit BMP directly (no image-decoding dependency; convert a photo to BMP with any image editor) |

## Reaching outside the terminal

| Need | Use |
|---|---|
| A clickable hyperlink | `Link` — see "Text & typography" above |
| A clickable folder path that opens in the OS file manager | `Link.TryOpenFolder(path)` — see "Text & typography" above |
| A real OS desktop notification (Action Center / Notification Center / libnotify) — not a panel drawn in the terminal | `SystemNotification.Show(title, message)` — visible even if the terminal window isn't focused; returns false rather than throwing on any failure (unsupported platform, missing `notify-send`, Focus Assist silently swallowing it) |
| Pick a folder with the Windows folder dialog | `WindowsFolderPicker.Pick(initialPath)` waits for the user; `WindowsFolderPicker.PickAsync(initialPath)` keeps the calling thread free. Both return `null` only when the user cancels, and any other failure is thrown. Windows only: call it behind `OperatingSystem.IsWindows()` |
| Copy text to, or read it from, the clipboard from a terminal app | `TerminalClipboard(output, policy?)`, an `IClipboard`. On Windows it uses the system clipboard; elsewhere it sends OSC 52, which asks the terminal to copy the text. OSC 52 is off over SSH (`SSH_CONNECTION`, `SSH_CLIENT`, `SSH_TTY` set) unless `new ClipboardPolicy(Osc52Mode.Enabled)`. Reading uses the system clipboard only, so on Linux and macOS there is no read yet |

## Core primitives (`OpenTail.TUI.Core`)

| Need | Use |
|---|---|
| Measure/truncate text by **display width**, not `.Length` | `TextWidth.MeasureText(text)`, `TextWidth.Truncate(text, maxWidth, ellipsis="…")` — `.Length`-based truncation silently misrenders on any CJK/emoji content |
| Fit dynamic lines inside a fixed rectangle after borders/headers/footers are accounted for | `TextBudget.From(area).ReserveRows(chromeRows).ReserveColumns(chromeColumns).FitLines(lines)` — truncates by display width, clamps empty space to no-op, and replaces the last visible row with an overflow indicator when more content exists |
| A semantic color palette consistent across a screen | `Theme` (`Text`, `Muted`, `Primary`, `Accent`, `Success`, `Warning`, `Error`, ...) — `Theme.Dark` is the default |
| Blend/interpolate colors, sine-pulse a value | `VisualEffects.Lerp(from, to, amount)`, `VisualEffects.SinePulse(phase, speed)`, `VisualEffects.HsvToRgb(h, s, v)` |

## Runtime (`OpenTail.TUI.Runtime`)

| Need | Use |
|---|---|
| **A background `Cmd` task needs to publish live progress for `View` to read** | `Published<T>` — lock-free (`Interlocked.Exchange` + `Volatile.Read`), no shared mutable collection is ever touched by both sides at once. Reach for this the moment a background task would otherwise need a hand-rolled `lock` around a `Dictionary`/`List` that `View` also reads — that combination is a live crash (`InvalidOperationException: Collection was modified`) waiting to happen, not just a style nit |
| Decide whether to enter rich TUI mode or fall back to plain output / ASCII glyphs | `TerminalProfile.Current()` — exposes `IsInteractive`, ANSI/color/truecolor/Unicode support, plus `Choose(unicode, ascii)` and `Glyph(unicode, ascii)` for deliberate degradation |
| Run several commands concurrently / in sequence | `Cmds.Batch(cmd1, cmd2, ...)` / `Cmds.Sequence(...)` |
| Fire a message after a delay, or repeatedly | `Cmds.Tick(delay, t => msg)` |
| Quit the app | `Cmds.Quit()` |
| Copy text to the clipboard, or read the clipboard into a paste, from a model's `Update` | `Cmds.SetClipboard(clipboard, text)` produces no message; `Cmds.ReadClipboardAsPaste(clipboard)` produces a `PasteMsg`. A failure reaches the model as `CommandFailedMsg` |
| Pasted text as one message, not one key per character | `PasteMsg(Text)`. Linux and macOS read bracketed paste from the raw keyboard. Windows still delivers a paste as key messages; see the README's "Platform notes and known limits" |
| Draw in a block below the cursor, keeping the shell's output above it | `new TuiApp(model, TuiMode.Inline, inlineHeight: 10)`. Keys work. The mouse is off in inline mode, because a mouse position is a screen position the block cannot map. `TuiMode.FullScreen` is the default |
| Give the terminal to another program (an editor, a shell), then take it back | `await app.SuspendAsync(async ct => ...)`. Nothing is drawn while it runs, and the screen is repainted afterwards |
| Test a whole screen without a terminal | `TuiTestHost(model, width, height)` with `Send`, `Resize`, `Render()`, `Frame` (the cells), `LastOutput` (the bytes a terminal would receive) and `DrainPending()` |
| Focus as model state: tab order, disabled controls, a modal trap | `FocusRing.Create(ids)` with `Next`, `Previous`, `Focus(id)`, `SetEnabled(id, enabled)` and `Restrict(ids)`. An immutable value the model stores |

---

### Conventions worth relying on

A few behaviors are load-bearing enough that code (and tests) assume them without re-checking
each time. Each of these was learned the hard way — by a bug or a miscounted test — so treat a
change to any of them as a breaking change, not a tweak:

- **Interactive widgets split into `XState` (pure `HandleKey`/`HandleMouse` transitions) + `X`
  (stateless `Render`)** — `TextInput`, `NumberInput`, `Slider`, `CheckboxList`, `ShortcutBar`.
  Popups/overlays that don't own persistent state instead expose a **static `Draw`**
  (`DropdownOverlay.Draw`, `ToastOverlay.Draw`) rather than implementing `IWidget` — that's
  intentional, not an inconsistency to "fix".
- **`Rect.Right`/`Rect.Bottom` are exclusive bounds** (`X + Width` / `Y + Height`), matching
  `Table`'s and every other widget's loop conditions (`x < area.Right`). Treat them as one-past-
  the-end, not the last valid coordinate.
- **`Table` always draws the divider row under the header**, whether `bordered` is `true` or
  `false` — data rows start at `area.Y + 2`, not `area.Y + 1`. Getting this wrong silently
  off-by-ones every row/selection index against the widget (this cost several tests a debugging
  pass before the divider was the obvious culprit).
- **Every widget's `Render` must no-op, not throw, on a zero/negative-size or off-buffer `Rect`**
  (`area.Width <= 0`, `area.Height <= 0`, negative `area.X`/`area.Y`). When a widget reads the
  buffer through anything other than `SetCell`/`SetText` (which bounds-check and no-op safely),
  e.g. the raw `buffer[x, y]` indexer used to preserve style under a rendered cursor, the
  bounds check has to be written by hand — `SetCell`'s safety doesn't cover it. (`PasswordInput`
  shipped a negative-Y crash here once already; don't reintroduce the pattern.)
- **Time, paging and copy-on-select keep the clock and the selection out of the view.** `StopwatchState` and `TimerState` never read the system clock: the model passes the time of each `TickMsg` into `Start`, `Stop` and `Tick`, so tests use fixed times. `PaginatorState` is a page number and a count, both clamped. `TextInputState.CopyOnSelect` and `FormInputs.CopyOnSelect` return a command for the model to return; they never write the clipboard themselves.
- **Public widget constructor parameter names are load-bearing** — call sites bind to them with
  named arguments (`bordered:`, `selectedIndex:`, ...). A rename is a breaking change across
  every caller, not a cosmetic edit; grep for `ParamName:` across the whole repository
  before renaming one.

### When you still don't find it here

If you're about to write layout math, scroll-offset math, or centering math that isn't covered
above, that's a real signal — either something nearby already solves it and this file is
incomplete (fix the file), or it's genuinely new and worth adding as a primitive here rather
than as one-off logic in a screen. Widgets in this catalog got there because the same problem
was independently hand-solved 2–9 times across screens before someone noticed; you don't have
to wait for that to happen a third time.
