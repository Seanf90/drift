using System.ComponentModel;

namespace Drift;

internal sealed class MainForm : Form
{
    private static readonly int[] PresetMinutes = [15, 30, 60, 90];

    private const int WM_POWERBROADCAST = 0x0218;
    private const int PBT_APMSUSPEND = 0x0004;
    private const int PBT_APMRESUMESUSPEND = 0x0007;
    private const int PBT_APMRESUMEAUTOMATIC = 0x0012;

    private readonly Countdown _countdown;
    private readonly IPowerController _power;
    private readonly bool _dryRun;
    private readonly string _idleTitle;

    private readonly RadioButton _sleepRadio = new() { Text = "Sleep", AutoSize = true, Checked = true };
    private readonly RadioButton _hibernateRadio = new() { Text = "Hibernate", AutoSize = true };
    private readonly RadioButton _shutdownRadio = new() { Text = "Shut down", AutoSize = true };
    private readonly CheckBox _forceCheck = new() { Text = "Force close apps", AutoSize = true, Checked = true };
    private readonly List<Button> _presetButtons = [];
    private readonly TextBox _minutesBox = new() { Width = 60, MaxLength = 4 };
    private readonly Button _startButton = new() { Text = "Start", AutoSize = true };
    private readonly Label _statusLabel = new() { AutoSize = true, Text = "Ready" };
    private readonly Button _cancelButton = new() { Text = "Cancel", AutoSize = true, Enabled = false };

    private readonly System.Windows.Forms.Timer _ticker = new() { Interval = 250 };
    private readonly NotifyIcon _tray = new();
    private readonly ContextMenuStrip _trayMenu = new();
    private readonly ToolStripMenuItem _trayCancel = new("Cancel timer") { Enabled = false };

    private bool _executing;

    public MainForm(Countdown countdown, IPowerController power, bool dryRun)
    {
        _countdown = countdown;
        _power = power;
        _dryRun = dryRun;
        _idleTitle = dryRun ? "Drift (dry run)" : "Drift";

        Text = _idleTitle;
        Font = SystemFonts.MessageBoxFont ?? Font;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        StartPosition = FormStartPosition.CenterScreen;
        Padding = new Padding(12);

        using (var stream = OpenIconStream())
            Icon = new Icon(stream);
        using (var stream = OpenIconStream())
            _tray.Icon = new Icon(stream, SystemInformation.SmallIconSize);

        BuildLayout();
        BuildTray();

        _shutdownRadio.CheckedChanged += (_, _) => _forceCheck.Enabled = _shutdownRadio.Checked && !_countdown.IsRunning;
        _forceCheck.Enabled = false;
        _startButton.Click += (_, _) => StartFromMinutesBox();
        _cancelButton.Click += (_, _) => _countdown.Cancel();
        AcceptButton = _startButton;

        _ticker.Tick += (_, _) => OnTick();
        _countdown.Fired += OnFired;
        _countdown.Cancelled += OnCancelled;
    }

    private static Stream OpenIconStream() =>
        typeof(MainForm).Assembly.GetManifestResourceStream("Drift.drift.ico")
        ?? throw new InvalidOperationException("Embedded icon is missing.");

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            Dock = DockStyle.Fill,
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var actions = Flow(_sleepRadio, _hibernateRadio, _shutdownRadio);

        foreach (var minutes in PresetMinutes)
        {
            var button = new Button { Text = $"{minutes} min", AutoSize = true };
            button.Click += (_, _) => StartCountdown(minutes);
            _presetButtons.Add(button);
        }
        var presets = Flow([.. _presetButtons]);

