using Forms = System.Windows.Forms;

namespace Drift;

/// <summary>
/// The notification-area icon, shown while the window is hidden. WPF has no tray icon of
/// its own, so this wraps WinForms' <see cref="Forms.NotifyIcon"/>.
/// </summary>
internal sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _icon = new();
    private readonly Forms.ContextMenuStrip _menu = new();
    private readonly Forms.ToolStripMenuItem _cancel = new("Cancel timer") { Enabled = false };

    public TrayIcon(string idleText, Action open, Action cancel, Action exit)
    {
        var openItem = new Forms.ToolStripMenuItem("Open");
        openItem.Click += (_, _) => open();
        _cancel.Click += (_, _) => cancel();
        var exitItem = new Forms.ToolStripMenuItem("Exit");
        exitItem.Click += (_, _) => exit();
        _menu.Items.AddRange(openItem, _cancel, new Forms.ToolStripSeparator(), exitItem);

        using (var stream = typeof(TrayIcon).Assembly.GetManifestResourceStream("Drift.drift.ico")
            ?? throw new InvalidOperationException("Embedded icon is missing."))
        {
            _icon.Icon = new System.Drawing.Icon(stream, Forms.SystemInformation.SmallIconSize);
        }
        _icon.ContextMenuStrip = _menu;
        _icon.Text = idleText;
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left) open();
        };
    }

    public bool Visible
    {
        get => _icon.Visible;
        set => _icon.Visible = value;
    }

    /// <summary>Hover text, e.g. "Sleep in 23 min". Windows caps it at 127 characters.</summary>
    public string Text
    {
        set => _icon.Text = value;
    }

    public bool CanCancel
    {
        set => _cancel.Enabled = value;
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
    }
}
