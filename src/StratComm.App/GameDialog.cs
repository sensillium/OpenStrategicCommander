using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using StratComm.Core;
using IOPath = System.IO.Path;

namespace StratComm.App;

/// <summary>Picks the game a profile is for, from the programs now running or from a file.</summary>
internal sealed class GameDialog : Window
{
    private sealed record Item(string Title, string Path)
    {
        public override string ToString() => $"{Title}  ({IOPath.GetFileName(Path)})";
    }

    /// <summary>Full path of the game, or null for none.</summary>
    public string? Game { get; private set; }

    public GameDialog(Window owner, string? current)
    {
        Owner = owner;
        Title = "Choose a game";
        Dialogs.Setup(this);

        var programs = Running();
        var list = new ListBox { ItemsSource = programs, Width = 480, Height = 240, Margin = new Thickness(0, 8, 0, 0) };
        list.SelectedItem = programs.Find(p => p.Path.Equals(current, StringComparison.OrdinalIgnoreCase));
        list.MouseDoubleClick += (_, _) => Choose();

        var use = new Button { Content = "Use selected", IsDefault = true, IsEnabled = list.SelectedItem is not null };
        use.Click += (_, _) => Choose();
        list.SelectionChanged += (_, _) => use.IsEnabled = list.SelectedItem is not null;
        var browse = new Button { Content = "Browse...", Margin = new Thickness(8, 0, 0, 0) };
        browse.Click += (_, _) => Browse(current);
        var none = new Button { Content = "No game", Margin = new Thickness(8, 0, 0, 0) };
        none.Click += (_, _) => DialogResult = true;
        var cancel = new Button { Content = "Cancel", IsCancel = true, Margin = new Thickness(8, 0, 0, 0) };

        var body = new StackPanel();
        body.Children.Add(new TextBlock { Text = "Start the game and pick it here, or browse for its .exe file." });
        body.Children.Add(list);
        Content = Dialogs.Page(body, use, browse, none, cancel);

        void Choose()
        {
            if (list.SelectedItem is Item item) Finish(item.Path);
        }
    }

    private void Finish(string path)
    {
        Game = path;
        DialogResult = true;
    }

    private void Browse(string? current)
    {
        var dialog = new OpenFileDialog { Filter = "Programs (*.exe)|*.exe" };
        if (current is not null && System.IO.File.Exists(current)) dialog.InitialDirectory = IOPath.GetDirectoryName(current);
        if (dialog.ShowDialog(this) == true) Finish(dialog.FileName);
    }

    private static List<Item> Running()
    {
        var items = new List<Item>();
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                if (process.Id == Environment.ProcessId || process.MainWindowHandle == IntPtr.Zero || process.MainWindowTitle.Length == 0) continue;
                if (Games.PathOf(process.MainWindowHandle) is { } path) items.Add(new Item(process.MainWindowTitle, path));
            }
        }
        return items.DistinctBy(i => i.Path, StringComparer.OrdinalIgnoreCase).OrderBy(i => i.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
    }
}
