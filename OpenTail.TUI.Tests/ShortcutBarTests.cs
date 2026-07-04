namespace OpenTail.TUI.Tests;

public class ShortcutBarTests
{
    private static readonly Shortcut[] TwoShortcuts =
    [
        new Shortcut(ConsoleKey.Escape, "Esc", "cancel"),
        new Shortcut(ConsoleKey.Enter, "Enter", "confirm"),
    ];

    [Fact]
    public void HitTest_ClickWithinFirstShortcutRegion_ReturnsItsKey()
    {
        var area = new Rect(0, 5, 40, 1);

        var key = ShortcutBar.HitTest(area, TwoShortcuts, mouseX: 5, mouseY: 5);

        Assert.Equal(ConsoleKey.Escape, key);
    }

    [Fact]
    public void HitTest_ClickWithinSecondShortcutRegion_ReturnsItsKey()
    {
        var area = new Rect(0, 5, 40, 1);

        var key = ShortcutBar.HitTest(area, TwoShortcuts, mouseX: 20, mouseY: 5);

        Assert.Equal(ConsoleKey.Enter, key);
    }

    [Fact]
    public void HitTest_ClickInTheSpacingBetweenShortcuts_ReturnsNull()
    {
        var area = new Rect(0, 5, 40, 1);

        var key = ShortcutBar.HitTest(area, TwoShortcuts, mouseX: 15, mouseY: 5);

        Assert.Null(key);
    }

    [Fact]
    public void HitTest_WrongRow_ReturnsNull()
    {
        var area = new Rect(0, 5, 40, 1);

        Assert.Null(ShortcutBar.HitTest(area, TwoShortcuts, mouseX: 5, mouseY: 6));
    }

    [Fact]
    public void HitTest_OutsideHorizontalBounds_ReturnsNull()
    {
        var area = new Rect(5, 5, 10, 1);

        Assert.Null(ShortcutBar.HitTest(area, TwoShortcuts, mouseX: 2, mouseY: 5));
        Assert.Null(ShortcutBar.HitTest(area, TwoShortcuts, mouseX: 20, mouseY: 5));
    }

    [Fact]
    public void HitTest_EmptyShortcutList_ReturnsNull()
    {
        var area = new Rect(0, 0, 40, 1);

        Assert.Null(ShortcutBar.HitTest(area, [], mouseX: 5, mouseY: 0));
    }

    [Fact]
    public void Render_DrawsBracketedLabelsAndActionsInOrder()
    {
        var buffer = new CellBuffer(40, 1);

        new ShortcutBar(TwoShortcuts, Theme.Dark).Render(new Rect(0, 0, 40, 1), buffer);

        var sb = new StringBuilder();
        for (var x = 0; x < 40; x++) sb.Append(buffer[x, 0].Rune.ToString());
        var row = sb.ToString();

        Assert.Contains("Esc", row, StringComparison.Ordinal);
        Assert.Contains("cancel", row, StringComparison.Ordinal);
        Assert.True(row.IndexOf("Esc", StringComparison.Ordinal) < row.IndexOf("Enter", StringComparison.Ordinal));
    }
}

public class ClickableShortcutBarTests
{
    private static readonly Shortcut[] Shortcuts =
    [
        new Shortcut(ConsoleKey.Escape, "Esc", "back"),
        new Shortcut(ConsoleKey.H, "H", "hide"),
        new Shortcut(ConsoleKey.F5, "F5", "refresh"),
    ];

    private static MouseMsg Click(int x, int y, int width, int height, MouseButton button = MouseButton.Left) =>
        new(x, y, button, width, height);

    [Fact]
    public void OnMouse_BeforeAnyRender_ReturnsNull()
    {
        var bar = new ClickableShortcutBar(Theme.Dark);

        var result = bar.OnMouse(Click(2, 9, 40, 10));

        Assert.Null(result);
    }

    [Fact]
    public void OnMouse_ClickOnRenderedShortcut_SynthesizesItsKeyMsg()
    {
        var bar = new ClickableShortcutBar(Theme.Dark);
        var buffer = new CellBuffer(40, 10);
        bar.Render(buffer, Shortcuts);

        // Bottom row (height-1 = row 9), well within the first shortcut's hit region.
        var result = bar.OnMouse(Click(2, 9, 40, 10));

        Assert.NotNull(result);
        Assert.Equal(ConsoleKey.Escape, result.Key);
    }

    [Fact]
    public void OnMouse_DerivesLowercaseCharFromLetterKeyWhenShortcutDoesNotSpecifyOne()
    {
        var bar = new ClickableShortcutBar(Theme.Dark);
        var buffer = new CellBuffer(40, 10);
        bar.Render(buffer, Shortcuts);

        // "H" shortcut sits right after "[ Esc ] back   " — locate it by re-deriving the hit area.
        var area = new Rect(0, 9, 40, 1);
        var hitX = FindHitX(area, Shortcuts, ConsoleKey.H);

        var result = bar.OnMouse(Click(hitX, 9, 40, 10));

        Assert.Equal('h', result!.Char);
    }

    [Fact]
    public void OnMouse_NonLetterKeyWithNoExplicitChar_ProducesNulChar()
    {
        var bar = new ClickableShortcutBar(Theme.Dark);
        var buffer = new CellBuffer(40, 10);
        bar.Render(buffer, Shortcuts);

        var area = new Rect(0, 9, 40, 1);
        var hitX = FindHitX(area, Shortcuts, ConsoleKey.F5);

        var result = bar.OnMouse(Click(hitX, 9, 40, 10));

        Assert.Equal('\0', result!.Char);
    }

    [Fact]
    public void OnMouse_RightClick_IsIgnored()
    {
        var bar = new ClickableShortcutBar(Theme.Dark);
        var buffer = new CellBuffer(40, 10);
        bar.Render(buffer, Shortcuts);

        var result = bar.OnMouse(Click(2, 9, 40, 10, MouseButton.Right));

        Assert.Null(result);
    }

    [Fact]
    public void OnMouse_ClickOffTheBarRow_ReturnsNull()
    {
        var bar = new ClickableShortcutBar(Theme.Dark);
        var buffer = new CellBuffer(40, 10);
        bar.Render(buffer, Shortcuts);

        var result = bar.OnMouse(Click(2, 3, 40, 10));

        Assert.Null(result);
    }

    [Fact]
    public void Resolve_RespectsLeftInsetPlacement()
    {
        var bar = new ClickableShortcutBar(Theme.Dark, new BarPlacement(LeftInset: 2));
        var buffer = new CellBuffer(40, 10);
        bar.Render(buffer, Shortcuts);

        // A click at the buffer's literal left edge (inside the inset) must miss.
        var result = bar.OnMouse(Click(0, 9, 40, 10));

        Assert.Null(result);
    }

    private static int FindHitX(Rect area, IReadOnlyList<Shortcut> shortcuts, ConsoleKey target)
    {
        for (var x = area.X; x < area.Right; x++)
        {
            if (ShortcutBar.HitTest(area, shortcuts, x, area.Y) == target)
                return x;
        }

        throw new InvalidOperationException($"No hit region found for {target}");
    }
}
