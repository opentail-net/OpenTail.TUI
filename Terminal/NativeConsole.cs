using System.Runtime.InteropServices;

namespace OpenTail.TUI.Terminal;

/// <summary>
/// Windows-native console input via <c>ReadConsoleInput</c>, source-generated P/Invoke
/// (<c>[LibraryImport]</c> — no reflection, fully AOT/trim-safe). <c>Console.ReadKey</c> only
/// ever surfaces keyboard events; it silently discards mouse records internally, and there's no
/// way to run it alongside a second reader on the same input queue (whichever call gets to a
/// queued record first consumes it). So mouse support means replacing the reader entirely rather
/// than adding a second one — this class is that replacement, decoding both key and mouse
/// records from the single OS-level input queue itself.
/// </summary>
internal static partial class NativeConsole
{
    private const int StdInputHandle = -10;
    private const int StdOutputHandle = -11;

    private const uint EnableProcessedInput = 0x0001;
    private const uint EnableMouseInput = 0x0010;
    private const uint EnableWindowInput = 0x0008;
    private const uint EnableExtendedFlags = 0x0080;
    private const uint EnableQuickEditMode = 0x0040;

    private const ushort KeyEventType = 1;
    private const ushort MouseEventType = 2;

    private const uint MouseMoved   = 0x0001;
    private const uint DoubleClick  = 0x0002;
    private const uint MouseWheeled = 0x0004;

    private const uint FromLeft1stButtonPressed = 0x0001;
    private const uint RightmostButtonPressed = 0x0002;

    private const uint RightAltPressed = 0x0001;
    private const uint LeftAltPressed = 0x0002;
    private const uint RightCtrlPressed = 0x0004;
    private const uint LeftCtrlPressed = 0x0008;
    private const uint ShiftPressed = 0x0010;

    private static nint _inputHandle;
    private static uint _originalMode;
    private static bool _modeCaptured;

    public enum ReadResult
    {
        /// <summary>Nothing queued right now — caller should back off briefly before polling again.</summary>
        Empty,

        /// <summary>A record was read and discarded (key-up, mouse move/wheel, etc.) — more may
        /// be queued immediately behind it, so the caller should poll again without sleeping.</summary>
        Consumed,

        /// <summary><paramref name="evt"/> is populated with a real key press or mouse click.</summary>
        Actionable,
    }

    /// <summary>Grabs the console input handle and switches on mouse reporting. Windows'
    /// "QuickEdit Mode" is on by default and captures mouse clicks for text selection instead of
    /// delivering them to the app, so that has to be explicitly turned off — <c>ENABLE_EXTENDED_FLAGS</c>
    /// is required for that bit to actually take effect. Returns false (leaving the console mode
    /// untouched) if anything about this fails, e.g. not running on a real Windows console.</summary>
    public static bool TryEnableMouseInput()
    {
        try
        {
            _inputHandle = GetStdHandle(StdInputHandle);
            if (_inputHandle == nint.Zero || _inputHandle == new nint(-1))
                return false;

            if (!GetConsoleMode(_inputHandle, out _originalMode))
                return false;

            _modeCaptured = true;

            // Clearing ENABLE_PROCESSED_INPUT is required or the console driver intercepts Ctrl+C
            // as a signal before it ever reaches ReadConsoleInput — with no CancelKeyPress handler
            // registered, that terminates the process without ever restoring alt-screen/cursor state.
            var newMode = (_originalMode & ~EnableQuickEditMode & ~EnableProcessedInput) | EnableExtendedFlags | EnableMouseInput | EnableWindowInput;
            return SetConsoleMode(_inputHandle, newMode);
        }
        catch (DllNotFoundException)
        {
            return false;
        }
        catch (EntryPointNotFoundException)
        {
            return false;
        }
    }

    /// <summary>Restores the input mode saved by <see cref="TryEnableMouseInput"/>, then forgets it. Forgetting matters:
    /// the next session must capture a fresh mode, and must not restore a snapshot left over from this one.</summary>
    public static void RestoreMode()
    {
        if (_modeCaptured && _inputHandle != nint.Zero)
            SetConsoleMode(_inputHandle, _originalMode);

        _modeCaptured = false;
        _inputHandle = nint.Zero;
    }

