using System.Windows;
using System.Windows.Resources;
using Forms = System.Windows.Forms;

namespace StratComm.App;

/// <summary>The icon in the notification area. It shows the profile in use and opens or exits the app.</summary>
internal sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _icon;

    public TrayIcon(MainWindow window)
    {
        StreamResourceInfo image = Application.GetResourceStream(new Uri("/StratComm;component/StratComm.ico", UriKind.Relative));
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Open", null, (_, _) => window.BringForward());
        menu.Items.Add("Exit", null, (_, _) => window.Exit());
        using (image.Stream)
        {
            _icon = new Forms.NotifyIcon
            {
                Icon = new System.Drawing.Icon(image.Stream, Forms.SystemInformation.SmallIconSize),
                ContextMenuStrip = menu,
                Visible = true,
            };
        }
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left) window.BringForward();
        };
        _icon.BalloonTipClicked += (_, _) => window.BringForward();

        ShowProfile(window.ProfileName);
        window.ProfileChanged += ShowProfile;
        window.HiddenFirstTime += () =>
            _icon.ShowBalloonTip(5000, "Strategic Commander is still running", "Click the icon to open it, or right-click it to exit.", Forms.ToolTipIcon.Info);
    }

    private void ShowProfile(string name)
    {
        var text = $"Strategic Commander: {name}";
        _icon.Text = text.Length > 63 ? text[..63] : text; // the length every version of Windows accepts
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.ContextMenuStrip?.Dispose();
        _icon.Dispose();
    }
}
