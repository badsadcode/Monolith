using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace Monolith.App;

/// <summary>F1: every shortcut on one page, grouped. Esc closes it.</summary>
public sealed class ShortcutsWindow : Window
{
    public ShortcutsWindow(bool selectWithRight)
    {
        string sel = selectWithRight ? "Right-click" : "Click";
        string selDrag = selectWithRight ? "Right-drag" : "Drag";

        (string Group, (string What, string Keys)[] Rows)[] groups =
        [
            ("Select", [
                ("Select / add or remove", $"{sel} / Shift+{sel.ToLowerInvariant()}"),
                ("Box select (add / take away)", $"{selDrag} (Shift / Ctrl)"),
                ("All / none / invert", "A / Alt+A / Ctrl+I"),
                ("Hide selected / show all / hide others", "H / Alt+H / Shift+H"),
            ]),
            ("Move", [
                ("Move", "G"),
                ("Hold to an axis / to a plane", "X, Y, Z / Shift+X, Y, Z"),
                ("Pick the axis with the mouse", "Hold the middle button and move towards it (middle click: free)"),
                ("Exact distance", "Type the number (− flips the sign, Backspace corrects)"),
                ("Steps of 0.1 m", "Hold Ctrl"),
                ("Done / cancel", "Left click or Enter / right click or Esc"),
                ("Move with arrows", "Move tool, then drag an arrow or the centre"),
                ("Back to the origin", "Alt+G"),
            ]),
            ("Objects", [
                ("Add", "Shift+A"),
                ("Duplicate (and move)", "Shift+D"),
                ("Delete", "X or Delete"),
                ("Rename", "F2"),
                ("Undo / redo", "Ctrl+Z / Ctrl+Shift+Z or Ctrl+Y"),
            ]),
            ("View", [
                ("Orbit / pan / zoom", "Middle drag (or Alt+left drag) / Shift+middle drag / wheel"),
                ("Frame selected / everything", "Numpad . / Home"),
                ("Front / right / top (Ctrl: opposite side)", "Numpad 1 / 3 / 7"),
                ("Perspective / orthographic", "Numpad 5"),
                ("These shortcuts", "F1"),
            ]),
        ];

        var stack = new StackPanel { Margin = new Thickness(24), Spacing = 18 };
        stack.Children.Add(new TextBlock { Text = "Shortcuts", FontSize = 20, FontWeight = FontWeight.Bold });
        stack.Children.Add(new TextBlock
        {
            Text = $"Blender's keys, as in NoorMesh. Selection is on the {(selectWithRight ? "right" : "left")} button " +
                   "(change it in Edit › Select With).",
            Classes = { "muted" },
            TextWrapping = TextWrapping.Wrap,
        });

        foreach (var (group, rows) in groups)
        {
            stack.Children.Add(new TextBlock { Text = group, FontWeight = FontWeight.SemiBold, FontSize = 15 });
            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("260,*"), RowSpacing = 6 };
            for (int i = 0; i < rows.Length; i++)
            {
                grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                var what = new TextBlock { Text = rows[i].What, Classes = { "muted" }, TextWrapping = TextWrapping.Wrap };
                var keys = new TextBlock { Text = rows[i].Keys, TextWrapping = TextWrapping.Wrap };
                Grid.SetRow(what, i);
                Grid.SetRow(keys, i);
                Grid.SetColumn(keys, 1);
                grid.Children.Add(what);
                grid.Children.Add(keys);
            }
            stack.Children.Add(grid);
        }

        Title = "Monolith shortcuts";
        Width = 720;
        Height = 760;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Content = new ScrollViewer { Content = stack, HorizontalAlignment = HorizontalAlignment.Stretch };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
    }
}
