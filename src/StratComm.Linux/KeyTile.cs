using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;

namespace StratComm.App;

/// <summary>One button or direction: what it is, what it does, and a light showing whether it has a key.</summary>
internal sealed class KeyTile : Button
{
    private readonly TextBlock _action = new() { Classes = { "action" } };
    private readonly string _name;

    public event Action? SetKey, Rename, Clear;

    protected override Type StyleKeyOverride => typeof(Button);

    public KeyTile(string name, bool canRename, double height)
    {
        _name = name;
        Classes.Add("tile");
        Height = height;
        Grid.SetRow(_action, 1);
        Content = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*"),
            Children =
            {
                new TextBlock { Text = name, Classes = { "name" } },
                new Ellipse { Classes = { "light" }, Width = 7, Height = 7, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top },
                _action,
            },
        };

        Click += (_, _) => SetKey?.Invoke();
        var menu = new ContextMenu();
        menu.Items.Add(Item("Set key...", () => SetKey?.Invoke()));
        if (canRename) menu.Items.Add(Item("Name...", () => Rename?.Invoke()));
        menu.Items.Add(Item("Clear", () => Clear?.Invoke()));
        ContextMenu = menu;

        static MenuItem Item(string text, Action action)
        {
            var item = new MenuItem { Header = text };
            item.Click += (_, _) => action();
            return item;
        }
    }

    /// <summary>Shows a key, or what happens without one.</summary>
    public void Show(string? action, string otherwise, string? detail = null)
    {
        Classes.Set("assigned", action is not null);
        _action.Text = action ?? otherwise;
        ToolTip.SetTip(this, detail ?? action ?? otherwise);
        AutomationProperties.SetName(this, $"{_name}: {_action.Text}");
    }

    public bool IsDown
    {
        set => Classes.Set("down", value);
    }
}
