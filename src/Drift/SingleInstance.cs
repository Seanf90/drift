using System.Runtime.InteropServices;

namespace Drift;

/// <summary>
/// Lets a second launch of Drift bring the first one's window forward, using a
/// registered window message broadcast to all top-level windows.
/// </summary>
internal static class SingleInstance
{
    private static readonly IntPtr HWND_BROADCAST = new(0xFFFF);
    private const int ASFW_ANY = -1;

    public static readonly int ShowMessage = RegisterWindowMessage("Drift.ShowWindow.7c1f3e52");

    public static void SignalExistingInstance()
    {
        // We were just launched, so we own the foreground; let the other copy take it.
        AllowSetForegroundWindow(ASFW_ANY);
        PostMessage(HWND_BROADCAST, ShowMessage, IntPtr.Zero, IntPtr.Zero);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "RegisterWindowMessageW")]
    private static extern int RegisterWindowMessage(string message);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AllowSetForegroundWindow(int processId);
}
