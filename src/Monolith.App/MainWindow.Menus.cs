using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.Interactivity;
using Monolith.App.Controls;
using Monolith.App.Icons;
using Monolith.Core.Editing;
using Monolith.Core.Scenes;
using Monolith.Rendering;

namespace Monolith.App;

/// <summary>The menus and pie menus the viewport asks for, laid out as Blender lays them out.</summary>
public partial class MainWindow
{
    private static readonly (PivotPoint Pivot, string Name)[] Pivots =
    [
        (PivotPoint.BoundingBoxCenter, "Bounding Box Center"),
        (PivotPoint.Cursor, "3D Cursor"),
        (PivotPoint.IndividualOrigins, "Individual Origins"),
        (PivotPoint.MedianPoint, "Median Point"),
        (PivotPoint.ActiveElement, "Active Element"),
    ];

    private void OpenMenu(ViewportMenu menu, Vector2 at)
    {
        var point = new Point(at.X, at.Y);
        switch (menu)
        {
            case ViewportMenu.Add: ShowMenu(point, "Add", AddItems()); break;
            case ViewportMenu.Apply: ShowMenu(point, "Apply", ApplyItems()); break;
            case ViewportMenu.Context: ShowMenu(point, "Object", ObjectItems()); break;
            case ViewportMenu.Delete:
                ShowMenu(point, "Delete selected objects?", [Item("Delete", () => _editor.DeleteSelected(), icon: "act-delete")], focusFirst: true);
                break;

            case ViewportMenu.SnapPie:
                var toActive = Scene.Active is null ? null : IfSelected(() => _editor.SelectionToActive());
                ShowPie(point, "Snap",
                    new("Cursor to Grid", _editor.CursorToGrid),
                    new("Selection to Grid", IfSelected(() => _editor.SelectionToGrid())),
                    new("Cursor to Selected", IfSelected(_editor.CursorToSelected)),
                    new("Selection to Cursor", IfSelected(() => _editor.SelectionToCursor(keepOffset: false))),
                    new("Selection to Cursor (Keep Offset)", IfSelected(() => _editor.SelectionToCursor(keepOffset: true))),
                    new("Selection to Active", toActive),
                    new("Cursor to World Origin", _editor.CursorToWorldOrigin),
                    new("Cursor to Active", Scene.Active is null ? null : _editor.CursorToActive));
                break;

            case ViewportMenu.PivotPie:
                ShowPie(point, "Pivot Point",
                    [.. Pivots.Select(p => new PieItem(p.Name, () => Scene.SetPivotPoint(p.Pivot), Current: Scene.PivotPoint == p.Pivot))]);
                break;

            case ViewportMenu.ShadingPie:
                bool wireframe = WireframeButton.IsChecked == true;
                ShowPie(point, "Shading",
                    new("Wireframe", () => SetWireframe(true), "shading-wireframe", wireframe),
                    new("Solid", () => SetWireframe(false), "shading-solid", !wireframe),
                    null,
                    new("Toggle Grid", () => ToggleGrid_Click(null, new RoutedEventArgs()), "view-grid"),
                    new("Material Preview", null, "shading-material"),
                    new("Rendered", null, "shading-lit"));
                break;
        }
    }

    private void ShowPie(Point at, string title, params PieItem?[] items) => Pie.Show(at, Viewport.Bounds.Size, title, items);

    private Action? IfSelected(Action run) => Scene.Selected.Count > 0 ? run : null;

    private List<Control> AddItems() =>
    [
        Item("Cube", () => _editor.AddPrimitive(PrimitiveKind.Cube), icon: "tool-add-primitive"),
        Item("Plane", () => _editor.AddPrimitive(PrimitiveKind.Plane), icon: "obj-mesh"),
    ];

    private List<Control> ApplyItems() =>
    [
        Item("Location", () => _editor.ApplyTransform(location: true, rotation: false, scale: false)),
        Item("Rotation", () => _editor.ApplyTransform(location: false, rotation: true, scale: false)),
        Item("Scale", () => _editor.ApplyTransform(location: false, rotation: false, scale: true)),
        Item("All Transforms", () => _editor.ApplyTransform(location: true, rotation: true, scale: true)),
        Item("Rotation & Scale", () => _editor.ApplyTransform(location: false, rotation: true, scale: true)),
    ];

