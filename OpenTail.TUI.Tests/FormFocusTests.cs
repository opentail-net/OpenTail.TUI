namespace OpenTail.TUI.Tests;

// The form takes its focus from a FocusRing the model owns. These tests cover the ring that CreateFocus builds, the keys and
// clicks that move it, the marker the form draws on the focused row, and a model that uses all of it through the host.
public class FormFocusTests
{
    private static readonly Rect FormArea = new(0, 0, 40, 6);

    private static IReadOnlyList<FormField> ThreeFields(bool emailDisabled = false) =>
    [
        new FormField("Name", new Text("Ada", Style.Default)),
        new FormField("Email", new Text("ada@example.com", Style.Default), IsDisabled: emailDisabled),
        new FormField("Save", new Text("", Style.Default)),
    ];

    /// <summary>The row of the field with the focus marker, or -1 when no row has it.</summary>
    private static int MarkedRow(CellBuffer buffer)
    {
        for (var y = 0; y < buffer.Height; y++)
        {
            if (buffer[0, y].Rune == new Rune('>'))
                return y;
        }

        return -1;
    }

    private static KeyMsg Tab(bool shift = false) => new(ConsoleKey.Tab, '\t', shift, false, false);

    [Fact]
    public void CreateFocus_FocusesTheFirstEnabledField_AndSkipsADisabledOne()
    {
        var ring = FormLayout.CreateFocus(ThreeFields(emailDisabled: true));

        Assert.Equal("Name", ring.Focused);
        Assert.Equal("Save", ring.Next().Focused);
        Assert.False(ring.IsEnabled("Email"));
    }

    [Fact]
    public void Tab_AndShiftTab_MoveFocusThroughTheFields()
    {
        var ring = FormLayout.CreateFocus(ThreeFields());

        var second = FormLayout.MoveFocus(ring, Tab());
        var back = FormLayout.MoveFocus(second!.Value, Tab(shift: true));

        Assert.Equal("Email", second!.Value.Focused);
        Assert.Equal("Name", back!.Value.Focused);
    }

    [Fact]
    public void OtherKeys_AreNotFocusChanges()
    {
        var ring = FormLayout.CreateFocus(ThreeFields());

        Assert.Null(FormLayout.MoveFocus(ring, new KeyMsg(ConsoleKey.A, 'a', false, false, false)));
        Assert.Null(FormLayout.MoveFocus(ring, new KeyMsg(ConsoleKey.DownArrow, '\0', false, false, false)));
    }

    [Fact]
    public void Render_MarksTheFieldTheRingHasFocused()
    {
        var ring = FormLayout.CreateFocus(ThreeFields()).Focus("Email");
        var buffer = new CellBuffer(40, 6);

        new FormLayout(ThreeFields(), ring, Theme.Dark).Render(FormArea, buffer);

        Assert.Equal(1, MarkedRow(buffer));
    }

    [Fact]
    public void Render_WithNoFocusedField_MarksNothing()
    {
        var ring = FormLayout.CreateFocus(ThreeFields(emailDisabled: false)).SetEnabled("Name", false).SetEnabled("Email", false).SetEnabled("Save", false);
        var buffer = new CellBuffer(40, 6);

        new FormLayout(ThreeFields(), ring, Theme.Dark).Render(FormArea, buffer);

        Assert.Equal(-1, MarkedRow(buffer));
    }

    [Fact]
    public void Click_OnAField_FocusesIt_AndOnADisabledField_DoesNot()
    {
        var fields = ThreeFields(emailDisabled: true);
        var ring = FormLayout.CreateFocus(fields);

        // Row 0 is Name, row 1 is Email (disabled), row 2 is Save.
        var clickedSave = FormLayout.Click(ring, fields, FormArea, rowGap: 0, clickX: 5, clickY: 2);
        var clickedEmail = FormLayout.Click(ring, fields, FormArea, rowGap: 0, clickX: 5, clickY: 1);
        var clickedNowhere = FormLayout.Click(ring, fields, FormArea, rowGap: 0, clickX: 5, clickY: 5);

        Assert.Equal("Save", clickedSave.Focused);
        Assert.Equal("Name", clickedEmail.Focused);
        Assert.Equal("Name", clickedNowhere.Focused);
    }

    [Fact]
    public void FieldId_IsUsedForFocus_EvenWhenTheLabelRepeats()
    {
        var fields = new[]
        {
            new FormField("Name", new Text("Ada", Style.Default), Id: "first"),
            new FormField("Name", new Text("Lovelace", Style.Default), Id: "last"),
        };

        var ring = FormLayout.CreateFocus(fields).Next();

        Assert.Equal("last", ring.Focused);
    }

    [Fact]
    public void CreateFocus_RefusesTwoFieldsWithTheSameId()
    {
        var fields = new[]
        {
            new FormField("Name", new Text("Ada", Style.Default)),
            new FormField("Name", new Text("Lovelace", Style.Default)),
        };

        Assert.Throws<ArgumentException>(() => FormLayout.CreateFocus(fields));
    }

    [Fact]
    public void AModalTrap_StopsAClickOnTheFormBehindIt()
    {
        var fields = ThreeFields();
        var ring = FormLayout.CreateFocus(fields).Focus("Email");

        // The modal's own controls are the only ones that can take focus while it is open.
        var trapped = ring.Restrict(new[] { "Save" });
        var clicked = FormLayout.Click(trapped, fields, FormArea, rowGap: 0, clickX: 5, clickY: 1);

        Assert.Equal("Save", trapped.Focused);
        Assert.Equal("Save", clicked.Focused);
    }

    [Fact]
    public void AModel_UsesTheRing_ThroughTheHeadlessHost()
    {
        var host = new TuiTestHost(new FormModel(FormLayout.CreateFocus(ThreeFields())), 40, 6);
        host.Render();
        Assert.Equal(0, MarkedRow(host.Frame));

        host.Send(Tab());
        host.Render();
        Assert.Equal(1, MarkedRow(host.Frame));

        host.Send(Tab());
        host.Render();
        Assert.Equal(2, MarkedRow(host.Frame));
    }

    private sealed class FormModel(FocusRing ring) : IModel
    {
        private FocusRing _ring = ring;

        public Cmd? Init() => null;

        public (IModel Model, Cmd? Cmd) Update(IMsg msg)
        {
            var moved = msg is KeyMsg key ? FormLayout.MoveFocus(_ring, key) : null;
            if (moved is { } next)
                _ring = next;

            return (this, null);
        }

        public void View(Rect area, CellBuffer buffer) =>
            new FormLayout(ThreeFields(), _ring, Theme.Dark).Render(area, buffer);
    }
}
