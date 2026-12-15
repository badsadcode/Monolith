using Avalonia.Controls;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Monolith.Core.Editing;
using Monolith.Core.Scenes;
using Monolith.Rendering;

namespace Monolith.App;

/// <summary>One row of the outliner list.</summary>
public sealed class OutlinerItem(SceneObject obj)
{
    public SceneObject Object { get; } = obj;
    public string Name => Object.Name;
    public string EyeIcon => Object.Visible ? "eye-visible" : "eye-hidden";
    public double Opacity => Object.Visible ? 1.0 : 0.45;
}

public partial class MainWindow : Window
{
    private readonly Editor _editor = Editor.WithDefaultScene();
    private readonly AppSettings _settings = AppSettings.Load();
    private bool _syncingOutliner;

    private Scene Scene => _editor.Scene;

    public MainWindow()
    {
        InitializeComponent();

        Viewport.Editor = _editor;
        ApplySelectButton(_settings.SelectWithRight);
        Viewport.SelectionBoxChanged += ShowSelectionBox;
        Viewport.Controller.ViewNameChanged += name => ViewNameText.Text = name;
        Viewport.Controller.AddMenuRequested += ShowAddMenuAtMouse;
        Viewport.Controller.RenameRequested += StartRename;
        Viewport.Controller.HelpRequested += () => ShowHelp();
        Scene.Changed += OnSceneChanged;
        _editor.Undo.Changed += UpdateUndoMenu;

        LocationEditor.ValueCommitted += v => EditActive(t => t with { Position = v });
        RotationEditor.ValueCommitted += v => EditActive(t => t with { RotationDegrees = v });
        ScaleEditor.ValueCommitted += v => EditActive(t => t with { Scale = v });

        ViewportHint.Text = DefaultHint;
        Viewport.StatusChanged += s => ViewportHint.Text = s ?? DefaultHint;
        Opened += (_, _) => Viewport.Focus();

        // GL callbacks may run off the UI thread; hop over before touching controls.
        Viewport.RendererReady += info => Dispatcher.UIThread.Post(() => GlInfoText.Text = info);
        Viewport.RendererFailed += ex => Dispatcher.UIThread.Post(() =>
        {
            ViewportErrorText.Text = ex.Message;
            ViewportError.IsVisible = true;
            ViewportHint.IsVisible = false;
        });

        OnSceneChanged(SceneChange.All);
        UpdateUndoMenu();
    }

    // ----- Keeping the panels in sync with the scene ------------------------------------

    private void OnSceneChanged(SceneChange change)
    {
        if (change.HasFlag(SceneChange.Objects)) RebuildOutliner();
        if (change.HasFlag(SceneChange.Selection) || change.HasFlag(SceneChange.Objects)) SyncOutlinerSelection();
        RefreshProperties();
        RefreshStats();
    }

    private void RebuildOutliner()
    {
        _syncingOutliner = true;
        Outliner.ItemsSource = Scene.Objects.Select(o => new OutlinerItem(o)).ToList();
        _syncingOutliner = false;
    }

    private void SyncOutlinerSelection()
    {
        if (Outliner.ItemsSource is not List<OutlinerItem> items) return;
        _syncingOutliner = true;
        Outliner.SelectedItems?.Clear();
        foreach (var item in items.Where(i => Scene.IsSelected(i.Object)))
            Outliner.SelectedItems?.Add(item);
        _syncingOutliner = false;
    }

