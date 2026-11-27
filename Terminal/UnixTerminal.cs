using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace OpenTail.TUI.Terminal;

/// <summary>
/// Reads the keyboard of a Unix terminal as bytes, in raw mode, so the keys arrive as the terminal sends them: escape
/// sequences for the arrows and the paste markers intact, and Ctrl+C as a key instead of a signal. It uses termios and
/// poll(2). The layout of struct termios and the flag values differ between systems, so they are set per system below.
/// Linux is checked on a real pseudo-terminal. The macOS values are from the system headers and are not yet checked on a Mac.
/// </summary>
internal static partial class UnixTerminal
{
    private const int StdinFd = 0;
    private const int TcsaNow = 0;
    private const short PollIn = 0x0001;
    private const int Eintr = 4; // the same on Linux and macOS

    // Larger than either system's struct termios (60 bytes on Linux, 72 on macOS), so one buffer serves both.
    private const int TermiosSize = 256;

    private static readonly Layout Current = OperatingSystem.IsMacOS() ? Layout.MacOs : Layout.Linux;

    /// <summary>Where the fields this class touches sit in struct termios, and their flag values, for one system.</summary>
    private readonly record struct Layout(
        int InputFlags,
        int LocalFlags,
        int ControlChars,
        int VMin,
        int VTime,
        uint Ixon,
        uint Isig,
        uint Icanon,
        uint Echo,
        uint Iexten)
    {
        public static readonly Layout Linux = new(
            InputFlags: 0,
            LocalFlags: 12,
            ControlChars: 17,
            VMin: 6,
            VTime: 5,
            Ixon: 0x0400,
            Isig: 0x0001,
            Icanon: 0x0002,
            Echo: 0x0008,
            Iexten: 0x8000);

        public static readonly Layout MacOs = new(
            InputFlags: 0,
            LocalFlags: 24,
            ControlChars: 32,
            VMin: 16,
            VTime: 17,
            Ixon: 0x0200,
            Isig: 0x0080,
            Icanon: 0x0100,
            Echo: 0x0008,
            Iexten: 0x0400);
    }

    /// <summary>Whether this system has the termios layout this class knows.</summary>
    internal static bool IsSupported => OperatingSystem.IsLinux() || OperatingSystem.IsMacOS();

    /// <summary>Puts standard input into raw mode and returns the session that puts the settings back. Null when standard input
    /// is not a terminal, or the settings cannot be read or changed.</summary>
    internal static Session? EnterRawMode()
    {
        if (!IsSupported)
            return null;

        var original = new byte[TermiosSize];
        if (NativeTcgetattr(StdinFd, original) != 0)
            return null;

        var raw = (byte[])original.Clone();
        var localFlags = BinaryPrimitives.ReadUInt32LittleEndian(raw.AsSpan(Current.LocalFlags));
        BinaryPrimitives.WriteUInt32LittleEndian(
            raw.AsSpan(Current.LocalFlags),
            localFlags & ~(Current.Isig | Current.Icanon | Current.Echo | Current.Iexten));

        var inputFlags = BinaryPrimitives.ReadUInt32LittleEndian(raw.AsSpan(Current.InputFlags));
        BinaryPrimitives.WriteUInt32LittleEndian(raw.AsSpan(Current.InputFlags), inputFlags & ~Current.Ixon);

        // A read returns as soon as one byte is there, with no timeout.
        raw[Current.ControlChars + Current.VMin] = 1;
        raw[Current.ControlChars + Current.VTime] = 0;

        return NativeTcsetattr(StdinFd, TcsaNow, raw) == 0 ? new Session(original) : null;
    }

    /// <summary>Waits up to <paramref name="timeoutMilliseconds"/> for standard input to have bytes. True when a read will not block.</summary>
    internal static bool WaitForInput(int timeoutMilliseconds)
    {
        var fds = new[] { new PollFd { Fd = StdinFd, Events = PollIn } };
        return NativePoll(fds, (nuint)fds.Length, timeoutMilliseconds) > 0;
    }

    /// <summary>Reads what is available into <paramref name="buffer"/>. Returns the byte count, 0 when the terminal has closed,
    /// or -1 when a signal interrupted the read and there is nothing to take.</summary>
    /// <exception cref="IOException">The read failed for another reason.</exception>
    internal static int Read(byte[] buffer)
    {
        var count = NativeRead(StdinFd, buffer, (nuint)buffer.Length);
        if (count >= 0)
            return (int)count;

        var error = Marshal.GetLastPInvokeError();
        if (error == Eintr)
            return -1;

        throw new IOException($"Reading the keyboard failed (errno {error}).");
    }

    /// <summary>The settings from before raw mode. Restoring them puts the terminal back the way the shell left it.</summary>
    internal sealed class Session(byte[] original)
    {
        public void Restore() => NativeTcsetattr(StdinFd, TcsaNow, original);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PollFd
    {
        public int Fd;
        public short Events;
        public short Revents;
    }

    [LibraryImport("libc", EntryPoint = "tcgetattr", SetLastError = true)]
    private static partial int NativeTcgetattr(int fd, byte[] termios);

    [LibraryImport("libc", EntryPoint = "tcsetattr", SetLastError = true)]
    private static partial int NativeTcsetattr(int fd, int optionalActions, byte[] termios);

    [LibraryImport("libc", EntryPoint = "poll", SetLastError = true)]
    private static partial int NativePoll(PollFd[] fds, nuint count, int timeout);

    [LibraryImport("libc", EntryPoint = "read", SetLastError = true)]
    private static partial nint NativeRead(int fd, byte[] buffer, nuint count);
}
