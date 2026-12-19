using System.Drawing;
using Forms = System.Windows.Forms;

namespace Walpicon;

internal sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private readonly Forms.ContextMenuStrip _menu = new();
    private readonly Forms.ToolStripItem _save, _restore;
    private readonly Forms.ToolStripMenuItem _profiles = new("Переключить раскладку");
    private readonly Forms.ToolStripMenuItem _wallpaper = new("Чистые обои");
    private readonly Forms.ToolStripMenuItem _auto = new("Автоподстановка под экран");
    private readonly Icon _logo;

    public TrayIcon(Action show, Action save, Action restore, Action toggle, Action toggleAuto, Action exit)
    {
        using var stream = System.Windows.Application.GetResourceStream(new Uri("Assets/Walpicon.ico", UriKind.Relative)).Stream;
        _logo = new(stream, 32, 32);
        _menu.Items.Add("Открыть Walpicon", null, (_, _) => show());
        _wallpaper.Click += (_, _) => toggle();
        _menu.Items.Add(_wallpaper);
        _auto.Click += (_, _) => toggleAuto();
        _menu.Items.Add(_auto);
        _menu.Items.Add(new Forms.ToolStripSeparator());
        _save = _menu.Items.Add("Сохранить вручную", null, (_, _) => save());
        _restore = _menu.Items.Add("Восстановить", null, (_, _) => restore());
        _menu.Items.Add(_profiles);
        _menu.Items.Add(new Forms.ToolStripSeparator());
        _menu.Items.Add("Выход", null, (_, _) => exit());
        _icon = new() { Text = "Walpicon", Icon = _logo, ContextMenuStrip = _menu, Visible = true };
        _icon.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) show(); };
    }

    public void SetAuto(bool enabled) => _auto.Checked = enabled;

    public void Recreate()
    {
        _icon.Visible = false;
        _icon.Visible = true;
    }

    public void SetWallpaper(bool hidden, bool hotKey)
    {
        _wallpaper.Text = hidden ? "Показать значки" : "Чистые обои";
        _wallpaper.Checked = hidden;
        _wallpaper.ShortcutKeyDisplayString = hotKey ? "Ctrl+Alt+H" : "";
    }

    public void SetProfiles(ProfileRow[] rows, Action<ProfileRow> apply)
    {
        while (_profiles.DropDownItems.Count > 0)
        {
            var old = _profiles.DropDownItems[0];
            _profiles.DropDownItems.RemoveAt(0);
            old.Dispose();
        }
        foreach (var row in rows)
        {
            var item = new Forms.ToolStripMenuItem(row.Title) { Checked = row.Applied, ToolTipText = row.Details };
            item.Click += (_, _) => apply(row);
            _profiles.DropDownItems.Add(item);
        }
    }

    public void Update(bool save, bool restore)
    {
        _save.Enabled = save;
        _restore.Enabled = restore;
        _profiles.Enabled = save && _profiles.DropDownItems.Count > 0;
    }

    public void Notify(string message, bool error) =>
        _icon.ShowBalloonTip(3000, "Walpicon", message, error ? Forms.ToolTipIcon.Warning : Forms.ToolTipIcon.Info);

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
        _logo.Dispose();
    }
}
