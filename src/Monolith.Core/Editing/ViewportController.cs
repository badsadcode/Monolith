using System.Globalization;
using System.Numerics;
using Monolith.Core.Mathematics;
using Monolith.Core.Scenes;

namespace Monolith.Core.Editing;

public enum PointerButton { Left, Middle, Right }

[Flags]
public enum InputModifiers { None = 0, Shift = 1, Ctrl = 2, Alt = 4 }

/// <summary>The keys the viewport reacts to. The UI layer maps its own key type onto these.</summary>
public enum ViewportKey
{
    Other,
    A, D, G, H, I, X, Y, Z,
    Delete, Backspace, Enter, Space, Escape, Home, F1, F2, Ctrl,
    D0, D1, D2, D3, D4, D5, D6, D7, D8, D9, Period, Minus,
    Numpad0, Numpad1, Numpad2, Numpad3, Numpad4, Numpad5, Numpad6, Numpad7, Numpad8, Numpad9, NumpadDecimal, NumpadMinus,
}

/// <summary>Toolbar tools the viewport cares about.</summary>
public enum ViewportTool { Select, Move, Other }

/// <summary>
/// Everything the 3D viewport does with the mouse and keyboard, without any UI toolkit.
/// It follows NoorMesh (Blender's keys and behaviour), except that selection is on the right
/// button by default, old-school Blender 2.7x style (<see cref="SelectWithRight"/>).
/// The Avalonia control feeds it events (positions in viewport units, top-left origin) and
/// redraws when <see cref="Invalidated"/> fires. Being toolkit-free, tests drive real clicks.
///
/// Select button (right by default, left as a setting):
///   click .................. select (Shift: add / remove the active one; empty space: deselect all)
///   drag ................... box select (Shift adds, Ctrl takes away)
/// G ........................ move; then X/Y/Z hold to an axis, Shift+X/Y/Z to a plane, hold the middle
///                            button and move towards an axis to pick it (middle click frees it), type a
///                            number for metres, Ctrl for 0.1 m steps; left click / Enter confirms,
///                            right click / Esc cancels
/// Move tool ................ drag the gizmo arrows (one axis) or centre (free) with the left button
/// Shift+A add · Shift+D duplicate · X / Delete delete · Alt+G clear location
/// A / Alt+A / Ctrl+I ....... select all / none / invert
/// H / Alt+H / Shift+H ...... hide selected / show all / hide others
/// F2 rename · F1 shortcuts
/// Middle drag (Alt+left) orbit · Shift+middle pan · wheel zoom
/// Numpad . frame selected · Home frame all · Numpad 1/3/7 front/right/top (Ctrl: opposite) · Numpad 5 ortho
/// </summary>
public sealed class ViewportController
{
    private enum Interaction { None, Orbit, Pan, GizmoDrag, Grab, PendingSelect, BoxSelect }

    /// <summary>Ctrl steps while moving, in metres (NoorMesh's step).</summary>
    public const float SnapStep = 0.1f;

    private const float DragThreshold = 4f; // pixels before a click becomes a box select

    private Editor? _editor;
    private ViewportTool _tool = ViewportTool.Select;
    private Interaction _interaction;
    private Vector2 _mouse;
    private bool _ctrlDown;
    private Vector2 _pressPosition;
    private InputModifiers _pressMods;
    private string _typed = "";
    private bool _autoOrtho;   // orthographic only because a numpad view switched to it
    private string _viewName = "User Perspective";

    // Middle-button axis pick during G.
    private bool _axisPicking;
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

    /// <summary>Something visible changed: redraw.</summary>
    public event Action? Invalidated;

    /// <summary>Hint text for what the current interaction is doing; null = show the default hints.</summary>
    public event Action<string?>? StatusChanged;

    /// <summary>The view's name changed ("Front Orthographic", "User Perspective"…).</summary>
    public event Action<string>? ViewNameChanged;

    /// <summary>Shift+A: show the Add menu at this position.</summary>
    public event Action<Vector2>? AddMenuRequested;

    /// <summary>F2: rename the active object.</summary>
    public event Action? RenameRequested;

    /// <summary>F1: show the shortcuts.</summary>
    public event Action? HelpRequested;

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

    /// <summary>The move in progress (G or gizmo), if any.</summary>
    public MoveOperation? Move { get; private set; }

    /// <summary>Gizmo handle under the mouse (for highlighting and the cursor).</summary>
    public GizmoHandle HotHandle { get; private set; }

