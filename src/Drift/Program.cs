using System.Windows;

namespace Drift;

internal static class Program
{
    // "Local\" = one Drift per signed-in user session.
    private const string MutexName = @"Local\Drift-7c1f3e52-5d0b-4a8e-9a43-2f6b1c0d9e11";

    [STAThread]
    private static void Main(string[] args)
    {
        using var mutex = new Mutex(initiallyOwned: true, MutexName, out var createdNew);
        if (!createdNew)
        {
            // Already running: ask that copy to show its window, then quit.
            SingleInstance.SignalExistingInstance();
            return;
        }

        var dryRun = args.Any(a => string.Equals(a, "--dry-run", StringComparison.OrdinalIgnoreCase));

        // The tray icon and its menu are WinForms; let the menu follow the Windows theme too.
        System.Windows.Forms.Application.EnableVisualStyles();
#pragma warning disable WFO5001 // Dark mode is still marked experimental in WinForms.
        System.Windows.Forms.Application.SetColorMode(System.Windows.Forms.SystemColorMode.System);
#pragma warning restore WFO5001

        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
#pragma warning disable WPF0001 // The Fluent theme is still marked experimental in WPF.
        app.ThemeMode = ThemeMode.System;
#pragma warning restore WPF0001

        app.Run(new MainWindow(new Countdown(TimeProvider.System), new WindowsPowerController(), dryRun));
    }
}
