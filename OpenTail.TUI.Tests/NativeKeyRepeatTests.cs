namespace OpenTail.TUI.Tests;

using System.Collections;
using System.Reflection;
using System.Runtime.InteropServices;

// The Windows console folds repeated presses of one key into one INPUT_RECORD with a repeat count. These tests decode
// such records without a console, so they run on every CI platform.
public class NativeKeyRepeatTests
{
    private const ushort KeyEvent = 0x0001;
    private const ushort UpArrowVirtualKey = 0x26;

    private static readonly Assembly Library = typeof(Cell).Assembly;
    private static readonly Type NativeConsoleType = Library.GetType("OpenTail.TUI.Terminal.NativeConsole", throwOnError: true)!;
    private static readonly Type RecordType = Library.GetType("OpenTail.TUI.Terminal.NativeConsole+InputRecord", throwOnError: true)!;
    private static readonly MethodInfo Decode = NativeConsoleType.GetMethod("Decode", BindingFlags.NonPublic | BindingFlags.Static)!;

    private static object KeyRecord(bool keyDown, ushort repeatCount, ushort virtualKey = UpArrowVirtualKey)
    {
        var record = Activator.CreateInstance(RecordType)!;
        SetField(record, "EventType", KeyEvent);
        SetField(record, "KeyDown", keyDown ? 1 : 0);
        SetField(record, "RepeatCount", repeatCount);
        SetField(record, "VirtualKeyCode", virtualKey);
        return record;
    }

    private static void SetField(object record, string name, object value) =>
        RecordType.GetField(name)!.SetValue(record, value);

    private static (string Result, object Event) DecodeRecord(object record)
    {
        var args = new object?[] { record, null };
        var result = Decode.Invoke(null, args)!;
        return (result.ToString()!, args[1]!);
    }

    private static int RepeatCountOf(object evt) =>
        (int)evt.GetType().GetProperty("RepeatCount")!.GetValue(evt)!;

    [Fact]
    public void RepeatedKeyPress_KeepsItsRepeatCount()
    {
        var (result, evt) = DecodeRecord(KeyRecord(keyDown: true, repeatCount: 3));

        Assert.Equal("Actionable", result);
        Assert.Equal(3, RepeatCountOf(evt));
        Assert.Equal(ConsoleKey.UpArrow, evt.GetType().GetProperty("Key")!.GetValue(evt));
    }

    [Fact]
    public void SinglePress_HasARepeatCountOfOne()
    {
        var (_, evt) = DecodeRecord(KeyRecord(keyDown: true, repeatCount: 1));

        Assert.Equal(1, RepeatCountOf(evt));
    }

    [Fact]
    public void ZeroRepeatCount_StillMeansOnePress()
    {
        var (result, evt) = DecodeRecord(KeyRecord(keyDown: true, repeatCount: 0));

        Assert.Equal("Actionable", result);
        Assert.Equal(1, RepeatCountOf(evt));
    }

    [Fact]
    public void LargestRepeatCount_IsNotTruncated()
    {
        var (_, evt) = DecodeRecord(KeyRecord(keyDown: true, repeatCount: ushort.MaxValue));

        Assert.Equal(ushort.MaxValue, RepeatCountOf(evt));
    }

    [Fact]
    public void KeyUp_IsConsumedNotActionable()
    {
        var (result, _) = DecodeRecord(KeyRecord(keyDown: false, repeatCount: 3));

        Assert.Equal("Consumed", result);
    }

    [Fact]
    public void KeyPresses_YieldOneMessagePerPress()
    {
        var (_, evt) = DecodeRecord(KeyRecord(keyDown: true, repeatCount: 4));

        var driver = Library.GetType("OpenTail.TUI.Terminal.TerminalDriver", throwOnError: true)!;
        var presses = (IEnumerable)Method(driver, "KeyPresses").Invoke(null, new[] { evt })!;
        var messages = presses.Cast<object>().ToList();

        Assert.Equal(4, messages.Count);
        Assert.All(messages, message => Assert.Equal(ConsoleKey.UpArrow, ((KeyMsg)message).Key));
    }

    [Fact]
    public void RecordLayout_MatchesTheWindowsKeyEventRecord()
    {
        // INPUT_RECORD: EventType at 0, then the 16-byte KEY_EVENT_RECORD from offset 4 (bKeyDown, wRepeatCount,
        // wVirtualKeyCode, wVirtualScanCode, UnicodeChar, dwControlKeyState).
        Assert.Equal(0, Marshal.OffsetOf(RecordType, "EventType").ToInt32());
        Assert.Equal(4, Marshal.OffsetOf(RecordType, "KeyDown").ToInt32());
        Assert.Equal(8, Marshal.OffsetOf(RecordType, "RepeatCount").ToInt32());
        Assert.Equal(10, Marshal.OffsetOf(RecordType, "VirtualKeyCode").ToInt32());
        Assert.Equal(14, Marshal.OffsetOf(RecordType, "UnicodeChar").ToInt32());
        Assert.Equal(16, Marshal.OffsetOf(RecordType, "KeyControlKeyState").ToInt32());
        Assert.Equal(20, Marshal.SizeOf(RecordType));
    }

    private static MethodInfo Method(Type owner, string name) =>
        owner.GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)!;
}
