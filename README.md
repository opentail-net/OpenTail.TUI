# OpenTail.TUI

**A modern, reactive, Elm-architecture terminal UI framework for .NET.**

Building Terminal User Interfaces (TUIs) in C# has historically involved fighting with the console state, wrestling with partial screen redraws that cause flickering, or adopting heavy event-driven paradigms that feel out of place for modern, dynamic dashboards.

**OpenTail.TUI** takes a completely different approach. Heavily inspired by Elm and Rust's `ratatui`, it brings a strict, unidirectional data flow and a pristine double-buffered rendering engine to the .NET ecosystem. It is designed to let you build rich, 30fps animated terminal dashboards without ever worrying about cursor positions or thread locking.

## Features

- ♻️ **Elm Architecture**: Strict unidirectional flow. You define your `Init`, your `Update` (which handles messages and returns a new state), and your `View` (which renders the state).
- 🎞️ **Zero-Flicker Animations**: A highly optimized `CellBuffer` diffs your UI against the terminal's current state and only writes the changes. It supports smooth 30fps periodic rendering so you can easily implement live timers, spinners, and glowing text.
- 📦 **Component-Driven Widgets**: Includes a massive suite of 20+ layout tools and widgets out of the box:
  - **Layout**: `Box`, `Panel`, `Tabs`, `ModalHelper`
  - **Data Visualization**: `Table`, `Tree`, `Sparkline`, `BarChart`
  - **Formatting & Text**: `MarkdownBlock`, `CodeBlock`, `Calendar`, `Rule`
  - **Inputs & Navigation**: `CheckboxList`, `ToggleSwitch`, `Slider`, `Scrollbar`, `Breadcrumbs`
  - **Animations & Effects**: `Marquee`, `RainbowText`, `GlowText`, `PulseRevealText`, `Spinner`, `CountdownLine`
  - **Terminal Graphics**: `CanvasWidget` (Braille rendering), `ImageWidget` (TrueColor half-block rendering)
- 🎨 **Rich Styling**: First-class support for `Color` structures and `Style` components, gracefully degrading to standard console colors if modern virtual terminal sequences are unsupported.
- 🧵 **Thread Safe**: Background processes return `IMsg` objects that are pumped into the main UI loop, meaning your view code never races against your background workers.

## Quick Start

Here is how simple it is to build an animated application with `OpenTail.TUI`:

```csharp
using OpenTail.TUI.Runtime;
using OpenTail.TUI.Core;
using OpenTail.TUI.Widgets;

public sealed record TickMsg(double Delta) : IMsg;

public class MyCounterApp : IModel
{
    private int _count = 0;
    private double _phase = 0;

    public TuiCmd? Init()
    {
        // Start a 30fps animation ticker loop
        return TuiCmds.Ticker(TimeSpan.FromMilliseconds(33), d => new TickMsg(d));
    }

    public (IModel, TuiCmd?) Update(IMsg msg)
    {
        return msg switch
        {
            KeyMsg k when k.Key == ConsoleKey.Spacebar => 
                (this, TuiCmds.Batch(() => { _count++; return null; })),
            
            KeyMsg k when k.Key == ConsoleKey.Escape => 
                (this, TuiCmds.Quit()),
                
            TickMsg tick => 
                (this, TuiCmds.Batch(() => { _phase += tick.Delta; return null; })),
                
            _ => (this, null)
        };
    }

    public void View(Rect area, CellBuffer buffer)
    {
        buffer.Clear();
        
        var boxArea = new Rect(area.X + 2, area.Y + 2, 40, 10);
        new Box("Hello TUI", Theme.Dark.Primary, Theme.Dark.Text).Render(boxArea, buffer);
        
        var inner = Box.Inner(boxArea);
        
        // Render a glowing text animation that changes based on time (_phase)
        new GlowText($"Count: {_count}", _phase, Theme.Dark.Muted.Foreground.Value, Theme.Dark.Highlight.Foreground.Value, speed: 3.0)
            .Render(new Rect(inner.X + 2, inner.Y + 2, inner.Width - 4, 1), buffer);
            
        buffer.SetText(inner.X + 2, inner.Y + 4, "Press SPACE to increment, ESC to quit", Theme.Dark.Muted, inner.Width - 4);
    }
}
```

## Architecture

1. **`IModel`**: The single source of truth for your screen's state. 
2. **`Update(IMsg msg)`**: The only place state changes occur. When a key is pressed, a background task finishes, or a timer ticks, it yields an `IMsg`. The framework passes it here, you return the new state and optionally a `TuiCmd` to execute a side-effect.
3. **`View(Rect area, CellBuffer buffer)`**: A pure function. It takes the bounds of the terminal and a blank canvas, and you instruct your widgets to draw themselves. The framework handles diffing this buffer against the real terminal window to apply changes instantly with zero tearing.

---

*OpenTail.TUI was built to power FlightDeck—a high-performance, real-time testing dashboard for Agentic AI. If you want to see what it's capable of, take a look at the `CrucibleScreen` dashboard in action!*
