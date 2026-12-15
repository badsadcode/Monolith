using System.Numerics;
using Monolith.Core.Mathematics;
using Monolith.Core.Scenes;

namespace Monolith.Core.Editing;

public enum PointerButton { Left, Middle, Right }

[Flags]
public enum InputModifiers { None = 0, Shift = 1, Ctrl = 2, Alt = 4 }

/// <summary>Toolbar tools the viewport cares about.</summary>
public enum ViewportTool { Select, Move, Rotate, Scale, Other }

/// <summary>Pop-ups the viewport asks the UI to open at the mouse.</summary>
public enum ViewportMenu { Add, Apply, Context, Delete, SnapPie, PivotPie, ShadingPie }

/// <summary>
/// Everything the 3D viewport does with the mouse and keyboard, without any UI toolkit.
/// It is Blender's Object Mode with Blender's "select with right" keymap (the default here), or
/// its "select with left" one (<see cref="SelectWithRight"/> off). When in doubt, do what Blender
/// does: its keymap is in scripts/presets/keyconfig/keymap_data/blender_default.py.
///
/// Mouse, selecting with the right button:
///   right click ...... select (Shift: add / remove; again in the same place: the one behind)
///   right drag ....... grab what's under the mouse and move it
///   left click ....... place the 3D cursor on the surface under the mouse
///   left drag ........ box select (Shift adds, Ctrl takes away), or the active tool's transform
/// Selecting with the left button:
///   left click / drag  select / box select, or the active tool's transform
///   Shift+right ...... place the 3D cursor (drag slides it);  right click: context menu
/// Both: the gizmo is on the left button; middle drag orbits, +Shift pans, +Ctrl zooms.
///
/// Keys are in ViewportController.Keys.cs. The Avalonia control feeds it events (positions in
/// viewport units, top-left origin) and redraws when <see cref="Invalidated"/> fires. Being
/// toolkit-free, tests drive real clicks.
/// </summary>
public sealed partial class ViewportController
{
    private enum Interaction
    {
        None, Orbit, Pan, ZoomDrag,
        KeyTransform,   // G / R / S: follows the mouse with no button held, until confirmed
        DragTransform,  // gizmo, right-drag or tool drag: done when the button is released
        PendingLeft,    // left is down; a click or a drag?
        PendingSelect,  // the select button is down; a click or a drag?
        BoxSelect,
        CursorDrag,
    }

    private const float DragThreshold = 3f; // pixels before a click becomes a drag (Blender's default)
    private const float FineFactor = 0.1f;  // how much slower the mouse works with Shift held

    private Editor? _editor;
    private ViewportTool _tool = ViewportTool.Select;
    private Interaction _interaction;
    private Vector2 _mouse;
    private Vector2 _pressPosition;
    private InputModifiers _pressMods;
    private float _orbitDirection = 1f;

    // Selecting: what a click (as opposed to a drag) still has to do, and where the last one was.
    private bool _clickSelects;
    private bool _pressedOnObject;
    private Vector2? _lastSelectClick;
    private bool _boxArmed; // B was pressed: the next left drag draws the box

    // A transform in progress. It follows its own copy of the mouse, which Shift slows down.
    private Vector2 _transformMouse;
    private PointerButton _dragButton;
    private bool _afterDuplicate;

    private bool _autoOrtho;   // orthographic only because a numpad view switched to it
    private string _viewName = "User Perspective";

    // Middle-button axis pick during a transform.
    private bool _axisPicking;
    private bool _axisPickPlane;
    private bool _axisPickMoved;
    private Vector2 _axisPickStart;

    public ViewportController(OrbitCamera? camera = null)
    {
        Camera = camera ?? new OrbitCamera();
    }

    public OrbitCamera Camera { get; }

    /// <summary>Viewport size in the same units as pointer positions.</summary>
    public Vector2 Size { get; set; } = new(1, 1);

