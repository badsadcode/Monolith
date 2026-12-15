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
        (string What, string Keys)[] mouse = selectWithRight
            ?
            [
                ("Select / add or remove", "Right click / Shift+right click (again in the same place: the one behind)"),
                ("Move", "Right drag"),
                ("Place the 3D cursor", "Left click (lands on the surface under the mouse)"),
                ("Box select (add / take away)", "Left drag, or B then drag (Shift / Ctrl)"),
            ]
            :
            [
                ("Select / add or remove", "Left click / Shift+left click (again in the same place: the one behind)"),
                ("Box select (add / take away)", "Left drag, or B then drag (Shift / Ctrl)"),
                ("Place the 3D cursor", "Shift+right click (drag slides it over surfaces)"),
                ("Object menu", "Right click"),
            ];

        (string Group, (string What, string Keys)[] Rows)[] groups =
        [
            ("Mouse", mouse),
            ("Select", [
                ("All / none / invert", "A / Alt+A or A twice / Ctrl+I"),
                ("Hide selected / show all / hide others", "H / Alt+H / Shift+H"),
            ]),
            ("Move, rotate, scale", [
                ("Move / rotate / scale", "G / R / S (press another one midway to switch)"),
                ("Hold to an axis", "X, Y, Z (again: the object's own axis; a third time: free)"),
                ("Hold to a plane (move, scale)", "Shift+X, Y, Z: everything but that axis"),
                ("Pick the axis with the mouse", "Hold the middle button and move towards it"),
                ("Free again", "C or a middle click"),
                ("Exact amount", "Type metres, degrees or a factor (− flips the sign, Tab: next axis)"),
                ("Steps of 1 m / 5° / 0.1", "Hold Ctrl (with Shift: 0.1 m / 1° / 0.01)"),
                ("Fine control", "Hold Shift"),
                ("Trackball rotation", "R twice"),
                ("Done / cancel", "Left click, Enter or Space / right click or Esc"),
                ("With the gizmo", "Pick the Move, Rotate or Scale tool, then drag a handle or anywhere"),
                ("Clear location / rotation / scale", "Alt+G / Alt+R / Alt+S"),
                ("Apply transforms to the mesh", "Ctrl+A"),
            ]),
            ("3D cursor, pivot and snapping", [
                ("Snap menu (cursor and selection)", "Shift+S"),
                ("Cursor to the world origin, frame everything", "Shift+C"),
                ("Pivot point", "."),
                ("Snapping on or off", "Shift+Tab"),
            ]),
            ("Objects", [
                ("Add (at the 3D cursor)", "Shift+A"),
                ("Duplicate (and move)", "Shift+D"),
                ("Delete (asks) / delete at once", "X / Delete"),
                ("Object menu", "W"),
                ("Rename", "F2"),
                ("Undo / redo", "Ctrl+Z / Ctrl+Shift+Z or Ctrl+Y"),
            ]),
            ("View", [
                ("Orbit / pan / zoom", "Middle drag / Shift+middle drag / Ctrl+middle drag or wheel"),
                ("Frame selected / everything", "Numpad . / Home"),
                ("Front / right / top (Ctrl: opposite side)", "Numpad 1 / 3 / 7"),
                ("Orbit in steps (Ctrl: pan) / opposite view", "Numpad 2, 4, 6, 8 / 9"),
                ("Perspective / orthographic", "Numpad 5"),
                ("Shading / wireframe on or off", "Z / Shift+Z"),
                ("Toolbar / side panel", "T / N"),
                ("These shortcuts", "F1"),
            ]),
        ];

        var stack = new StackPanel { Margin = new Thickness(24), Spacing = 18 };
        stack.Children.Add(new TextBlock { Text = "Shortcuts", FontSize = 20, FontWeight = FontWeight.Bold });
        stack.Children.Add(new TextBlock
        {
            Text = $"Blender's Object Mode keys. Selection is on the {(selectWithRight ? "right" : "left")} button " +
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
