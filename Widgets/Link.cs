namespace OpenTail.TUI.Widgets;

using System;
using System.Diagnostics;
using System.IO;
using OpenTail.TUI.Core;

/// <summary>A single line of text that behaves like a hyperlink: <see cref="Render"/> always
/// underlines it (that's the widget's whole identity, same way <see cref="PasswordInput"/> always
/// masks — <paramref name="style"/> customizes color/weight, not the shape), <see cref="HitTest"/>
/// reports whether a click landed on it, and <see cref="TryOpen"/> launches a URL in the OS's
/// default handler. This is deliberately app-detected rather than a native terminal hyperlink
/// (the OSC 8 escape sequence) — no core rendering-pipeline changes, works the same in every
/// terminal, and the click is wired through <c>Update</c> like any other widget. Because of that,
/// it only makes sense on read-only display text: a widget that already owns clicks for its own
/// area (<see cref="TextInput"/> positioning a cursor, <see cref="Table"/> selecting a row, ...)
/// should keep owning them — see WIDGETS.md's "Conventions" section.</summary>
public sealed class Link(string text, Style style = default) : IWidget
{
    public void Render(Rect area, CellBuffer buffer)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        buffer.SetText(area.X, area.Y, text, style.WithUnderline(), area.Width);
    }

    public static bool HitTest(Rect area, int clickX, int clickY) =>
        area.Width > 0 && area.Height > 0 && clickY == area.Y && clickX >= area.X && clickX < area.Right;

    /// <summary>Launches <paramref name="url"/> in the OS's default handler (a browser, for an
    /// http(s) URL). Windows can shell-execute a URL directly; macOS and Linux have no equivalent
    /// for arbitrary URLs, so this shells out to <c>open</c>/<c>xdg-open</c> respectively. Returns
    /// false instead of throwing on any failure — an unrecognized platform, a malformed URL, a
    /// missing <c>xdg-open</c> — because a dead link should never take a running TUI down with it.</summary>
    public static bool TryOpen(string url)
    {
        try
        {
            // Web links only. On Windows, shell-executing anything else would run a local program,
            // a script or a custom protocol handler, so those are refused before a process starts.
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                return false;

            var target = uri.AbsoluteUri;
            if (OperatingSystem.IsWindows())
                Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
            else if (OperatingSystem.IsMacOS())
                Process.Start("open", target);
            else if (OperatingSystem.IsLinux())
                Process.Start("xdg-open", target);
            else
                return false;

            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>Opens <paramref name="path"/> in the OS's file manager (Explorer/Finder/whatever
    /// the desktop's default file manager is) — this never runs anything at that path, by
    /// construction, not just by convention. Two separate guarantees make that true: (1)
    /// <see cref="Directory.Exists"/> must succeed first, so any file — executable or not — is
    /// rejected before a process is ever started; (2) unlike <see cref="TryOpen"/>, this launches
    /// the file manager by name (<c>explorer.exe</c>/<c>open</c>/<c>xdg-open</c>) instead of
    /// shell-executing the path, so there's no file-association lookup that could decide to run
    /// something instead of browsing it. The path is passed via <see cref="ProcessStartInfo.ArgumentList"/>
    /// (not a concatenated command string), so spaces or shell metacharacters in the path can't be
    /// misinterpreted as separate arguments or shell syntax.</summary>
    public static bool TryOpenFolder(string path)
    {
        if (!Directory.Exists(path))
            return false;

        try
        {
            if (OperatingSystem.IsWindows())
                Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { path } });
            else if (OperatingSystem.IsMacOS())
                Process.Start(new ProcessStartInfo("open") { ArgumentList = { path } });
            else if (OperatingSystem.IsLinux())
                Process.Start(new ProcessStartInfo("xdg-open") { ArgumentList = { path } });
            else
                return false;

            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