    /// <summary>A move is in progress; global shortcuts should wait.</summary>
    public bool IsBusy => _interaction is Interaction.Grab or Interaction.GizmoDrag;

    /// <summary>The pointer should be captured (a drag is in progress).</summary>
    public bool WantsCapture => _interaction is Interaction.Orbit or Interaction.Pan or Interaction.GizmoDrag
        or Interaction.PendingSelect or Interaction.BoxSelect;

    /// <summary>The box being dragged out for box select, corner to corner, or null.</summary>
    public (Vector2 From, Vector2 To)? SelectionBox => _interaction == Interaction.BoxSelect ? (_pressPosition, _mouse) : null;

    /// <summary>The move gizmo to draw, if any: pivot, size in metres, highlighted handle.</summary>
    public (Vector3 Pivot, float Size, GizmoHandle Hot)? Gizmo
    {
        get
        {
            if (_editor?.Scene.SelectionPivot() is not { } pivot) return null;
            bool show = (_tool == ViewportTool.Move || _interaction == Interaction.GizmoDrag) && _interaction != Interaction.Grab;
            if (!show) return null;
            var hot = _interaction == Interaction.GizmoDrag
                ? Move?.Axis is { } a ? (GizmoHandle)(a + 1) : GizmoHandle.Center
                : HotHandle;
            return (pivot, MoveGizmo.WorldSize(Camera, pivot, Size.Y), hot);
        }
    }

    /// <summary>The axis line to draw while a move is held to an axis.</summary>
    public (Vector3 Through, int Axis)? ConstraintLine => Move is { Axis: { } axis } m ? (m.Pivot, axis) : null;

    // ----- Commands ----------------------------------------------------------------------

    /// <summary>Numpad .: frame the selection (everything if nothing is selected).</summary>
    public void FrameSelected() => Frame(_editor?.Scene.Selected.Count > 0 ? _editor.Scene.Selected : null);

    /// <summary>Home: frame every visible object.</summary>
    public void FrameAll() => Frame(null);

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
    public void ViewTop(bool opposite = false) => ViewFrom(0f, opposite ? -OrbitCamera.PitchLimit : OrbitCamera.PitchLimit, opposite ? "Bottom" : "Top");

    /// <summary>Numpad 5: perspective ↔ orthographic.</summary>
    public void ToggleOrthographic()
    {
        Camera.Orthographic = !Camera.Orthographic;
        _autoOrtho = false;
        var side = _viewName.Split(' ')[0];
        SetViewName($"{side} {(Camera.Orthographic ? "Orthographic" : "Perspective")}");
        Invalidate();
    }

    /// <summary>Start a G move of the selection, following the mouse.</summary>
    public void BeginGrab()
    {
        if (_editor is null || IsBusy || _editor.Scene.Selected.Count == 0) return;
        _interaction = Interaction.None; // abandon orbit / pan / a pending click
        Move = new MoveOperation(_editor.Scene, MouseRay, Camera.Forward, followCursor: true);
        _typed = "";
        _interaction = Interaction.Grab;
        ReportMoveStatus();
        Invalidate();
    }

    // ----- Pointer -----------------------------------------------------------------------

    private PointerButton SelectButton => SelectWithRight ? PointerButton.Right : PointerButton.Left;

    public void PointerDown(Vector2 position, PointerButton button, InputModifiers mods)
    {
        _mouse = position;
        _ctrlDown = mods.HasFlag(InputModifiers.Ctrl);

        // While grabbing: left confirms, right cancels, middle picks an axis (whatever the select button).
        if (_interaction == Interaction.Grab)
        {
            switch (button)
            {
                case PointerButton.Left: FinishMove(commit: true); break;
                case PointerButton.Right: FinishMove(commit: false); break;
                case PointerButton.Middle:
                    _axisPicking = true;
                    _axisPickMoved = false;
                    _axisPickStart = position;
                    break;
            }
            return;
        }
        if (_interaction == Interaction.GizmoDrag)
        {
            if (button == PointerButton.Right) FinishMove(commit: false);
            return;
        }
        if (_interaction != Interaction.None) return;

        if (button == PointerButton.Middle || (button == PointerButton.Left && mods.HasFlag(InputModifiers.Alt)))
        {
            _interaction = mods.HasFlag(InputModifiers.Shift) ? Interaction.Pan : Interaction.Orbit;
            return;
        }
        if (_editor is null) return;

        // Move tool: the gizmo is always on the left button.
        if (button == PointerButton.Left && _tool == ViewportTool.Move && _editor.Scene.SelectionPivot() is { } pivot)
        {
            var handle = MoveGizmo.HitTest(Camera, pivot, position, Size.X, Size.Y);
            if (handle != GizmoHandle.None)
            {
                Move = new MoveOperation(_editor.Scene, MouseRay, Camera.Forward, MoveGizmo.AxisIndex(handle));
                _interaction = Interaction.GizmoDrag;
                ReportMoveStatus();
                Invalidate();
                return;
            }
        }

        // The select button: a click selects, a drag box-selects. Decided once the mouse moves or lifts.
        if (button == SelectButton)
        {
            _interaction = Interaction.PendingSelect;
            _pressPosition = position;
            _pressMods = mods;
        }
    }

