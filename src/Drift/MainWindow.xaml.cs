using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;

namespace Drift;

public partial class MainWindow : Window
{
    private const int WM_POWERBROADCAST = 0x0218;
    private const int PBT_APMSUSPEND = 0x0004;
    private const int PBT_APMRESUMESUSPEND = 0x0007;
    private const int PBT_APMRESUMEAUTOMATIC = 0x0012;

    private readonly Countdown _countdown;
    private readonly IPowerController _power;
    private readonly bool _dryRun;
    private readonly string _idleTitle;
    private readonly DispatcherTimer _ticker = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private readonly TrayIcon _tray;

    private bool _executing;
    private bool _minutesInvalid;

    public MainWindow(Countdown countdown, IPowerController power, bool dryRun)
    {
        _countdown = countdown;
        _power = power;
        _dryRun = dryRun;
        _idleTitle = dryRun ? "Drift (dry run)" : "Drift";

        InitializeComponent();
        Title = _idleTitle;
        ErrorText.Text = $"Enter {TimeText.MinMinutes}–{TimeText.MaxMinutes} minutes";
        UpdateCustomPill();

        _tray = new TrayIcon(_idleTitle, open: RestoreFromTray, cancel: () => _countdown.Cancel(), exit: Close);
        _ticker.Tick += (_, _) => OnTick();
        _countdown.Fired += OnFired;
        _countdown.Cancelled += OnCancelled;
    }

    private PowerAction SelectedAction =>
        ShutdownRadio.IsChecked == true ? PowerAction.Shutdown
        : HibernateRadio.IsChecked == true ? PowerAction.Hibernate
        : PowerAction.Sleep;

    // ---- Idle view ----

    private void OnActionChanged(object sender, RoutedEventArgs e)
    {
        // "Force close apps" only means something for Shut down, so only show it then.
        if (ForceCheck is not null)
            ForceCheck.Visibility = ShutdownRadio.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnPresetClick(object sender, RoutedEventArgs e) =>
        StartCountdown(int.Parse((string)((Button)sender).Tag, System.Globalization.CultureInfo.InvariantCulture));

    private void OnGoClick(object sender, RoutedEventArgs e) => StartFromMinutesBox();

    private void OnMinutesKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        StartFromMinutesBox();
    }

    private void OnMinutesChanged(object sender, TextChangedEventArgs e)
    {
        _minutesInvalid = false;
        UpdateCustomPill();
    }

    private void OnMinutesFocusChanged(object sender, DependencyPropertyChangedEventArgs e) => UpdateCustomPill();

    private void OnCustomPillMouseDown(object sender, MouseButtonEventArgs e)
    {
        // Clicks on the pill's padding or the "min" label still put the caret in the box.
        if (MinutesBox.IsKeyboardFocusWithin) return;
        MinutesBox.Focus();
        MinutesBox.CaretIndex = MinutesBox.Text.Length;
        e.Handled = true;
    }

    private void OnDismissNotice(object sender, RoutedEventArgs e) => NoticeBar.Visibility = Visibility.Collapsed;

    private void UpdateCustomPill()
    {
        var hasText = MinutesBox.Text.Trim().Length > 0;
        MinutesPlaceholder.Visibility = MinutesBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        GoButton.Visibility = hasText ? Visibility.Visible : Visibility.Collapsed;
        ErrorText.Visibility = _minutesInvalid ? Visibility.Visible : Visibility.Collapsed;

        var border = _minutesInvalid ? "SystemFillColorCriticalBrush"
            : MinutesBox.IsKeyboardFocusWithin ? "AccentFillColorDefaultBrush"
            : "ControlStrokeColorDefaultBrush";
        CustomPill.SetResourceReference(Border.BorderBrushProperty, border);
    }

    private void StartFromMinutesBox()
    {
        if (_countdown.IsRunning || _executing) return;

        if (!TimeText.TryParseMinutes(MinutesBox.Text, out var minutes))
        {
            _minutesInvalid = true;
            UpdateCustomPill();
            MinutesBox.Focus();
            MinutesBox.SelectAll();
            return;
        }
        StartCountdown(minutes);
    }

