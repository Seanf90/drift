using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Drift;

public interface IPowerController
{
    /// <summary>Performs the action. Throws <see cref="Win32Exception"/> if Windows refuses.</summary>
    void Execute(PowerAction action, bool forceCloseApps);
}

/// <summary>Used with --dry-run: describes what would have happened instead of doing it.</summary>
public static class DryRun
{
    public static string Describe(PowerAction action, bool forceCloseApps)
    {
        var what = action switch
        {
            PowerAction.Sleep => "put the PC to sleep",
            PowerAction.Hibernate => "hibernated the PC",
            PowerAction.Shutdown => forceCloseApps
                ? "shut down the PC, force-closing apps"
                : "shut down the PC (apps allowed to block it)",
            _ => action.ToString(),
        };
        return $"Dry run: Drift would have {what} now.";
    }
}

public sealed class WindowsPowerController : IPowerController
{
    public void Execute(PowerAction action, bool forceCloseApps)
    {
        // Sleep, hibernate and shutdown all need SeShutdownPrivilege enabled on our token.
        // Ordinary users hold it, but it is disabled until a process turns it on.
        Native.EnableShutdownPrivilege();

        switch (action)
        {
            case PowerAction.Sleep:
                // Calling SetSuspendState directly with hibernate = false really sleeps, even
                // with hibernation enabled. (The well-known "rundll32 powrprof.dll,SetSuspendState"
                // trick hibernates in that case, because rundll32 passes garbage arguments.)
                Native.Suspend(hibernate: false);
                break;
            case PowerAction.Hibernate:
                Native.Suspend(hibernate: true);
                break;
            case PowerAction.Shutdown:
                Native.Shutdown(forceCloseApps);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(action), action, null);
        }
    }

    private static class Native
    {
        private const uint TOKEN_ADJUST_PRIVILEGES = 0x0020;
        private const uint TOKEN_QUERY = 0x0008;
        private const uint SE_PRIVILEGE_ENABLED = 0x0002;
        private const string SE_SHUTDOWN_NAME = "SeShutdownPrivilege";

        private const uint EWX_POWEROFF = 0x00000008;
        private const uint EWX_FORCE = 0x00000004;

        // SHTDN_REASON_MAJOR_OTHER | SHTDN_REASON_MINOR_OTHER | SHTDN_REASON_FLAG_PLANNED
        private const uint SHTDN_REASON_PLANNED_OTHER = 0x00000000 | 0x00000000 | 0x80000000;

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        private struct TokenPrivileges
        {
            public uint PrivilegeCount;
            public long Luid;
            public uint Attributes;
        }

        [DllImport("advapi32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool OpenProcessToken(IntPtr processHandle, uint desiredAccess, out IntPtr tokenHandle);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "LookupPrivilegeValueW")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool LookupPrivilegeValue(string? systemName, string name, out long luid);

        [DllImport("advapi32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool AdjustTokenPrivileges(IntPtr tokenHandle, [MarshalAs(UnmanagedType.Bool)] bool disableAll,
            ref TokenPrivileges newState, uint bufferLength, IntPtr previousState, IntPtr returnLength);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr handle);

        [DllImport("powrprof.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.U1)]
        private static extern bool SetSuspendState([MarshalAs(UnmanagedType.U1)] bool hibernate,
            [MarshalAs(UnmanagedType.U1)] bool forceCritical, [MarshalAs(UnmanagedType.U1)] bool disableWakeEvent);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ExitWindowsEx(uint flags, uint reason);

        public static void EnableShutdownPrivilege()
        {
            if (!OpenProcessToken(GetCurrentProcess(), TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY, out var token))
                throw new Win32Exception();
            try
            {
                if (!LookupPrivilegeValue(null, SE_SHUTDOWN_NAME, out var luid))
                    throw new Win32Exception();

                var privileges = new TokenPrivileges { PrivilegeCount = 1, Luid = luid, Attributes = SE_PRIVILEGE_ENABLED };
                if (!AdjustTokenPrivileges(token, false, ref privileges, 0, IntPtr.Zero, IntPtr.Zero))
                    throw new Win32Exception();

                // AdjustTokenPrivileges "succeeds" even when the privilege isn't held.
                var error = Marshal.GetLastPInvokeError();
                if (error != 0)
                    throw new Win32Exception(error);
            }
            finally
            {
                CloseHandle(token);
            }
        }

        public static void Suspend(bool hibernate)
        {
            // Blocks until the PC wakes up again (or returns false straight away on failure).
            if (!SetSuspendState(hibernate, false, false))
                throw new Win32Exception();
        }

        public static void Shutdown(bool force)
        {
            var flags = EWX_POWEROFF | (force ? EWX_FORCE : 0);
            if (!ExitWindowsEx(flags, SHTDN_REASON_PLANNED_OTHER))
                throw new Win32Exception();
        }
    }
}