    public void PointerMove(Vector2 position, InputModifiers mods)
    {
        var delta = position - _mouse;
        _mouse = position;
        _ctrlDown = mods.HasFlag(InputModifiers.Ctrl);

        switch (_interaction)
        {
            case Interaction.Orbit:
                Camera.Orbit(delta.X, delta.Y);
                LeaveNamedView();
                Invalidate();
                break;
            case Interaction.Pan:
                Camera.Pan(delta.X, delta.Y, Size.Y);
                Invalidate();
                break;
            case Interaction.Grab or Interaction.GizmoDrag:
                if (_axisPicking) PickAxisFromMiddleDrag();
                Move!.Update(MouseRay, Snap); // the scene change triggers the redraw
                ReportMoveStatus();
                break;
            case Interaction.PendingSelect when Vector2.Distance(position, _pressPosition) > DragThreshold:
                _interaction = Interaction.BoxSelect;
                Invalidate();
                break;
            case Interaction.BoxSelect:
                Invalidate();
                break;
            case Interaction.None:
                UpdateHotHandle();
                break;
        }
    }

    public void PointerUp(Vector2 position, PointerButton button)
    {
        _mouse = position;
        if (button == PointerButton.Middle && _axisPicking)
        {
            _axisPicking = false;
            if (!_axisPickMoved && Move is not null) // a middle click frees the axis
            {
                Move.Free();
                Move.Update(MouseRay, Snap);
                ReportMoveStatus();
                Invalidate();
            }
            return;
        }

        switch (_interaction)
        {
            case Interaction.Orbit or Interaction.Pan:
                _interaction = Interaction.None;
                break;
            case Interaction.GizmoDrag when button == PointerButton.Left:
                FinishMove(commit: true);
                break;
            case Interaction.PendingSelect when button == SelectButton:
                _interaction = Interaction.None;
                ClickSelect(_pressPosition, _pressMods);
                break;
            case Interaction.BoxSelect when button == SelectButton:
                _interaction = Interaction.None;
                BoxSelect(_pressPosition, position, _pressMods);
                Invalidate();
                break;
        }
    }

    /// <summary>The UI lost the pointer (e.g. window deactivated) mid-drag.</summary>
    public void CaptureLost()
    {
        _axisPicking = false;
        switch (_interaction)
        {
            case Interaction.Orbit or Interaction.Pan or Interaction.PendingSelect or Interaction.BoxSelect:
                _interaction = Interaction.None;
                Invalidate();
                break;
            case Interaction.GizmoDrag:
                FinishMove(commit: true);
                break;
        }
    }

    public void Wheel(float steps)
    {
        Camera.Zoom(steps);
        Move?.Update(MouseRay, Snap);
        Invalidate();
    }

    private void ClickSelect(Vector2 position, InputModifiers mods)
    {
        var scene = _editor!.Scene;
        bool shift = mods.HasFlag(InputModifiers.Shift);
        if (scene.Pick(RayAt(position)) is { } hit)
        {
            if (shift) scene.ToggleSelect(hit.Object);
            else scene.Select(hit.Object);
        }
        else if (!shift)
        {
            scene.ClearSelection();
        }
    }

    private void BoxSelect(Vector2 from, Vector2 to, InputModifiers mods)
    {
        var scene = _editor!.Scene;
        var inBox = scene.Objects.Where(o => o.Visible && ScreenRect.Touches(o, Camera, from, to, Size)).ToList();
        IEnumerable<SceneObject> result =
            mods.HasFlag(InputModifiers.Ctrl) ? scene.Selected.Except(inBox)
            : mods.HasFlag(InputModifiers.Shift) ? scene.Selected.Union(inBox)
            : inBox;
        var list = result.ToList();
        var active = scene.Active is { } a && list.Contains(a) ? a : inBox.LastOrDefault(list.Contains);
        scene.SetSelection(list, active);
    }