    /// <summary>The Object menu in the viewport header, also on W (or right click when selecting with left).</summary>
    private List<Control> ObjectItems() =>
    [
        Item("Transform", items:
        [
            Item("Move", () => BeginTransform(TransformKind.Move), "G", "tool-move"),
            Item("Rotate", () => BeginTransform(TransformKind.Rotate), "R", "tool-rotate"),
            Item("Scale", () => BeginTransform(TransformKind.Scale), "S", "tool-scale"),
        ]),
        Item("Set Origin", items:
        [
            Item("Geometry to Origin", () => _editor.GeometryToOrigin()),
            Item("Origin to Geometry", () => _editor.OriginToGeometry()),
            Item("Origin to 3D Cursor", () => _editor.OriginToCursor()),
        ]),
        Item("Clear", items:
        [
            Item("Location", () => _editor.ClearLocation(), "Alt+G"),
            Item("Rotation", () => _editor.ClearRotation(), "Alt+R"),
            Item("Scale", () => _editor.ClearScale(), "Alt+S"),
        ]),
        Item("Apply", items: ApplyItems()),
        Item("Snap…", () => OpenMenu(ViewportMenu.SnapPie, Viewport.Controller.Size / 2), "Shift+S"),
        new Separator(),
        Item("Duplicate Objects", Duplicate, "Shift+D", "act-duplicate"),
        Item("Rename Active Object…", StartRename, "F2"),
        Item("Hide Selected", () => _editor.HideSelected(), "H", "eye-hidden"),
        new Separator(),
        Item("Delete", () => _editor.DeleteSelected(), "Delete", "act-delete"),
    ];

    private static MenuItem Item(string text, Action? run = null, string? keys = null, string? icon = null, List<Control>? items = null)
    {
        var item = new MenuItem { Header = text };
        // Run after the menu has closed and given the focus back, so G, R and S get the keyboard.
        if (run is not null) item.Click += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(run);
        if (keys is not null) item.InputGesture = Avalonia.Input.KeyGesture.Parse(keys);
        if (icon is not null) item.Icon = new Icon { Kind = icon, Width = 16, Height = 16 };
        if (items is not null) item.ItemsSource = items;
        return item;
    }

    private void ShowMenu(Point at, string title, List<Control> items, bool focusFirst = false)
    {
        var menu = new ContextMenu
        {
            Placement = PlacementMode.AnchorAndGravity,
            PlacementAnchor = PopupAnchor.TopLeft,
            PlacementGravity = PopupGravity.BottomRight,
            PlacementRect = new Rect(at.X, at.Y, 1, 1),
            ItemsSource = new List<Control> { new MenuItem { Header = title, IsEnabled = false }, new Separator() }.Concat(items).ToList(),
        };
        menu.Closed += (_, _) => Viewport.Focus();
        if (focusFirst) menu.Opened += (_, _) => items[0].Focus(); // Enter confirms
        menu.Open(Viewport);
    }

    private Point Below(Control button) =>
        button.TranslatePoint(new Point(0, button.Bounds.Height), Viewport) ?? default;

    private void ObjectMenu_Click(object? sender, RoutedEventArgs e) => ShowMenu(Below(ObjectMenuButton), "Object", ObjectItems());

    private void PivotButton_Click(object? sender, RoutedEventArgs e) =>
        ShowMenu(Below(PivotButton), "Pivot Point", [.. Pivots.Select(p =>
        {
            var item = Item(p.Name, () => Scene.SetPivotPoint(p.Pivot));
            item.ToggleType = MenuItemToggleType.Radio;
            item.IsChecked = Scene.PivotPoint == p.Pivot;
            return (Control)item;
        })]);

    private void SnapToggle_Click(object? sender, RoutedEventArgs e) => Viewport.Controller.ToggleSnapping();

    private void SetWireframe(bool on)
    {
        WireframeButton.IsChecked = on;
        SolidButton.IsChecked = !on;
        Viewport.Shading = on ? ShadingMode.Wireframe : ShadingMode.Solid;
    }

    private void ToggleSidebar()
    {
        bool show = !Sidebar.IsVisible;
        Sidebar.IsVisible = SidebarSplitter.IsVisible = show;
        MainArea.ColumnDefinitions[3].Width = new GridLength(show ? 320 : 0);
    }
}