    public static bool TryGetWindowSize(out int width, out int height)
    {
        width = 0;
        height = 0;

        try
        {
            var outputHandle = GetStdHandle(StdOutputHandle);
            if (outputHandle == nint.Zero || outputHandle == new nint(-1))
                return false;

            if (!GetConsoleScreenBufferInfo(outputHandle, out var info))
                return false;

            width = info.Window.Right - info.Window.Left + 1;
            height = info.Window.Bottom - info.Window.Top + 1;
            return width > 0 && height > 0;
        }
        catch (DllNotFoundException)
        {
            return false;
        }
        catch (EntryPointNotFoundException)
        {
            return false;
        }
    }

    /// <summary>Top-left corner of the visible window within the screen buffer, or (0, 0) if it is unknown.</summary>
    private static (int Left, int Top) WindowOrigin()
    {
        try
        {
            var outputHandle = GetStdHandle(StdOutputHandle);
            if (outputHandle == nint.Zero || outputHandle == new nint(-1))
                return (0, 0);

            if (!GetConsoleScreenBufferInfo(outputHandle, out var info))
                return (0, 0);

            return (info.Window.Left, info.Window.Top);
        }
        catch (DllNotFoundException)
        {
            return (0, 0);
        }
        catch (EntryPointNotFoundException)
        {
            return (0, 0);
        }
    }

    public static ReadResult TryReadEvent(out ConsoleInputEvent evt)
    {
        evt = default;

        if (_inputHandle == nint.Zero)
            return ReadResult.Empty;

        if (!GetNumberOfConsoleInputEvents(_inputHandle, out var count) || count == 0)
            return ReadResult.Empty;

        var buffer = new InputRecord[1];
        if (!ReadConsoleInput(_inputHandle, buffer, 1, out var read) || read == 0)
            return ReadResult.Empty;

        return Decode(buffer[0], out evt);
    }

    /// <summary>Turns one raw record into an event. Key-up records and mouse moves without a button are
    /// <see cref="ReadResult.Consumed"/>. Kept apart from the console call, so it can be tested without a console.</summary>
    internal static ReadResult Decode(InputRecord record, out ConsoleInputEvent evt)
    {
        evt = default;

        if (record.EventType == KeyEventType && record.KeyDown != 0)
        {
            // A repeated press arrives as one record with a repeat count. The count is kept, so every press is sent on:
            // the model then sees the same keys it would have seen had each press arrived separately.
            evt = ConsoleInputEvent.FromKey(
                (ConsoleKey)record.VirtualKeyCode, (char)record.UnicodeChar, record.KeyControlKeyState, record.RepeatCount);
            return ReadResult.Actionable;
        }

        if (record.EventType == MouseEventType)
        {
            // The mouse position is in screen-buffer coordinates. Convert it to the visible window, so
            // clicks in a scrolled buffer land where they are drawn.
            var (originX, originY) = WindowOrigin();
            var mouseX = record.MouseX - originX;
            var mouseY = record.MouseY - originY;

            if (record.EventFlags == MouseWheeled)
            {
                int delta = (short)(record.ButtonState >> 16);
                if (delta > 0)
                {
                    evt = ConsoleInputEvent.FromMouse(mouseX, mouseY, Runtime.MouseButton.ScrollUp);
                    return ReadResult.Actionable;
                }
                if (delta < 0)
                {
                    evt = ConsoleInputEvent.FromMouse(mouseX, mouseY, Runtime.MouseButton.ScrollDown);
                    return ReadResult.Actionable;
                }
            }
            else if (record.EventFlags == MouseMoved)
            {
                if ((record.ButtonState & FromLeft1stButtonPressed) != 0)
                {
                    evt = ConsoleInputEvent.FromMouse(mouseX, mouseY, Runtime.MouseButton.LeftDrag);
                    return ReadResult.Actionable;
                }
            }
            else if (record.EventFlags == DoubleClick)
            {
                if ((record.ButtonState & FromLeft1stButtonPressed) != 0)
                {
                    evt = ConsoleInputEvent.FromMouse(mouseX, mouseY, Runtime.MouseButton.LeftDouble);
                    return ReadResult.Actionable;
                }
            }
            else if (record.EventFlags == 0)
            {
                if ((record.ButtonState & FromLeft1stButtonPressed) != 0)
                {
                    evt = ConsoleInputEvent.FromMouse(mouseX, mouseY, Runtime.MouseButton.Left);
                    return ReadResult.Actionable;
                }

                if ((record.ButtonState & RightmostButtonPressed) != 0)
                {
                    evt = ConsoleInputEvent.FromMouse(mouseX, mouseY, Runtime.MouseButton.Right);
                    return ReadResult.Actionable;
                }

                // ButtonState == 0: all buttons released
                evt = ConsoleInputEvent.FromMouse(mouseX, mouseY, Runtime.MouseButton.LeftRelease);
                return ReadResult.Actionable;
            }
        }

        return ReadResult.Consumed;
    }