    /// <summary>
    /// Holding the middle button during G and moving towards an axis picks it: the axis whose
    /// on-screen direction from the pivot best matches the mouse movement.
    /// </summary>
    private void PickAxisFromMiddleDrag()
    {
        var moved = _mouse - _axisPickStart;
        if (moved.Length() < 12f || Move is null) return;
        _axisPickMoved = true;
        if (Camera.WorldToScreen(Move.Pivot, Size.X, Size.Y) is not { } origin) return;

        var dir = Vector2.Normalize(moved);
        int best = 0;
        float bestScore = -1;
        for (int axis = 0; axis < 3; axis++)
        {
            if (Camera.WorldToScreen(Move.Pivot + MoveOperation.AxisVector(axis), Size.X, Size.Y) is not { } tip) continue;
            var onScreen = tip - origin;
            if (onScreen.LengthSquared() < 1e-4f) continue; // pointing straight at us
            float score = MathF.Abs(Vector2.Dot(dir, Vector2.Normalize(onScreen)));
            if (score > bestScore) { bestScore = score; best = axis; }
        }
        Move.SetAxis(best);
    }

    // ----- Keyboard ----------------------------------------------------------------------

    /// <summary>Returns true if the key was used.</summary>
    public bool KeyDown(ViewportKey key, InputModifiers mods)
    {
        _ctrlDown = mods.HasFlag(InputModifiers.Ctrl) || key == ViewportKey.Ctrl;
        if (key == ViewportKey.F1) { HelpRequested?.Invoke(); return true; }
        if (_editor is null) return false;
        if (IsBusy) return MoveKey(key, mods);

        bool none = mods == InputModifiers.None;
        bool shift = mods == InputModifiers.Shift;
        bool alt = mods == InputModifiers.Alt;
        bool ctrl = mods.HasFlag(InputModifiers.Ctrl);

        switch (key)
        {
            case ViewportKey.G when none: BeginGrab(); return true;
            case ViewportKey.G when alt: _editor.ClearLocation(); return true;
            case ViewportKey.A when shift: AddMenuRequested?.Invoke(_mouse); return true;
            case ViewportKey.A when none: _editor.Scene.SelectAll(); return true;
            case ViewportKey.A when alt: _editor.Scene.ClearSelection(); return true;
            case ViewportKey.I when mods == InputModifiers.Ctrl: _editor.Scene.InvertSelection(); return true;
            case ViewportKey.D when shift:
                if (_editor.DuplicateSelected().Count > 0) BeginGrab();
                return true;
            case ViewportKey.X or ViewportKey.Delete when none: _editor.DeleteSelected(); return true;
            case ViewportKey.H when none: _editor.HideSelected(); return true;
            case ViewportKey.H when alt: _editor.RevealAll(); return true;
            case ViewportKey.H when shift: _editor.HideUnselected(); return true;
            case ViewportKey.F2: RenameRequested?.Invoke(); return true;
            case ViewportKey.Home: FrameAll(); return true;
            case ViewportKey.NumpadDecimal: FrameSelected(); return true;
            case ViewportKey.Numpad1: ViewFront(ctrl); return true;
            case ViewportKey.Numpad3: ViewRight(ctrl); return true;
            case ViewportKey.Numpad7: ViewTop(ctrl); return true;
            case ViewportKey.Numpad5: ToggleOrthographic(); return true;
            default: return false;
        }
    }

    public void KeyUp(ViewportKey key, InputModifiers mods)
    {
        bool ctrl = mods.HasFlag(InputModifiers.Ctrl) && key != ViewportKey.Ctrl;
        if (ctrl == _ctrlDown) return;
        _ctrlDown = ctrl;
        if (Move is null) return;
        Move.Update(MouseRay, Snap);
        ReportMoveStatus();
    }