    /// <summary>Select with the right button (old-school Blender, Tom's default) instead of the left.</summary>
    public bool SelectWithRight { get; set; } = true;

    /// <summary>Snapping is on (Shift+Tab, the magnet): moves go in steps, and Ctrl moves freely.</summary>
    public bool Snapping { get; private set; }

    /// <summary>Something visible changed: redraw.</summary>
    public event Action? Invalidated;

    /// <summary>Hint text for what the current interaction is doing; null = show the default hints.</summary>
    public event Action<string?>? StatusChanged;

    /// <summary>The view's name changed ("Front Orthographic", "User Perspective"…).</summary>
    public event Action<string>? ViewNameChanged;

    /// <summary>Open a menu or pie menu at this position.</summary>
    public event Action<ViewportMenu, Vector2>? MenuRequested;

    /// <summary>F2: rename the active object.</summary>
    public event Action? RenameRequested;

    /// <summary>F1: show the shortcuts.</summary>
    public event Action? HelpRequested;

    /// <summary>T / N: show or hide the toolbar / the side panel.</summary>
    public event Action? ToolbarToggled, SidebarToggled;

    /// <summary>Shift+Z: wireframe on or off.</summary>
    public event Action? WireframeToggled;

    public event Action? SnappingChanged;

    public Editor? Editor
    {
        get => _editor;
        set
        {
            if (_editor is not null) _editor.Scene.Changed -= OnSceneChanged;
            CancelInteraction();
            _editor = value;
            if (_editor is not null) _editor.Scene.Changed += OnSceneChanged;
            FrameAll();
        }
    }

    public ViewportTool Tool
    {
        get => _tool;
        set
        {
            _tool = value;
            HotHandle = GizmoHandle.None;
            Invalidate();
        }
    }

    public string ViewName => _viewName;

    /// <summary>The move, rotate or scale in progress, if any.</summary>
    public TransformOperation? Operation { get; private set; }

    /// <summary>Gizmo handle under the mouse (for highlighting and the cursor).</summary>
    public GizmoHandle HotHandle { get; private set; }

    /// <summary>A transform is in progress; global shortcuts should wait.</summary>
    public bool IsBusy => _interaction is Interaction.KeyTransform or Interaction.DragTransform;

    /// <summary>The pointer should be captured (a button is held for something).</summary>
    public bool WantsCapture => _interaction is not (Interaction.None or Interaction.KeyTransform);

    /// <summary>The box being dragged out for box select, corner to corner, or null.</summary>
    public (Vector2 From, Vector2 To)? SelectionBox => _interaction == Interaction.BoxSelect ? (_pressPosition, _mouse) : null;

    /// <summary>The gizmo of the current tool, or null for tools without one.</summary>
    private TransformKind? ToolTransform => _tool switch
    {
        ViewportTool.Move => TransformKind.Move,
        ViewportTool.Rotate => TransformKind.Rotate,
        ViewportTool.Scale => TransformKind.Scale,
        _ => null,
    };

    private bool _draggingGizmo;

    /// <summary>The gizmo to draw, if any: which one, pivot, size in metres, highlighted handle.</summary>
    public (TransformKind Kind, Vector3 Pivot, float Size, GizmoHandle Hot)? Gizmo
    {
        get
        {
            if (ToolTransform is not { } kind || (IsBusy && !_draggingGizmo)) return null;
            if (_editor?.Scene.SelectionPivot() is not { } pivot) return null;
            var hot = _draggingGizmo
                ? Operation?.Axis is { } a ? (GizmoHandle)(a + 1) : GizmoHandle.Center
                : HotHandle;
            return (kind, pivot, TransformGizmo.WorldSize(Camera, pivot, Size.Y), hot);
        }
    }

    /// <summary>Lines to draw while a transform is held to an axis or plane.</summary>
    public IReadOnlyList<GuideLine> GuideLines => Operation?.GuideLines ?? [];