    private void StartCountdown(int minutes)
    {
        if (_countdown.IsRunning || _executing) return;

        NoticeBar.Visibility = Visibility.Collapsed;
        _minutesInvalid = false;
        UpdateCustomPill();

        _countdown.Start(SelectedAction, TimeSpan.FromMinutes(minutes));
        _ticker.Start();
        UpdateControls();
        OnTick();
        FocusWhenShown(CancelButton);
    }

    // ---- Running ----

    private void OnCancelClick(object sender, RoutedEventArgs e) => _countdown.Cancel();

    private void OnTick()
    {
        _countdown.Tick();
        if (!_countdown.IsRunning) return;

        var remaining = _countdown.Remaining;
        StatusText.Text = $"{_countdown.Action.Label()} in {TimeText.Clock(remaining)}";
        _tray.Text = TimeText.Tooltip(_countdown.Action, remaining);
    }

    private void OnCancelled(object? sender, CancelReason reason)
    {
        _ticker.Stop();
        if (reason == CancelReason.SystemSuspended)
            NoticeBar.Visibility = Visibility.Visible;
        UpdateControls();
        FocusWhenShown(SelectedRadio);
    }

    private async void OnFired(object? sender, PowerAction action)
    {
        _ticker.Stop();
        _executing = true;
        StatusText.Text = action switch
        {
            PowerAction.Sleep => "Going to sleep…",
            PowerAction.Hibernate => "Hibernating…",
            _ => "Shutting down…",
        };
        UpdateControls();

        var force = ForceCheck.IsChecked == true;
        try
        {
            if (_dryRun)
            {
                RestoreFromTray();
                MessageBox.Show(this, DryRun.Describe(action, force), Title, MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // Off the UI thread: SetSuspendState only returns once the PC wakes up again,
            // and the window needs to keep answering Windows' power messages meanwhile.
            await Task.Run(() => _power.Execute(action, force));
        }
        catch (Win32Exception ex)
        {
            RestoreFromTray();
            MessageBox.Show(this, $"Windows refused to {action.Label().ToLowerInvariant()}:\n\n{ex.Message}",
                "Drift", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _executing = false;
            UpdateControls();
        }
    }

    // ---- Shared ----

    private RadioButton SelectedRadio =>
        ShutdownRadio.IsChecked == true ? ShutdownRadio
        : HibernateRadio.IsChecked == true ? HibernateRadio
        : SleepRadio;

    private void UpdateControls()
    {
        var busy = _countdown.IsRunning || _executing;
        IdlePanel.Visibility = busy ? Visibility.Collapsed : Visibility.Visible;
        RunningPanel.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        CancelButton.IsEnabled = _countdown.IsRunning;
        _tray.CanCancel = _countdown.IsRunning;
        if (!_countdown.IsRunning) _tray.Text = _idleTitle;
        Title = _countdown.IsRunning ? $"{_idleTitle} – {_countdown.Action.Label()}" : _idleTitle;
    }

    /// <summary>Focuses a control that was only just made visible, once layout has caught up.</summary>
    private void FocusWhenShown(UIElement element) =>
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => element.Focus());

    private void RestoreFromTray()
    {
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        _tray.Visible = false;
        Activate();
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        // Minimizing always tucks Drift into the tray.
        if (WindowState == WindowState.Minimized && IsVisible)
        {
            _tray.Visible = true;
            Hide();
        }
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(WndProc);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == SingleInstance.ShowMessage)
        {
            RestoreFromTray();
            handled = true;
        }
        else if (msg == WM_POWERBROADCAST)
        {
            var eventType = (int)wParam;
            if (eventType is PBT_APMSUSPEND or PBT_APMRESUMESUSPEND or PBT_APMRESUMEAUTOMATIC)
                _countdown.OnSystemSuspendOrResume();
        }
        return IntPtr.Zero;
    }

    protected override void OnClosed(EventArgs e)
    {
        // Closing the window cancels the timer: the process simply ends.
        _ticker.Stop();
        _tray.Dispose();
        base.OnClosed(e);
    }
}