    private void Outliner_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_syncingOutliner || Outliner.SelectedItems is null) return;
        var chosen = Outliner.SelectedItems.OfType<OutlinerItem>().Select(i => i.Object).Where(o => o.Visible).ToList();
        var clicked = e.AddedItems.OfType<OutlinerItem>().LastOrDefault()?.Object;
        Scene.SetSelection(chosen, clicked is not null && chosen.Contains(clicked) ? clicked : Scene.Active);
    }

    private void Visibility_Click(object? sender, RoutedEventArgs e)
    {
        if ((sender as Control)?.DataContext is OutlinerItem item)
            _editor.SetVisible(item.Object, !item.Object.Visible);
        e.Handled = true;
    }

    private void RefreshProperties()
    {
        var active = Scene.Active is { } a && Scene.IsSelected(a) ? a : null;
        ObjectProperties.IsVisible = active is not null;
        NoSelectionText.IsVisible = active is null;
        ViewportInfo.Text = active is null ? "(1) Scene Collection" : $"(1) Scene Collection | {active.Name}";
        if (active is null) return;

        if (!NameBox.IsFocused) NameBox.Text = active.Name;
        LocationEditor.Value = active.Transform.Position;
        RotationEditor.Value = active.Transform.RotationDegrees;
        ScaleEditor.Value = active.Transform.Scale;
    }

    private void RefreshStats()
    {
        var visible = Scene.Objects.Where(o => o.Visible).ToList();
        // NoorMesh's order: objects selected/total, then the visible geometry.
        StatsText.Text =
            $"Objects {Scene.Selected.Count}/{Scene.Objects.Count}   ·   Vertices {visible.Sum(o => o.Mesh.LogicalVertexCount)}   ·   " +
            $"Edges {visible.Sum(o => o.Mesh.LogicalEdgeCount)}   ·   Faces {visible.Sum(o => o.Mesh.FaceCount)}   ·   " +
            $"Triangles {visible.Sum(o => o.Mesh.TriangleCount)}";
    }

    private void UpdateUndoMenu()
    {
        UndoMenu.IsEnabled = _editor.Undo.CanUndo;
        UndoMenu.Header = _editor.Undo.UndoLabel is { } u ? $"Undo {u}" : "Undo";
        RedoMenu.IsEnabled = _editor.Undo.CanRedo;
        RedoMenu.Header = _editor.Undo.RedoLabel is { } r ? $"Redo {r}" : "Redo";
    }

    private void EditActive(Func<Transform, Transform> change)
    {
        if (Scene.Active is { } obj) _editor.SetTransform(obj, change(obj.Transform));
    }

    private void NameBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { CommitName(); Viewport.Focus(); e.Handled = true; }
        else if (e.Key == Key.Escape) { NameBox.Text = Scene.Active?.Name; Viewport.Focus(); e.Handled = true; }
    }

    private void NameBox_LostFocus(object? sender, RoutedEventArgs e) => CommitName();

    private void CommitName()
    {
        if (Scene.Active is { } obj && !_editor.Rename(obj, NameBox.Text ?? ""))
            NameBox.Text = obj.Name;
    }

    // ----- Selection button, box select, add menu, rename, help --------------------------

    private string DefaultHint => _settings.SelectWithRight
        ? "Right-click: select (drag: box)   ·   G: move   ·   Shift+A: add   ·   Shift+D: duplicate   ·   X: delete   ·   H: hide   ·   Middle drag: orbit   ·   F1: shortcuts"
        : "Click: select (drag: box)   ·   G: move   ·   Shift+A: add   ·   Shift+D: duplicate   ·   X: delete   ·   H: hide   ·   Middle drag: orbit   ·   F1: shortcuts";

    private void ApplySelectButton(bool right)
    {
        Viewport.Controller.SelectWithRight = right;
        SelectRightMenu.IsChecked = right;
        SelectLeftMenu.IsChecked = !right;
        if (!Viewport.Controller.IsBusy) ViewportHint.Text = DefaultHint;
    }

    private void SelectWith_Click(object? sender, RoutedEventArgs e)
    {
        _settings.SelectWithRight = sender == SelectRightMenu;
        _settings.Save();
        ApplySelectButton(_settings.SelectWithRight);
    }

    private void ShowSelectionBox(Avalonia.Rect? rect)
    {
        SelectionBox.IsVisible = rect is not null;
        if (rect is not { } r) return;
        Canvas.SetLeft(SelectionBox, r.X);
        Canvas.SetTop(SelectionBox, r.Y);
        SelectionBox.Width = r.Width;
        SelectionBox.Height = r.Height;
    }

    /// <summary>Shift+A: the Add menu right under the mouse, as in Blender.</summary>
    private void ShowAddMenuAtMouse(System.Numerics.Vector2 at)
    {
        var menu = new ContextMenu
        {
            Placement = PlacementMode.AnchorAndGravity,
            PlacementRect = new Avalonia.Rect(at.X, at.Y, 1, 1),
            Items =
            {
                new MenuItem { Header = "Add", IsEnabled = false },
                new MenuItem { Header = "Cube", Icon = new Icons.Icon { Kind = "tool-add-primitive", Width = 16, Height = 16 } },
                new MenuItem { Header = "Plane", Icon = new Icons.Icon { Kind = "obj-mesh", Width = 16, Height = 16 } },
            },
        };
        ((MenuItem)menu.Items[1]!).Click += AddCube_Click;
        ((MenuItem)menu.Items[2]!).Click += AddPlane_Click;
        menu.Closed += (_, _) => Viewport.Focus();
        menu.Open(Viewport);
    }

    private void StartRename()
    {
        if (Scene.Active is null) return;
        NameBox.Focus();
        NameBox.SelectAll();
    }

    private void ShowHelp() => new ShortcutsWindow(_settings.SelectWithRight).ShowDialog(this);

    // ----- Global shortcuts --------------------------------------------------------------

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || Viewport.Controller.IsBusy) return; // text boxes handle their own Ctrl+Z

        var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        var shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        if (ctrl && e.Key == Key.Z && !shift) { _editor.Undo.Undo(); e.Handled = true; }
        else if (ctrl && ((e.Key == Key.Z && shift) || e.Key == Key.Y)) { _editor.Undo.Redo(); e.Handled = true; }
        else if (ctrl && e.Key == Key.Q) { Close(); e.Handled = true; }
    }

    // ----- Menu and toolbar handlers -----------------------------------------------------

    private void Undo_Click(object? sender, RoutedEventArgs e) => _editor.Undo.Undo();
    private void Redo_Click(object? sender, RoutedEventArgs e) => _editor.Undo.Redo();
    private void SelectAll_Click(object? sender, RoutedEventArgs e) => Scene.SelectAll();
    private void SelectNone_Click(object? sender, RoutedEventArgs e) => Scene.ClearSelection();
    private void SelectInvert_Click(object? sender, RoutedEventArgs e) => Scene.InvertSelection();
    private void Hide_Click(object? sender, RoutedEventArgs e) => _editor.HideSelected();
    private void HideOthers_Click(object? sender, RoutedEventArgs e) => _editor.HideUnselected();
    private void RevealAll_Click(object? sender, RoutedEventArgs e) => _editor.RevealAll();
    private void ClearLocation_Click(object? sender, RoutedEventArgs e) => _editor.ClearLocation();
    private void Rename_Click(object? sender, RoutedEventArgs e) => StartRename();
    private void Help_Click(object? sender, RoutedEventArgs e) => ShowHelp();
    private void Delete_Click(object? sender, RoutedEventArgs e) => _editor.DeleteSelected();

    private void Grab_Click(object? sender, RoutedEventArgs e)
    {
        Viewport.Focus();
        Viewport.Controller.BeginGrab();
    }

    private void Duplicate_Click(object? sender, RoutedEventArgs e)
    {
        if (_editor.DuplicateSelected().Count == 0) return;
        Viewport.Focus();
        Viewport.Controller.BeginGrab();
    }

    private void AddCube_Click(object? sender, RoutedEventArgs e) => _editor.AddPrimitive(PrimitiveKind.Cube);
    private void AddPlane_Click(object? sender, RoutedEventArgs e) => _editor.AddPrimitive(PrimitiveKind.Plane);

    private void Tool_Click(object? sender, RoutedEventArgs e) =>
        Viewport.Controller.Tool = MoveTool.IsChecked == true ? ViewportTool.Move : ViewportTool.Select;

    private void GridToggle_Click(object? sender, RoutedEventArgs e) =>
        Viewport.ShowGrid = GridToggle.IsChecked == true;

    // The View menu entry flips the header toggle so both stay in sync.
    private void ToggleGrid_Click(object? sender, RoutedEventArgs e)
    {
        GridToggle.IsChecked = !(GridToggle.IsChecked == true);
        Viewport.ShowGrid = GridToggle.IsChecked == true;
    }

    private void Shading_Click(object? sender, RoutedEventArgs e) =>
        Viewport.Shading = WireframeButton.IsChecked == true ? ShadingMode.Wireframe : ShadingMode.Solid;

    private void Quit_Click(object? sender, RoutedEventArgs e) => Close();
    private void FrameAll_Click(object? sender, RoutedEventArgs e) => Viewport.Controller.FrameAll();
    private void FrameSelected_Click(object? sender, RoutedEventArgs e) => Viewport.Controller.FrameSelected();
    private void ViewFront_Click(object? sender, RoutedEventArgs e) => Viewport.Controller.ViewFront();
    private void ViewRight_Click(object? sender, RoutedEventArgs e) => Viewport.Controller.ViewRight();
    private void ViewTop_Click(object? sender, RoutedEventArgs e) => Viewport.Controller.ViewTop();
    private void ToggleOrtho_Click(object? sender, RoutedEventArgs e) => Viewport.Controller.ToggleOrthographic();

    private async void About_Click(object? sender, RoutedEventArgs e)
    {
        var dialog = new Window
        {
            Title = "About Monolith",
            Width = 380,
            Height = 180,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel
            {
                Margin = new(24),
                Spacing = 8,
                Children =
                {
                    new TextBlock { Text = "Monolith", FontSize = 20, FontWeight = Avalonia.Media.FontWeight.Bold },
                    new TextBlock { Text = "3D asset studio for game makers. Day one edition." },
                    new TextBlock { Text = "Bad Ideas Works", Classes = { "muted" } },
                },
            },
        };
        await dialog.ShowDialog(this);
    }
}