    // INPUT_RECORD is a native union (EventType tag + KEY_EVENT_RECORD/MOUSE_EVENT_RECORD/...
    // sharing the same 16 bytes from offset 4). Both records happen to be the same size, so one
    // explicit-layout struct covering the fields from each we actually care about is enough —
    // whichever fields don't apply to the current EventType are simply never read.
    [StructLayout(LayoutKind.Explicit, Size = 20)]
    internal struct InputRecord
    {
        [FieldOffset(0)] public ushort EventType;

        [FieldOffset(4)] public int KeyDown;
        [FieldOffset(8)] public ushort RepeatCount;
        [FieldOffset(10)] public ushort VirtualKeyCode;
        [FieldOffset(14)] public ushort UnicodeChar;
        [FieldOffset(16)] public uint KeyControlKeyState;

        [FieldOffset(4)] public short MouseX;
        [FieldOffset(6)] public short MouseY;
        [FieldOffset(8)] public uint ButtonState;
        [FieldOffset(16)] public uint EventFlags;
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial nint GetStdHandle(int nStdHandle);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetConsoleMode(nint hConsoleHandle, out uint lpMode);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetConsoleMode(nint hConsoleHandle, uint dwMode);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetNumberOfConsoleInputEvents(nint hConsoleInput, out uint lpNumberOfEvents);

    [LibraryImport("kernel32.dll", EntryPoint = "ReadConsoleInputW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ReadConsoleInput(nint hConsoleInput, [Out] InputRecord[] lpBuffer, uint nLength, out uint lpNumberOfEventsRead);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetConsoleScreenBufferInfo(nint hConsoleOutput, out ConsoleScreenBufferInfo lpConsoleScreenBufferInfo);

    [StructLayout(LayoutKind.Sequential)]
    private struct Coord
    {
        public short X;
        public short Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SmallRect
    {
        public short Left;
        public short Top;
        public short Right;
        public short Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ConsoleScreenBufferInfo
    {
        public Coord Size;
        public Coord CursorPosition;
        public ushort Attributes;
        public SmallRect Window;
        public Coord MaximumWindowSize;
    }

    internal readonly struct ConsoleInputEvent
    {
        public bool IsMouse { get; private init; }
        public ConsoleKey Key { get; private init; }
        public char Char { get; private init; }
        public bool Shift { get; private init; }
        public bool Alt { get; private init; }
        public bool Control { get; private init; }
        public int MouseX { get; private init; }
        public int MouseY { get; private init; }
        public Runtime.MouseButton MouseButton { get; private init; }

        /// <summary>How many presses this event stands for. A record always stands for at least one.</summary>
        public int RepeatCount { get; private init; }

        public static ConsoleInputEvent FromKey(ConsoleKey key, char ch, uint controlKeyState, ushort repeatCount) => new()
        {
            IsMouse = false,
            Key = key,
            Char = ch,
            Shift = (controlKeyState & ShiftPressed) != 0,
            Alt = (controlKeyState & (LeftAltPressed | RightAltPressed)) != 0,
            Control = (controlKeyState & (LeftCtrlPressed | RightCtrlPressed)) != 0,
            RepeatCount = Math.Max(1, (int)repeatCount),
        };

        public static ConsoleInputEvent FromMouse(int x, int y, Runtime.MouseButton button) => new()
        {
            IsMouse = true,
            MouseX = x,
            MouseY = y,
            MouseButton = button,
        };
    }
}
