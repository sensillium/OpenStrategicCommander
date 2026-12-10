using System.Windows;
using System.Windows.Controls;
using System.Windows.Shapes;

namespace StratComm.App;

/// <summary>One button or direction: what it is, what it does, and a light showing whether it has a key.</summary>
internal sealed class KeyTile : Button
{
    private readonly TextBlock _action = new() { FontSize = 13, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly Ellipse _light = new() { Width = 7, Height = 7, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top };
    private readonly string _name;
    private bool _pressed;

    public event Action? SetKey, Rename, Clear;

    public KeyTile(string name, bool canRename, double height)
    {
        // Without this, WPF looks for a theme style for KeyTile and finds none.
        SetResourceReference(StyleProperty, typeof(Button));
        _name = name;
        var title = new TextBlock { Text = name, FontSize = 11 };
        title.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        _light.SetResourceReference(Shape.FillProperty, "AccentFillColorDefaultBrush");

        var content = new Grid();
        content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        content.RowDefinitions.Add(new RowDefinition());
        Grid.SetRow(_action, 1);
        content.Children.Add(title);
        content.Children.Add(_light);
        content.Children.Add(_action);
        Content = content;

        Height = height;
        Margin = new Thickness(2);
        Padding = new Thickness(8, 4, 8, 4);
        HorizontalAlignment = HorizontalAlignment.Stretch;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;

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
        _light.Visibility = action is null ? Visibility.Hidden : Visibility.Visible;
        _action.Text = action ?? otherwise;
        _action.SetResourceReference(TextBlock.ForegroundProperty, action is null ? "TextFillColorTertiaryBrush" : "TextFillColorPrimaryBrush");
        ToolTip = detail ?? action ?? otherwise;
        System.Windows.Automation.AutomationProperties.SetName(this, $"{_name}: {_action.Text}");
    }

    public bool IsDown
    {
        set
        {
            if (_pressed == value) return;
            _pressed = value;
            if (value)
            {
                SetResourceReference(BorderBrushProperty, "AccentFillColorDefaultBrush");
                BorderThickness = new Thickness(2);
            }
            else
            {
                ClearValue(BorderBrushProperty);
                ClearValue(BorderThicknessProperty);
            }
        }
    }
}
