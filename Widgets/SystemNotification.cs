namespace OpenTail.TUI.Widgets;

using System;
using System.Diagnostics;
using System.Text;

/// <summary>Pops a real OS-level desktop notification — Action Center on Windows, Notification
/// Center on macOS, whatever implements the freedesktop.org spec on Linux — not anything drawn
/// inside the terminal. Unlike <see cref="ToastOverlay"/>, which renders a notification panel
/// into the <see cref="Core.CellBuffer"/>, this one is visible even if the terminal window isn't
/// focused. Same defensive shape as <see cref="Link.TryOpen"/>: returns false instead of throwing
/// on any failure (unsupported platform, missing notify-send, Focus Assist silently swallowing
/// it, ...) — a notification failing should never take a running TUI down with it.</summary>
public static class SystemNotification
{
    public static bool Show(string title, string message)
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                // There's no official, dependency-free toast API for an unpackaged console app —
                // this is the widely-used community trick of activating a real WinRT toast via
                // PowerShell under Explorer's already-registered AppUserModelID (always present
                // on Windows 10/11), rather than pulling in a NuGet package plus a Start Menu
                // shortcut registration just for a demo feature. Best-effort: Windows notification
                // settings, Focus Assist, or a stripped-down install can all suppress it silently.
                var script = BuildWindowsToastScript(title, message);
                var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
                Process.Start(new ProcessStartInfo("powershell.exe")
                {
                    ArgumentList = { "-NoProfile", "-NonInteractive", "-WindowStyle", "Hidden", "-EncodedCommand", encoded },
                    CreateNoWindow = true,
                    UseShellExecute = false,
                });
            }
            else if (OperatingSystem.IsMacOS())
            {
                var script = "display notification " + AppleScriptQuote(message) + " with title " + AppleScriptQuote(title);
                Process.Start(new ProcessStartInfo("osascript") { ArgumentList = { "-e", script } });
            }
            else if (OperatingSystem.IsLinux())
            {
                Process.Start(new ProcessStartInfo("notify-send") { ArgumentList = { title, message } });
            }
            else
            {
                return false;
            }

            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static string BuildWindowsToastScript(string title, string message) =>
        "[Windows.UI.Notifications.ToastNotificationManager, Windows.UI.Notifications, ContentType = WindowsRuntime] > $null\n" +
        "[Windows.Data.Xml.Dom.XmlDocument, Windows.Data.Xml.Dom, ContentType = WindowsRuntime] > $null\n" +
        "$template = [Windows.UI.Notifications.ToastNotificationManager]::GetTemplateContent([Windows.UI.Notifications.ToastTemplateType]::ToastText02)\n" +
        "$text = $template.GetElementsByTagName('text')\n" +
        "$text[0].AppendChild($template.CreateTextNode(" + PowerShellText(title) + ")) > $null\n" +
        "$text[1].AppendChild($template.CreateTextNode(" + PowerShellText(message) + ")) > $null\n" +
        "$toast = [Windows.UI.Notifications.ToastNotification]::new($template)\n" +
        "[Windows.UI.Notifications.ToastNotificationManager]::CreateToastNotifier('Microsoft.Windows.Explorer').Show($toast)\n";

    // The text goes in as base64, never as script text: base64 has no quote or metacharacter, so
    // nothing in a title or message can end the PowerShell string early. Escaping ' is not enough:
    // PowerShell also reads curly quotes such as U+2019 as string delimiters.
    private static string PowerShellText(string value) =>
        "[Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('" + Convert.ToBase64String(Encoding.UTF8.GetBytes(value)) + "'))";

    private static string AppleScriptQuote(string value) => "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
}
