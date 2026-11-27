using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace OpenTail.TUI.Terminal;

/// <summary>The Windows clipboard, through user32 and kernel32. Text is kept as UTF-16 (CF_UNICODETEXT).</summary>
[SupportedOSPlatform("windows")]
internal sealed partial class WindowsSystemClipboard : IClipboard
{
    private const uint CfUnicodeText = 13;
    private const uint GmemMoveable = 0x0002;
    private const int OpenAttempts = 10;

    // HWND_MESSAGE: a window with no place on screen, used only to own the clipboard while it is open.
    private const nint HwndMessage = -3;

    public ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(TryGetText());
    }

    public ValueTask SetTextAsync(string text, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(text);
        cancellationToken.ThrowIfCancellationRequested();

        if (!TrySetText(text))
            throw new InvalidOperationException("The Windows clipboard refused the text.");

        return ValueTask.CompletedTask;
    }

    /// <summary>Copies the text onto the clipboard. The memory is filled before the clipboard is opened or emptied, so if that
    /// fails the clipboard keeps what it had. The clipboard is opened for a message-only window owned by this call, because
    /// EmptyClipboard with no owner window makes SetClipboardData fail.</summary>
    private static bool TrySetText(string text)
    {
        var chars = (text + "\0").ToCharArray();
        var handle = GlobalAlloc(GmemMoveable, (nuint)(chars.Length * sizeof(char)));
        if (handle == 0)
            return false;

        var target = GlobalLock(handle);
        if (target == 0)
        {
            GlobalFree(handle);
            return false;
        }

        Marshal.Copy(chars, 0, target, chars.Length);
        GlobalUnlock(handle);

        var owner = CreateOwnerWindow();
        if (owner == 0)
        {
            GlobalFree(handle);
            return false;
        }

        try
        {
            if (!OpenWithRetries(owner))
            {
                GlobalFree(handle);
                return false;
            }

            try
            {
                // Once SetClipboardData accepts the memory the system owns it. A refusal leaves it ours to free.
                if (!EmptyClipboard() || SetClipboardData(CfUnicodeText, handle) == 0)
                {
                    GlobalFree(handle);
                    return false;
                }

                return true;
            }
            finally
            {
                CloseClipboard();
            }
        }
        finally
        {
            DestroyWindow(owner);
        }
    }

    private static string? TryGetText()
    {
        var owner = CreateOwnerWindow();
        if (owner == 0)
            return null;

        try
        {
            if (!OpenWithRetries(owner))
                return null;

            try
            {
                if (!IsClipboardFormatAvailable(CfUnicodeText))
                    return null;

                // The clipboard owns this memory, so it is locked and unlocked but never freed.
                var handle = GetClipboardData(CfUnicodeText);
                if (handle == 0)
                    return null;

                var target = GlobalLock(handle);
                if (target == 0)
                    return null;

                try
                {
                    return Marshal.PtrToStringUni(target);
                }
                finally
                {
                    GlobalUnlock(handle);
                }
            }
            finally
            {
                CloseClipboard();
            }
        }
        finally
        {
            DestroyWindow(owner);
        }
    }

    /// <summary>A message-only window that this call owns. The STATIC class is built into Windows, so no class needs registering.</summary>
    private static nint CreateOwnerWindow() =>
        CreateWindowExW(0, "STATIC", string.Empty, 0, 0, 0, 0, 0, HwndMessage, 0, 0, 0);

    /// <summary>Another program may hold the clipboard for a moment, so opening it is retried briefly.</summary>
    private static bool OpenWithRetries(nint owner)
    {
        for (var attempt = 0; attempt < OpenAttempts; attempt++)
        {
            if (OpenClipboard(owner))
                return true;

            Thread.Sleep(10);
        }

        return false;
    }

    [LibraryImport("user32.dll", EntryPoint = "CreateWindowExW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint CreateWindowExW(
        uint exStyle,
        string className,
        string windowName,
        uint style,
        int x,
        int y,
        int width,
        int height,
        nint parent,
        nint menu,
        nint instance,
        nint param);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyWindow(nint window);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool OpenClipboard(nint owner);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseClipboard();

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EmptyClipboard();

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial nint SetClipboardData(uint format, nint handle);

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial nint GetClipboardData(uint format);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsClipboardFormatAvailable(uint format);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial nint GlobalAlloc(uint flags, nuint bytes);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial nint GlobalLock(nint handle);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GlobalUnlock(nint handle);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial nint GlobalFree(nint handle);
}
