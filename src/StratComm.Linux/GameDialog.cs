using Avalonia.Controls;
using Avalonia.Platform.Storage;
using StratComm.Core;

namespace StratComm.App;

/// <summary>Picks the game a profile is for, from the programs now running or from a file.</summary>
internal sealed class GameDialog : Window
{
    private sealed record Item(string Title, string Path)
    {
        public override string ToString() => $"{Title}  ({System.IO.Path.GetFileName(Path)})";
    }

    /// <summary>Full path of the game, or null for none.</summary>
    public string? Game { get; private set; }

    public GameDialog(XWindows windows, string? current)
    {
        Title = "Choose a game";
        Dialogs.Setup(this);

        var programs = windows.List()
            .Where(w => w.Program != Environment.ProcessPath)
            .Select(w => new Item(w.Title, w.Program))
            .DistinctBy(i => i.Path)
            .OrderBy(i => i.Title, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        var list = new ListBox { ItemsSource = programs, Width = 520, Height = 240 };
        list.SelectedItem = programs.Find(p => p.Path.Equals(current, StringComparison.OrdinalIgnoreCase));

        var use = new Button { Content = "Use selected", IsDefault = true, IsEnabled = list.SelectedItem is not null };
        use.Click += (_, _) => Choose();
        list.DoubleTapped += (_, _) => Choose();
        list.SelectionChanged += (_, _) => use.IsEnabled = list.SelectedItem is not null;
        var browse = new Button { Content = "Browse..." };
        browse.Click += async (_, _) => await Browse(current);
        var none = new Button { Content = "No game" };
        none.Click += (_, _) => Close(true);
        var cancel = new Button { Content = "Cancel", IsCancel = true };
        cancel.Click += (_, _) => Close(false);

        Content = Dialogs.Page(new StackPanel
        {
            Spacing = 8,
            Children =
            {
                new TextBlock { Text = "Start the game and pick it here, or browse for its program file." },
                list,
                new TextBlock { Text = "Windows that use Wayland directly are not listed, and cannot be followed.", Classes = { "note" } },
            },
        }, use, browse, none, cancel);

        void Choose()
        {
            if (list.SelectedItem is Item item) Finish(item.Path);
        }
    }

    private void Finish(string path)
    {
        Game = path;
        Close(true);
    }

    private async Task Browse(string? current)
    {
        var folder = Path.GetDirectoryName(current) is { Length: > 0 } parent ? await StorageProvider.TryGetFolderFromPathAsync(parent) : null;
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Choose a game", SuggestedStartLocation = folder });
        if (files.FirstOrDefault()?.TryGetLocalPath() is { } path) Finish(LinuxGames.RealPath(path));
    }
}