        var minutesLabel = new Label { Text = "minutes", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 6, 0) };
        var custom = Flow(_minutesBox, minutesLabel, _startButton);

        _statusLabel.Font = new Font(Font.FontFamily, Font.Size * 2f, FontStyle.Regular);
        _statusLabel.Anchor = AnchorStyles.Left;
        _cancelButton.Anchor = AnchorStyles.Left;
        var status = Flow(_statusLabel, _cancelButton);

        AddRow(root, "Action", actions);
        AddRow(root, "", Flow(_forceCheck));
        AddRow(root, "Turn off in", presets);
        AddRow(root, "", custom);
        AddRow(root, "", status);

        Controls.Add(root);
    }

    private static FlowLayoutPanel Flow(params Control[] controls)
    {
        var panel = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            Margin = new Padding(0, 2, 0, 2),
        };
        panel.Controls.AddRange(controls);
        return panel;
    }

    private static void AddRow(TableLayoutPanel table, string label, Control content)
    {
        var row = table.RowCount++;
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        table.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 12, 0) }, 0, row);
        table.Controls.Add(content, 1, row);
    }

    private void BuildTray()
    {
        var open = new ToolStripMenuItem("Open");
        open.Click += (_, _) => RestoreFromTray();
        _trayCancel.Click += (_, _) => _countdown.Cancel();
        var exit = new ToolStripMenuItem("Exit");
        exit.Click += (_, _) => Close();
        _trayMenu.Items.AddRange(open, _trayCancel, new ToolStripSeparator(), exit);

        _tray.ContextMenuStrip = _trayMenu;
        _tray.Text = _idleTitle;
        _tray.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) RestoreFromTray();
        };
    }

    private PowerAction SelectedAction =>
        _shutdownRadio.Checked ? PowerAction.Shutdown
        : _hibernateRadio.Checked ? PowerAction.Hibernate
        : PowerAction.Sleep;

    private void StartFromMinutesBox()
    {
        if (_countdown.IsRunning || _executing) return;

        if (!TimeText.TryParseMinutes(_minutesBox.Text, out var minutes))
        {
            ShowStatus($"Enter {TimeText.MinMinutes}–{TimeText.MaxMinutes} minutes");
            _minutesBox.Focus();
            _minutesBox.SelectAll();
            return;
        }
        StartCountdown(minutes);
    }

    private void StartCountdown(int minutes)
    {
        if (_countdown.IsRunning || _executing) return;

        _countdown.Start(SelectedAction, TimeSpan.FromMinutes(minutes));
        _ticker.Start();
        UpdateControls();
        OnTick();
    }

    private void OnTick()
    {
        _countdown.Tick();
        if (!_countdown.IsRunning) return;

        var remaining = _countdown.Remaining;
        ShowStatus($"{_countdown.Action.Label()} in {TimeText.Clock(remaining)}");
        _tray.Text = TimeText.Tooltip(_countdown.Action, remaining);
    }

    private void OnCancelled(object? sender, CancelReason reason)
    {
        _ticker.Stop();
        UpdateControls();
        ShowStatus(reason == CancelReason.SystemSuspended ? "Timer cancelled: the PC went to sleep" : "Ready");
    }

    private async void OnFired(object? sender, PowerAction action)
    {
        _ticker.Stop();
        _executing = true;
        UpdateControls();
        ShowStatus(action switch
        {
            PowerAction.Sleep => "Going to sleep…",
            PowerAction.Hibernate => "Hibernating…",
            _ => "Shutting down…",
        });

        var force = _forceCheck.Checked;
        try
        {
            if (_dryRun)
            {
                RestoreFromTray();
                MessageBox.Show(this, DryRun.Describe(action, force), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                ShowStatus("Ready");
                return;
            }

            // Off the UI thread: SetSuspendState only returns once the PC wakes up again,
            // and the window needs to keep answering Windows' power messages meanwhile.
            await Task.Run(() => _power.Execute(action, force));
            ShowStatus(action == PowerAction.Shutdown ? "Shutting down…" : "Ready");
        }
        catch (Win32Exception ex)
        {
            RestoreFromTray();
            ShowStatus($"{action.Label()} failed");
            MessageBox.Show(this, $"Windows refused to {action.Label().ToLowerInvariant()}:\n\n{ex.Message}",
                "Drift", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _executing = false;
            UpdateControls();
        }
    }

    private void UpdateControls()
    {
        var idle = !_countdown.IsRunning && !_executing;
        _sleepRadio.Enabled = _hibernateRadio.Enabled = _shutdownRadio.Enabled = idle;
        _forceCheck.Enabled = idle && _shutdownRadio.Checked;
        foreach (var button in _presetButtons) button.Enabled = idle;
        _minutesBox.Enabled = _startButton.Enabled = idle;
        _cancelButton.Enabled = _trayCancel.Enabled = _countdown.IsRunning;
        if (!_countdown.IsRunning) _tray.Text = _idleTitle;
        Text = _countdown.IsRunning ? $"{_idleTitle} – {_countdown.Action.Label()}" : _idleTitle;
    }

    private void ShowStatus(string text) => _statusLabel.Text = text;

    private void RestoreFromTray()
    {
        Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        _tray.Visible = false;
        Activate();
        BringToFront();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (WindowState == FormWindowState.Minimized && Visible)
        {
            _tray.Visible = true;
            Hide();
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == SingleInstance.ShowMessage)
        {
            RestoreFromTray();
            return;
        }

        if (m.Msg == WM_POWERBROADCAST)
        {
            var eventType = (int)m.WParam;
            if (eventType is PBT_APMSUSPEND or PBT_APMRESUMESUSPEND or PBT_APMRESUMEAUTOMATIC)
                _countdown.OnSystemSuspendOrResume();
        }

        base.WndProc(ref m);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        // Closing the window cancels the timer: the process simply ends.
        _ticker.Stop();
        _tray.Visible = false;
        base.OnFormClosed(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _ticker.Dispose();
            _tray.Dispose();
            _trayMenu.Dispose();
        }
        base.Dispose(disposing);
    }
}
