namespace OpenTail.TUI.Tests;

public class FocusRingTests
{
    private static readonly FocusRing Form = FocusRing.Create(new[] { "name", "email", "save", "cancel" });

    [Fact]
    public void Create_FocusesTheFirstEnabledControl()
    {
        Assert.Equal("name", Form.Focused);
        Assert.Null(FocusRing.Create(Array.Empty<string>()).Focused);
    }

    [Fact]
    public void Next_MovesThroughTheOrder_AndWrapsAtTheEnd()
    {
        Assert.Equal("email", Form.Next().Focused);
        Assert.Equal("name", Form.Next().Next().Next().Next().Focused);
    }

    [Fact]
    public void Previous_WrapsToTheLastControl()
    {
        Assert.Equal("cancel", Form.Previous().Focused);
    }

    [Fact]
    public void DisabledControls_AreSkippedButStayInTheOrder()
    {
        var ring = Form.SetEnabled("email", false);

        Assert.Equal("save", ring.Next().Focused);
        Assert.Equal(new[] { "name", "email", "save", "cancel" }, ring.Order);
        Assert.False(ring.IsEnabled("email"));
    }

    [Fact]
    public void Focus_MovesToAnEnabledControl()
    {
        Assert.Equal("cancel", Form.Focus("cancel").Focused);
        Assert.True(Form.Focus("cancel").IsFocused("cancel"));
    }

    [Fact]
    public void Focus_OnADisabledOrUnknownControl_LeavesFocusAlone()
    {
        var ring = Form.SetEnabled("save", false);

        Assert.Equal("name", ring.Focus("save").Focused);
        Assert.Equal("name", Form.Focus("nowhere").Focused);
    }

    [Fact]
    public void DisablingTheFocusedControl_MovesFocusForward()
    {
        var ring = Form.Focus("email").SetEnabled("email", false);

        Assert.Equal("save", ring.Focused);
    }

    [Fact]
    public void Restrict_TrapsFocusInTheModal_AndTheCallerRingRestoresIt()
    {
        var form = FocusRing.Create(new[] { "name", "email", "ok", "cancel" }).Focus("email");

        var trapped = form.Restrict(new[] { "ok", "cancel" });

        Assert.Equal(new[] { "ok", "cancel" }, trapped.Order);
        Assert.Equal("ok", trapped.Focused);
        Assert.Equal("email", form.Focused); // the ring the modal was opened from is unchanged
    }

    [Fact]
    public void Restrict_KeepsFocusThatIsAlreadyInsideTheModal()
    {
        var ring = FocusRing.Create(new[] { "name", "ok", "cancel" }).Focus("cancel");

        Assert.Equal("cancel", ring.Restrict(new[] { "ok", "cancel" }).Focused);
    }

    [Fact]
    public void DefaultRing_IsEmptyAndDoesNotThrow()
    {
        var ring = default(FocusRing);

        Assert.Empty(ring.Order);
        Assert.Null(ring.Next().Focused);
        Assert.Null(ring.Previous().Focused);
        Assert.Null(ring.Focus("anything").Focused);
    }

    [Fact]
    public void KeysDriveTheRing_ThroughAnIModel()
    {
        var host = new TuiTestHost(new FormModel(Form), 10, 1);

        host.Send(new KeyMsg(ConsoleKey.Tab, '\t', false, false, false));
        Assert.Equal("email", ((FormModel)host.Model).Ring.Focused);

        host.Send(new KeyMsg(ConsoleKey.Tab, '\t', true, false, false));
        Assert.Equal("name", ((FormModel)host.Model).Ring.Focused);
    }

    private sealed class FormModel(FocusRing ring) : IModel
    {
        public FocusRing Ring { get; private set; } = ring;

        public Cmd? Init() => null;

        public (IModel Model, Cmd? Cmd) Update(IMsg msg)
        {
            if (msg is KeyMsg { Key: ConsoleKey.Tab } tab)
                Ring = tab.Shift ? Ring.Previous() : Ring.Next();

            return (this, null);
        }

        public void View(Rect area, CellBuffer buffer)
        {
        }
    }
}