    // ----- View --------------------------------------------------------------------------

    /// <summary>Numpad .: frame the selection (everything if nothing is selected).</summary>
    public void FrameSelected() => Frame(_editor?.Scene.Selected.Count > 0 ? _editor.Scene.Selected : null);

    /// <summary>Home: frame every visible object.</summary>
    public void FrameAll() => Frame(null);

    /// <summary>Shift+C: 3D cursor back to the world origin, and everything framed.</summary>
    public void ResetCursorAndFrameAll()
    {
        _editor?.CursorToWorldOrigin();
        FrameAll();
    }

    private void Frame(IEnumerable<SceneObject>? objects)
    {
        if (_editor is null) return;
        objects ??= _editor.Scene.Objects.Where(o => o.Visible);
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        bool any = false;
        foreach (var o in objects)
        {
            var (bMin, bMax) = o.Mesh.Bounds();
            var world = o.Transform.Matrix;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3((i & 1) == 0 ? bMin.X : bMax.X, (i & 2) == 0 ? bMin.Y : bMax.Y, (i & 4) == 0 ? bMin.Z : bMax.Z);
                var p = Vector3.Transform(corner, world);
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }
            any = true;
        }
        if (any) Camera.Frame(min, max);
        Invalidate();
    }

    /// <summary>
    /// A fixed view (numpad). Like Blender's "auto perspective": named views switch to orthographic,
    /// and orbiting away goes back to perspective.
    /// </summary>
    public void ViewFrom(float yaw, float pitch, string name)
    {
        Camera.Yaw = yaw;
        Camera.Pitch = pitch;
        if (!Camera.Orthographic) _autoOrtho = true;
        Camera.Orthographic = true;
        SetViewName($"{name} Orthographic");
        Invalidate();
    }

    public void ViewFront(bool opposite = false) => ViewFrom(opposite ? MathF.PI : 0f, 0f, opposite ? "Back" : "Front");
    public void ViewRight(bool opposite = false) => ViewFrom(opposite ? -MathF.PI / 2f : MathF.PI / 2f, 0f, opposite ? "Left" : "Right");
    public void ViewTop(bool opposite = false) => ViewFrom(0f, opposite ? -MathF.PI / 2f : MathF.PI / 2f, opposite ? "Bottom" : "Top");

    /// <summary>Numpad 5: perspective ↔ orthographic.</summary>
    public void ToggleOrthographic()
    {
        Camera.Orthographic = !Camera.Orthographic;
        _autoOrtho = false;
        var side = _viewName.Split(' ')[0];
        SetViewName($"{side} {(Camera.Orthographic ? "Orthographic" : "Perspective")}");
        Invalidate();
    }

    private void OrbitBy(float yawDegrees, float pitchDegrees)
    {
        Camera.Yaw += yawDegrees * MathF.PI / 180f;
        Camera.Pitch += pitchDegrees * MathF.PI / 180f;
        LeaveNamedView();
        Invalidate();
    }

    private void LeaveNamedView()
    {
        if (_autoOrtho)
        {
            Camera.Orthographic = false;
            _autoOrtho = false;
        }
        SetViewName($"User {(Camera.Orthographic ? "Orthographic" : "Perspective")}");
    }

    private void SetViewName(string name)
    {
        if (name == _viewName) return;
        _viewName = name;
        ViewNameChanged?.Invoke(name);
    }

    public void ToggleSnapping()
    {
        Snapping = !Snapping;
        SnappingChanged?.Invoke();
        UpdateOperation();
    }

    // ----- Pointer -----------------------------------------------------------------------

    private PointerButton SelectButton => SelectWithRight ? PointerButton.Right : PointerButton.Left;

    public void PointerDown(Vector2 position, PointerButton button, InputModifiers mods)
    {
        _mouse = position;
        bool shift = mods.HasFlag(InputModifiers.Shift);

        // During a transform: left confirms, right cancels, middle picks an axis (Shift: a plane).
        if (IsBusy)
        {
            switch (button)
            {
                case PointerButton.Left: Finish(commit: true); break;
                case PointerButton.Right: Finish(commit: false); break;
                case PointerButton.Middle:
                    _axisPicking = true;
                    _axisPickPlane = shift;
                    _axisPickMoved = false;
                    _axisPickStart = position;
                    break;
            }
            return;
        }
        if (_boxArmed && button == PointerButton.Right) { DisarmBox(); return; }
        if (_interaction != Interaction.None) return;

        _pressPosition = position;
        _pressMods = mods;

        // Alt+left orbits too, for laptops without a middle button.
        if (button == PointerButton.Middle || (button == PointerButton.Left && mods.HasFlag(InputModifiers.Alt)))
        {
            _interaction = shift ? Interaction.Pan : mods.HasFlag(InputModifiers.Ctrl) ? Interaction.ZoomDrag : Interaction.Orbit;
            _orbitDirection = Camera.UpsideDown ? -1f : 1f; // left stays left when looking at things upside down
            return;
        }
        if (_editor is null) return;

        if (button == PointerButton.Left)
        {
            if (_boxArmed)
            {
                // After B: a plain drag selects just what's in the box, Shift takes away.
                _pressMods = shift ? InputModifiers.Ctrl : InputModifiers.None;
                DisarmBox();
                _interaction = Interaction.BoxSelect;
                Invalidate();
                return;
            }
            if (GrabGizmo(position)) return;
        }

        if (button == SelectButton) PressSelect(position, shift);
        else if (button == PointerButton.Left) _interaction = Interaction.PendingLeft;
        else if (shift) // right button while selecting with left
        {
            PlaceCursor(position);
            _interaction = Interaction.CursorDrag;
        }
        else MenuRequested?.Invoke(ViewportMenu.Context, position);
    }

    private bool GrabGizmo(Vector2 position)
    {
        if (ToolTransform is not { } kind || _editor!.Scene.SelectionPivot() is not { } pivot) return false;
        var handle = TransformGizmo.HitTest(kind, Camera, pivot, position, Size.X, Size.Y);
        if (handle == GizmoHandle.None) return false;
        _draggingGizmo = true;
        BeginDrag(kind, PointerButton.Left, position, TransformGizmo.AxisIndex(handle));
        return true;
    }

    /// <summary>
    /// The select button went down. With the right button Blender selects at once, so the same
    /// drag can move what you pressed on. Pressing on something already selected changes nothing
    /// yet: dragging then moves the whole selection, and only a click narrows it to that object.
    /// </summary>
    private void PressSelect(Vector2 position, bool shift)
    {
        _interaction = Interaction.PendingSelect;
        _clickSelects = true;
        if (!SelectWithRight) return; // the left button waits: a drag would be a box

        var hit = _editor!.Scene.Pick(RayAt(position))?.Object;
        _pressedOnObject = hit is not null;
        if (hit is not null && !shift && _editor.Scene.IsSelected(hit)) return;
        ClickSelect(position, shift);
        _clickSelects = false;
    }

    public void PointerMove(Vector2 position, InputModifiers mods)
    {
        var delta = position - _mouse;
        _mouse = position;
        _ctrlDown = mods.HasFlag(InputModifiers.Ctrl);

        switch (_interaction)
        {
            case Interaction.Orbit:
                Camera.Orbit(delta.X * _orbitDirection, delta.Y);
                LeaveNamedView();
                Invalidate();
                break;
            case Interaction.Pan:
                Camera.Pan(delta.X, delta.Y, Size.Y);
                Invalidate();
                break;
            case Interaction.ZoomDrag:
                Camera.Zoom(-delta.Y / 20f);
                Invalidate();
                break;
            case Interaction.KeyTransform or Interaction.DragTransform:
                _transformMouse += delta * (_fine ? FineFactor : 1f);
                if (_axisPicking) PickAxisFromMiddleDrag();
                UpdateOperation(); // the scene change triggers the redraw
                break;
            case Interaction.PendingLeft or Interaction.PendingSelect when Vector2.Distance(position, _pressPosition) > DragThreshold:
                StartDrag();
                break;
            case Interaction.BoxSelect:
                Invalidate();
                break;
            case Interaction.CursorDrag:
                PlaceCursor(position);
                break;
            case Interaction.None:
                UpdateHotHandle();
                break;
        }
    }

    /// <summary>A held button moved far enough to be a drag.</summary>
    private void StartDrag()
    {
        if (_interaction == Interaction.PendingSelect && SelectWithRight)
        {
            _interaction = Interaction.None;
            if (_pressedOnObject && _editor!.Scene.Selected.Count > 0)
                BeginDrag(TransformKind.Move, PointerButton.Right, _pressPosition);
        }
        else if (ToolTransform is { } kind)
        {
            _interaction = Interaction.None;
            if (_editor!.Scene.Selected.Count > 0) BeginDrag(kind, PointerButton.Left, _pressPosition);
        }
        else
        {
            _interaction = Interaction.BoxSelect;
            Invalidate();
        }
    }

    public void PointerUp(Vector2 position, PointerButton button)
    {
        _mouse = position;
        if (button == PointerButton.Middle && _axisPicking)
        {
            _axisPicking = false;
            if (!_axisPickMoved && Operation is not null) // a middle click frees the axis
            {
                Operation.Free();
                ResetTyping();
                UpdateOperation();
                Invalidate();
            }
            return;
        }

        switch (_interaction)
        {
            case Interaction.Orbit or Interaction.Pan or Interaction.ZoomDrag when button is PointerButton.Middle or PointerButton.Left:
                _interaction = Interaction.None;
                break;
            case Interaction.DragTransform when button == _dragButton:
                Finish(commit: true);
                break;
            case Interaction.PendingLeft when button == PointerButton.Left:
                _interaction = Interaction.None;
                PlaceCursor(_pressPosition);
                break;
            case Interaction.PendingSelect when button == SelectButton:
                _interaction = Interaction.None;
                if (_clickSelects) ClickSelect(_pressPosition, _pressMods.HasFlag(InputModifiers.Shift));
                break;
            case Interaction.BoxSelect when button == PointerButton.Left:
                _interaction = Interaction.None;
                BoxSelect(_pressPosition, position, _pressMods);
                Invalidate();
                break;
            case Interaction.CursorDrag when button == PointerButton.Right:
                _interaction = Interaction.None;
                break;
        }
    }

    /// <summary>The UI lost the pointer (e.g. window deactivated) mid-drag.</summary>
    public void CaptureLost()
    {
        _axisPicking = false;
        if (_interaction == Interaction.DragTransform) Finish(commit: true);
        else if (_interaction != Interaction.KeyTransform)
        {
            _interaction = Interaction.None;
            Invalidate();
        }
    }

    public void Wheel(float steps)
    {
        Camera.Zoom(steps);
        UpdateOperation();
        Invalidate();
    }

    /// <summary>The 3D cursor onto the surface under the mouse or, off every object, to its present depth.</summary>
    private void PlaceCursor(Vector2 position)
    {
        var scene = _editor!.Scene;
        var ray = RayAt(position);
        if (scene.Pick(ray) is { } hit) scene.SetCursor(ray.At(hit.Distance));
        else if (ray.IntersectPlaneBothWays(scene.Cursor, Camera.Forward) is { } p) scene.SetCursor(p);
    }

    private void ClickSelect(Vector2 position, bool shift)
    {
        _editor!.ChangeSelection(scene =>
        {
            var hits = scene.PickAll(RayAt(position));
            if (hits.Count == 0)
            {
                if (!shift) scene.ClearSelection();
                return;
            }
            // Clicking the same spot again goes through the objects behind one another.
            var target = hits[0];
            bool sameSpot = _lastSelectClick is { } last && Vector2.Distance(last, position) <= DragThreshold;
            if (sameSpot && scene.Active is { } active && hits.ToList().IndexOf(active) is >= 0 and var i)
                target = hits[(i + 1) % hits.Count];
            if (shift) scene.ToggleSelect(target);
            else scene.Select(target);
        });
        _lastSelectClick = position;
    }

    private void BoxSelect(Vector2 from, Vector2 to, InputModifiers mods) => _editor!.ChangeSelection(scene =>
    {
        var inBox = scene.Objects.Where(o => o.Visible && ScreenRect.Touches(o, Camera, from, to, Size)).ToList();
        IEnumerable<SceneObject> result = (mods & (InputModifiers.Shift | InputModifiers.Ctrl)) switch
        {
            InputModifiers.Shift => scene.Selected.Union(inBox),
            InputModifiers.Ctrl => scene.Selected.Except(inBox),
            InputModifiers.Shift | InputModifiers.Ctrl => scene.Selected.Intersect(inBox),
            _ => inBox,
        };
        var list = result.ToList();
        scene.SetSelection(list, scene.Active is { } a && list.Contains(a) ? a : inBox.LastOrDefault(list.Contains));
    });

    /// <summary>
    /// Holding the middle button during a transform and moving towards an axis picks it: the axis
    /// whose on-screen direction from the pivot best matches the mouse movement.
    /// </summary>
    private void PickAxisFromMiddleDrag()
    {
        var moved = _mouse - _axisPickStart;
        if (moved.Length() < 12f || Operation is null) return;
        _axisPickMoved = true;
        if (Camera.WorldToScreen(Operation.Pivot, Size.X, Size.Y) is not { } origin) return;

        var dir = Vector2.Normalize(moved);
        float length = Camera.WorldSizeForPixels(Operation.Pivot, 50f, Size.Y);
        int best = 0;
        float bestScore = -1;
        for (int axis = 0; axis < 3; axis++)
        {
            if (Camera.WorldToScreen(Operation.Pivot + TransformOperation.AxisVector(axis) * length, Size.X, Size.Y) is not { } tip) continue;
            var onScreen = tip - origin;
            if (onScreen.Length() < 2f) continue; // pointing straight at us
            float score = MathF.Abs(Vector2.Dot(dir, Vector2.Normalize(onScreen)));
            if (score > bestScore) { bestScore = score; best = axis; }
        }
        Operation.Hold(_axisPickPlane && Operation.Kind != TransformKind.Rotate ? TransformConstraint.Plane : TransformConstraint.Axis, best);
    }

    // ----- Transforms --------------------------------------------------------------------

    /// <summary>Start moving, rotating or scaling the selection with the mouse (G, R, S).</summary>
    public void Begin(TransformKind kind)
    {
        if (_editor is null || IsBusy || _editor.Scene.Selected.Count == 0) return;
        DisarmBox();
        Start(Interaction.KeyTransform, kind, _mouse, axis: null, followCursor: true);
    }

    /// <summary>Shift+D: copy the selection and move the copies. Together they are one undo step, and cancelling the move leaves the copies in place (Blender).</summary>
    public void DuplicateAndMove()
    {
        if (_editor is null || IsBusy || _editor.DuplicateSelected().Count == 0) return;
        Begin(TransformKind.Move);
        _afterDuplicate = true;
    }

    private void BeginDrag(TransformKind kind, PointerButton button, Vector2 from, int? axis = null)
    {
        _dragButton = button;
        Start(Interaction.DragTransform, kind, from, axis, followCursor: !_draggingGizmo);
        _transformMouse = _mouse;
        UpdateOperation();
    }

    private void Start(Interaction interaction, TransformKind kind, Vector2 from, int? axis, bool followCursor)
    {
        var scene = _editor!.Scene;
        var pivot = scene.SelectionPivot() ?? Vector3.Zero;
        _transformMouse = from;
        _fine = false;
        _afterDuplicate = false;
        ResetTyping();
        Operation = kind switch
        {
            TransformKind.Rotate => new RotateOperation(scene, from, Camera.Forward, Camera.ScreenAxes.Right, Camera.TowardsEye(pivot), axis),
            TransformKind.Scale => new ScaleOperation(scene, from, axis),
            _ => new MoveOperation(scene, RayAt(from), Camera.Forward, axis, followCursor),
        };
        _interaction = interaction;
        ReportStatus();
        Invalidate();
    }

    private void UpdateOperation()
    {
        if (Operation is null) return;
        var pivot = Camera.WorldToScreen(Operation.Pivot, Size.X, Size.Y) ?? Size / 2;
        // The magnet only snaps moves, as Blender is set up by default; Ctrl works for all three.
        bool steps = _ctrlDown != (Snapping && Operation.Kind == TransformKind.Move);
        Operation.Update(new PointerSample(RayAt(_transformMouse), _transformMouse, pivot, steps, _fine));
        ReportStatus();
    }

    private void Finish(bool commit)
    {
        if (Operation is null || _editor is null) return;
        var operation = Operation;
        Operation = null;
        _interaction = Interaction.None;
        _axisPicking = false;
        _draggingGizmo = false;
        ResetTyping();
        // After Shift+D the duplicate's own undo step already covers the move.
        if (!commit) operation.Cancel();
        else if (!_afterDuplicate) operation.Commit(_editor.Undo);
        _afterDuplicate = false;
        StatusChanged?.Invoke(null);
        UpdateHotHandle();
        Invalidate();
    }

    private void CancelInteraction()
    {
        if (Operation is not null) Finish(commit: false);
        _interaction = Interaction.None;
        DisarmBox();
    }

    private void DisarmBox()
    {
        if (!_boxArmed) return;
        _boxArmed = false;
        StatusChanged?.Invoke(null);
    }

    // ----- Internals ---------------------------------------------------------------------

    private Ray RayAt(Vector2 p) => Camera.ScreenRay(p.X, p.Y, MathF.Max(Size.X, 1), MathF.Max(Size.Y, 1));

    private void OnSceneChanged(SceneChange change)
    {
        // Something outside the viewport (the outliner) changed the objects: a transform in
        // progress would now be changing the wrong things, so drop it.
        if (IsBusy && change.HasFlag(SceneChange.Objects)) CancelInteraction();
        Invalidate();
    }

    private void UpdateHotHandle()
    {
        var hot = GizmoHandle.None;
        if (ToolTransform is { } kind && _editor?.Scene.SelectionPivot() is { } pivot)
            hot = TransformGizmo.HitTest(kind, Camera, pivot, _mouse, Size.X, Size.Y);
        if (hot == HotHandle) return;
        HotHandle = hot;
        Invalidate();
    }

    private void ReportStatus()
    {
        if (Operation is null) return;
        string again = Operation.Kind == TransformKind.Rotate ? "R: trackball" : "Shift+X/Y/Z: plane";
        string keys = _interaction == Interaction.KeyTransform
            ? $"X/Y/Z: axis (again: local)   ·   {again}   ·   type: {Operation.TypedUnit}   ·   Ctrl: steps   ·   Shift: fine   ·   Left/Enter: done   ·   Right/Esc: cancel"
            : "X/Y/Z: axis   ·   Ctrl: steps   ·   Shift: fine   ·   release: done   ·   Esc: cancel";
        StatusChanged?.Invoke($"{Operation.Describe(_typed, _typedField)}      {keys}");
    }

    private void Invalidate() => Invalidated?.Invoke();
}
