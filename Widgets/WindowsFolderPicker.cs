namespace OpenTail.TUI.Widgets;

using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

using System.Runtime.Versioning;

/// <summary>
/// Opens the Windows Shell IFileOpenDialog folder picker on a dedicated STA thread.
/// No additional NuGet dependencies required — uses only COM interop with shell32.
/// Returns null when the user cancels. Call site must guard with OperatingSystem.IsWindows().
/// </summary>
[SupportedOSPlatform("windows")]
public static class WindowsFolderPicker
{
    /// <summary>Displays the Windows Shell folder picker and returns the selected path, or null if cancelled.</summary>
    public static string? Pick(string? initialPath = null)
    {
        string? result = null;
        var thread = new Thread(() => result = ShowDialog(initialPath));
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        return result;
    }

    private static string? ShowDialog(string? initialPath)
    {
        try
        {
            var dialog = (IFileOpenDialog)new FileOpenDialogCoClass();
            dialog.SetOptions(FOS.FOS_PICKFOLDERS | FOS.FOS_FORCEFILESYSTEM | FOS.FOS_PATHMUSTEXIST);
            dialog.SetTitle("Select Workspace Folder");
            dialog.SetOkButtonLabel("Use this folder");

            if (!string.IsNullOrEmpty(initialPath) && Directory.Exists(initialPath))
            {
                var iid = typeof(IShellItem).GUID;
                if (SHCreateItemFromParsingName(initialPath, IntPtr.Zero, ref iid, out var ptr) == 0 && ptr != IntPtr.Zero)
                {
                    var initItem = (IShellItem)Marshal.GetObjectForIUnknown(ptr);
                    Marshal.Release(ptr);
                    dialog.SetFolder(initItem);
                }
            }

            int hr = dialog.Show(GetDialogOwnerWindow());
            if (hr != 0)
                return null; // user cancelled

            dialog.GetResult(out var resultItem);
            resultItem.GetDisplayName(SIGDN.SIGDN_FILESYSPATH, out var path);
            return path;
        }
        catch
        {
            return null;
        }
    }

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetConsoleWindow();

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hWnd);

    private static IntPtr GetDialogOwnerWindow()
    {
        // Windows Terminal/ConPTY often has a hidden console host; owning the dialog with the
        // foreground terminal window keeps the picker visible and modal to what the user clicked.
        var foreground = GetForegroundWindow();
        if (foreground != IntPtr.Zero && IsWindow(foreground))
            return foreground;

        var console = GetConsoleWindow();
        return console != IntPtr.Zero && IsWindow(console)
            ? console
            : IntPtr.Zero;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
    private static extern int SHCreateItemFromParsingName(
        [MarshalAs(UnmanagedType.LPWStr)] string pszPath,
        IntPtr pbc,
        ref Guid riid,
        out IntPtr ppv);

    [Flags]
    private enum FOS : uint
    {
        FOS_PICKFOLDERS     = 0x00000020,
        FOS_FORCEFILESYSTEM = 0x00000040,
        FOS_PATHMUSTEXIST   = 0x00000800,
    }

    private enum SIGDN : uint
    {
        SIGDN_FILESYSPATH = 0x80058000,
    }

    [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItem
    {
        void BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv);
        void GetParent(out IShellItem ppsi);
        void GetDisplayName(SIGDN sigdnName, [MarshalAs(UnmanagedType.LPWStr)] out string ppszName);
        void GetAttributes(uint sfgaoMask, out uint psfgaoAttribs);
        void Compare(IShellItem psi, uint hint, out int piOrder);
    }

    // All vtable methods of IModalWindow + IFileDialog + IFileOpenDialog, in order.
    [ComImport, Guid("D57C7288-D4AD-4768-BE02-9D969532D960"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFileOpenDialog
    {
        // IModalWindow
        [PreserveSig] int Show(IntPtr hwnd);
        // IFileDialog
        void SetFileTypes(uint cFileTypes, IntPtr rgFilterSpec);
        void SetFileTypeIndex(uint iFileType);
        void GetFileTypeIndex(out uint piFileType);
        void Advise(IntPtr pfde, out uint pdwCookie);
        void Unadvise(uint dwCookie);
        void SetOptions(FOS fos);
        void GetOptions(out FOS pfos);
        void SetDefaultFolder(IShellItem psi);
        void SetFolder(IShellItem psi);
        void GetFolder(out IShellItem ppsi);
        void GetCurrentSelection(out IShellItem ppsi);
        void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string pszName);
        void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string pszName);
        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string pszTitle);
        void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string pszText);
        void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string pszLabel);
        void GetResult(out IShellItem ppsi);
        void AddPlace(IShellItem psi, int fdap);
        void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string pszDefaultExtension);
        void Close([MarshalAs(UnmanagedType.Error)] int hr);
        void SetClientGuid(ref Guid guid);
        void ClearClientData();
        void SetFilter(IntPtr pFilter);
        // IFileOpenDialog
        void GetResults(out IntPtr ppenum);
        void GetSelectedItems(out IntPtr ppsai);
    }

    [ComImport, Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7"), ClassInterface(ClassInterfaceType.None)]
    private class FileOpenDialogCoClass { }
}