    private bool MoveKey(ViewportKey key, InputModifiers mods)
    {
        bool shift = mods.HasFlag(InputModifiers.Shift);
        switch (key)
        {
            case ViewportKey.X or ViewportKey.Y or ViewportKey.Z:
                int axis = key - ViewportKey.X;
                if (shift) Move!.TogglePlane(axis);
                else Move!.ToggleAxis(axis);
                break;
            case ViewportKey.Ctrl:
                Move!.Update(MouseRay, Snap);
                break;
            case ViewportKey.Backspace:
                if (_typed.Length == 0) return true;
                _typed = _typed[..^1];
                ApplyTyped();
                break;
            case ViewportKey.Minus or ViewportKey.NumpadMinus:
                _typed = _typed.StartsWith('-') ? _typed[1..] : "-" + _typed; // Blender: minus flips the sign
                ApplyTyped();
                break;
            case ViewportKey.Period or ViewportKey.NumpadDecimal:
                if (_typed.Contains('.')) return true;
                _typed += _typed.TrimStart('-').Length == 0 ? "0." : ".";
                ApplyTyped();
                break;
            case >= ViewportKey.D0 and <= ViewportKey.D9:
                _typed += (char)('0' + (key - ViewportKey.D0));
                ApplyTyped();
                break;
            case >= ViewportKey.Numpad0 and <= ViewportKey.Numpad9:
                _typed += (char)('0' + (key - ViewportKey.Numpad0));
                ApplyTyped();
                break;
            case ViewportKey.Enter or ViewportKey.Space: FinishMove(commit: true); return true;
            case ViewportKey.Escape: FinishMove(commit: false); return true;
            default: return false;
        }
        ReportMoveStatus();
        Invalidate();
        return true;
    }

    private void ApplyTyped()
    {
        float? value = float.TryParse(_typed.TrimEnd('.'), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : null;
        Move!.SetTyped(value);
        if (value is null) Move.Update(MouseRay, Snap); // typing cleared: back to the mouse
    }

    // ----- Internals ---------------------------------------------------------------------

    private Ray MouseRay => RayAt(_mouse);

    private Ray RayAt(Vector2 p) => Camera.ScreenRay(p.X, p.Y, MathF.Max(Size.X, 1), MathF.Max(Size.Y, 1));

    private float? Snap => _ctrlDown ? SnapStep : null;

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

    private void OnSceneChanged(SceneChange change)
    {
        // Something outside the viewport (the outliner) changed the objects: a move in progress
        // would now be moving the wrong things, so drop it.
        if (IsBusy && change.HasFlag(SceneChange.Objects)) CancelInteraction();
        Invalidate();
    }

    private void CancelInteraction()
    {
        if (Move is not null) FinishMove(commit: false);
        _interaction = Interaction.None;
    }

    private void FinishMove(bool commit)
    {
        if (Move is null || _editor is null) return;
        var move = Move;
        Move = null;
        _interaction = Interaction.None;
        _axisPicking = false;
        _typed = "";
        if (commit) move.Commit(_editor.Undo);
        else move.Cancel();
        StatusChanged?.Invoke(null);
        UpdateHotHandle();
        Invalidate();
    }

    private void UpdateHotHandle()
    {
        var hot = GizmoHandle.None;
        if (_tool == ViewportTool.Move && _editor?.Scene.SelectionPivot() is { } pivot)
            hot = MoveGizmo.HitTest(Camera, pivot, _mouse, Size.X, Size.Y);
        if (hot == HotHandle) return;
        HotHandle = hot;
        Invalidate();
    }

    private void ReportMoveStatus()
    {
        if (Move is null) return;
        var d = Move.Delta;
        static string F(float v) => v.ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture);
        string[] names = ["X", "Y", "Z"];
        string amount = Move.Constraint switch
        {
            MoveConstraint.Axis when _typed.Length > 0 => $"along {names[Move.ConstraintAxis]}   [{_typed}|] m",
            MoveConstraint.Axis => $"along {names[Move.ConstraintAxis]}   {F(d[Move.ConstraintAxis])} m",
            MoveConstraint.Plane => $"in the {string.Concat(names.Where((_, i) => i != Move.ConstraintAxis))} plane   " +
                                    $"X {F(d.X)}   Y {F(d.Y)}   Z {F(d.Z)} m",
            _ => $"X {F(d.X)}   Y {F(d.Y)}   Z {F(d.Z)} m",
        };
        string keys = _interaction == Interaction.Grab
            ? "X/Y/Z: axis   ·   Shift+X/Y/Z: plane   ·   middle drag: pick axis   ·   type: metres   ·   Ctrl: 0.1 m steps   ·   Left/Enter: done   ·   Right/Esc: cancel"
            : "Ctrl: 0.1 m steps   ·   Right-click: cancel";
        StatusChanged?.Invoke($"Move {amount}{(_ctrlDown ? "  (steps)" : "")}      {keys}");
    }

    private void Invalidate() => Invalidated?.Invoke();
}
