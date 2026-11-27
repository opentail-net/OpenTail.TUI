# Next: paginator, stopwatch, timer, copy-on-select option, widget catalogue (plan, 27 Nov)

Status key: [x] done, [~] started, [ ] not started. Branch: main.

## 1. Paginator (done, pushed 50e4501)
Why: paged lists (Bubbles has one). Files: Widgets/Paginator.cs, OpenTail.TUI.Tests/PaginatorTests.cs.
Contracts:
- PaginatorState is a readonly record struct the model owns. default(PaginatorState) is valid: one page, page 0.
- PageCount is at least 1. Page is always inside [0, PageCount-1]; constructors clamp, they never throw on a bad page.
- ForItems(total, perPage): pages = ceil(total / perPage), at least 1. Throws on negative total or perPage < 1.
- Next/Previous/First/Last never leave the range (no wrap-around).
- ItemRange(total, perPage): start = Page*perPage, count = clamp(total-start, 0, perPage).
- HandleKey: Left/PageUp = previous, Right/PageDown = next, Home/End = first/last, other keys = no change.
- PaginatorView: Dots draws one glyph per page ("○•○"); Numeric draws "2/3". Dots does not shrink, so use Numeric for long lists.

## 2. Stopwatch (done, pushed 50e4501)
Why: elapsed time, pausable. Files: Widgets/Stopwatch.cs, OpenTail.TUI.Tests/StopwatchAndTimerTests.cs.
Contracts:
- StopwatchState(Elapsed, Running, LastTick). The model calls Start/Stop/Tick/Reset with a DateTime; no clock is read inside.
- Tick(now) advances only while running. A time earlier than LastTick adds nothing (clock went back).
- Stop(now) adds the time up to now, then freezes. Reset() returns to zero and stops.
- Format: "mm:ss.t" (tenths), "h:mm:ss.t" from one hour. Negative spans show as zero.
- The model drives it with Cmds.Tick and TickMsg.Time (the DemoModel pattern).

## 3. Timer (done, pushed 50e4501)
Why: countdown with a finish. Files: Widgets/Timer.cs (type names TimerState / TimerView; "Timer" would clash with System.Threading.Timer in files that import both).
Contracts:
- TimerState(Duration, Clock) wraps a StopwatchState. Remaining = max(0, Duration - Elapsed).
- When elapsed reaches Duration (on Tick or Stop) the timer holds at Duration and stops. Finished is then true.
- Start on a finished timer does nothing; Reset() restarts it. Negative Duration throws.
- TimerView draws Remaining with the same format as the stopwatch; FinishedStyle optionally replaces the style when done.

## 4. Copy-on-select option (done for text fields and forms, 27 Nov)
Reading taken: "highlighting to copy automatically" = an option where making a selection copies it. Decided 27 Nov: yes, gated by a flag, off by default.
Scope to decide with you:
- [x] Which widgets: TextInput and FormInputs (the focused field). TextArea has no selection yet (roadmap item B), so it is not covered. Viewport and LogViewport have none either.
- [x] Trigger: keyboard selection only (Shift with a movement key, Ctrl+A). It copies each time the selected text changes to something non-empty, so a held Shift+arrow writes the clipboard once per step. Mouse selection does not exist yet on any widget.
- [x] Output: a Cmd (Cmds.SetClipboard) that the model returns, so the copy stays a command and is testable. Off unless the enabled flag is set. Tests: CopyOnSelectTests.
Not the same as word-level highlighting in diffs (still a separate item; needs a decision on word boundaries first).

## 5. Widget catalogue in the demo (deferred, 27 Nov)
- [ ] A "catalogue" mode in the demo: one page per widget, using PaginatorView + PaginatorState for navigation.
- [ ] Each page shows the widget with live sample data (the timer and stopwatch tick; the diff uses the DiffBlock options).
- [ ] Keep it in the Demo project only; no library change.

## 6. Docs and checks
- [x] WIDGETS.md rows for each new widget.
- [x] Full suite passes (Release, 1712 results: 856 tests, each run on net10 and net11); committed and pushed after it passed.

## 7. Review defects (ChatGPT review of d6c1a7e, 27 Nov)
The review found defects in the widgets above and in the text fields. All were confirmed in the code and fixed.
- [x] Alt+character entered text fields (TextInput, TextArea). Fix: a character with Alt and no Control is a shortcut, not text. Control with Alt (AltGr on Windows) still types. Tests: Review27NovDefectTests.
- [x] Pasting text with nothing usable in it deleted the selection (TextInputState.Insert). Fix: sanitise first; return the state unchanged when nothing is left. TextAreaState.Insert already checked this, so it was not changed.
- [x] FoldedText lost its footer in areas shorter than its limit. Fix: the footer sits on min(limit - 1, height - 1), and IsFooterAt uses the same row.
- [x] Paginator.ForItems overflowed near int.MaxValue. Fix: ceiling division without adding perPage - 1. ItemRange is computed in 64 bits.
- [x] TimerState accepted a clock already past its duration. Fix: the constructor settles it (held at the duration, stopped).
- [x] Windows clipboard round trip (opt-in, OPENTAIL_TEST_SYSTEM_CLIPBOARD=1): passes on net10 and net11, 2 results, 0 skipped. The clipboard text was saved and restored.
- [x] CI on d6c1a7e (from the review): 5 of 5 jobs passed. Ubuntu: 1,710 passed, 2 skipped (the two opt-in clipboard tests).
- [x] Decided 27 Nov: copy-on-select is worth doing, gated by a flag (section 4, done for text fields and forms).
- [ ] Open: the demo catalogue (section 5) is still to do; it is not needed for the core library.