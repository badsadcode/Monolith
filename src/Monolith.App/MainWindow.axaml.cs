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
        Viewport.Controller.MenuRequested += OpenMenu;
        Viewport.Controller.ToolbarToggled += () => ToolStrip.IsVisible = !ToolStrip.IsVisible;
        Viewport.Controller.SidebarToggled += ToggleSidebar;
        Viewport.Controller.WireframeToggled += () => SetWireframe(WireframeButton.IsChecked != true);
        Viewport.Controller.SnappingChanged += () => SnapToggle.IsChecked = Viewport.Controller.Snapping;
        Pie.Closed += () => Viewport.Focus();
        Viewport.Controller.RenameRequested += StartRename;
        Viewport.Controller.HelpRequested += () => ShowHelp();
        Scene.Changed += OnSceneChanged;
        _editor.Undo.Changed += UpdateUndoMenu;

        LocationEditor.ValueCommitted += v => EditActive(t => t with { Position = v });
        RotationEditor.ValueCommitted += v => EditActive(t => t with { RotationDegrees = v });
        ScaleEditor.ValueCommitted += v => EditActive(t => t with { Scale = v });
        CursorEditor.ValueCommitted += Scene.SetCursor;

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
        if (change.HasFlag(SceneChange.Cursor))
        {
            CursorEditor.Value = Scene.Cursor;
            PivotText.Text = Pivots.First(p => p.Pivot == Scene.PivotPoint).Name;
        }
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
        _editor.ChangeSelection(s => s.SetSelection(chosen, clicked is not null && chosen.Contains(clicked) ? clicked : s.Active));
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
        ? "Right: select, drag to move   ·   Left: 3D cursor, drag to box select   ·   G / R / S: move / rotate / scale   ·   Shift+A: add   ·   Shift+S: snap   ·   F1: shortcuts"
        : "Left: select, drag to box select   ·   Shift+Right: 3D cursor   ·   G / R / S: move / rotate / scale   ·   Shift+A: add   ·   Shift+S: snap   ·   F1: shortcuts";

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
    private void SelectAll_Click(object? sender, RoutedEventArgs e) => _editor.ChangeSelection(s => s.SelectAll());
    private void SelectNone_Click(object? sender, RoutedEventArgs e) => _editor.ChangeSelection(s => s.ClearSelection());
    private void SelectInvert_Click(object? sender, RoutedEventArgs e) => _editor.ChangeSelection(s => s.InvertSelection());
    private void Hide_Click(object? sender, RoutedEventArgs e) => _editor.HideSelected();
    private void HideOthers_Click(object? sender, RoutedEventArgs e) => _editor.HideUnselected();
    private void RevealAll_Click(object? sender, RoutedEventArgs e) => _editor.RevealAll();
    private void Rename_Click(object? sender, RoutedEventArgs e) => StartRename();
    private void Help_Click(object? sender, RoutedEventArgs e) => ShowHelp();
    private void Delete_Click(object? sender, RoutedEventArgs e) => _editor.DeleteSelected();

    private void Move_Click(object? sender, RoutedEventArgs e) => BeginTransform(TransformKind.Move);
    private void Rotate_Click(object? sender, RoutedEventArgs e) => BeginTransform(TransformKind.Rotate);
    private void Scale_Click(object? sender, RoutedEventArgs e) => BeginTransform(TransformKind.Scale);

    private void BeginTransform(TransformKind kind)
    {
        Viewport.Focus(); // so X/Y/Z, numbers and Enter reach it
        Viewport.Controller.Begin(kind);
    }

    private void Duplicate_Click(object? sender, RoutedEventArgs e) => Duplicate();

    private void Duplicate()
    {
        Viewport.Focus();
        Viewport.Controller.DuplicateAndMove();
    }

    private void AddCube_Click(object? sender, RoutedEventArgs e) => _editor.AddPrimitive(PrimitiveKind.Cube);
    private void AddPlane_Click(object? sender, RoutedEventArgs e) => _editor.AddPrimitive(PrimitiveKind.Plane);

    private void Tool_Click(object? sender, RoutedEventArgs e) =>
        Viewport.Controller.Tool =
            MoveTool.IsChecked == true ? ViewportTool.Move
            : RotateTool.IsChecked == true ? ViewportTool.Rotate
            : ScaleTool.IsChecked == true ? ViewportTool.Scale
            : ViewportTool.Select;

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
