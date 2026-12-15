using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.OpenGL;
using Avalonia.OpenGL.Controls;
using Avalonia.Rendering;
using Monolith.Core.Editing;
using Monolith.Rendering;

namespace Monolith.App.Viewport;

/// <summary>
/// The 3D viewport as an Avalonia control: a thin adapter. Input is translated and passed to
/// <see cref="ViewportController"/> (which holds all the behaviour, toolkit-free and tested);
/// drawing is done by <see cref="ViewportRenderer"/>.
///
/// The frame to draw is built on the UI thread whenever something changes and handed to the
/// GL callback as a whole, so the renderer never reads the scene while it's being edited.
///
/// Implements <see cref="ICustomHitTest"/> because Avalonia only treats areas it drew itself as
/// clickable; the OpenGL image doesn't count, so without this every click fell through to the
/// panel behind the viewport.
/// </summary>
public sealed class ViewportControl : OpenGlControlBase, ICustomHitTest
{
    private ViewportRenderer? _renderer;
    private volatile FrameDescription? _frame;
    private bool _showGrid = true;
    private ShadingMode _shading = ShadingMode.Solid;

    public ViewportControl()
    {
        Focusable = true;
        ClipToBounds = true;
        Controller.Invalidated += Invalidate;
        Controller.StatusChanged += s => StatusChanged?.Invoke(s);
    }

    public ViewportController Controller { get; } = new();

    /// <summary>Raised once the GL context is up, with a description of the driver.</summary>
    public event Action<string>? RendererReady;

    /// <summary>Raised if the viewport fails to initialise (old driver, missing GL features).</summary>
    public event Action<Exception>? RendererFailed;

    /// <summary>Hint text for what the current interaction is doing; null = default hints.</summary>
    public event Action<string?>? StatusChanged;

    /// <summary>The box-select rectangle changed (null = none), in this control's coordinates.</summary>
    public event Action<Rect?>? SelectionBoxChanged;

    public Editor? Editor
    {
        get => Controller.Editor;
        set => Controller.Editor = value;
    }

    public bool ShowGrid
    {
        get => _showGrid;
        set { _showGrid = value; Invalidate(); }
    }

    public ShadingMode Shading
    {
        get => _shading;
        set { _shading = value; Invalidate(); }
    }

    // ----- Rendering ---------------------------------------------------------------------

    private void Invalidate()
    {
        Cursor = Controller.HotHandle != GizmoHandle.None ? new Cursor(StandardCursorType.SizeAll) : Cursor.Default;
        SelectionBoxChanged?.Invoke(Controller.SelectionBox is { } box
            ? new Rect(new Point(box.From.X, box.From.Y), new Point(box.To.X, box.To.Y)).Normalize()
            : null);
        _frame = BuildFrame();
        RequestNextFrameRendering();
    }

    private FrameDescription BuildFrame()
    {
        var items = new List<RenderItem>();
        if (Controller.Editor is { } editor)
        {
            var scene = editor.Scene;
            foreach (var o in scene.Objects)
            {
                if (!o.Visible) continue;
                bool selected = scene.IsSelected(o);
                var state = selected && o == scene.Active ? SelectionState.Active
                    : selected ? SelectionState.Selected
                    : SelectionState.None;
                items.Add(new RenderItem(o.Mesh, o.Transform.Matrix, state));
            }
        }

        GizmoDraw? gizmo = Controller.Gizmo is { } g ? new GizmoDraw(g.Kind, g.Pivot, g.Size, g.Hot) : null;
        return new FrameDescription(items, Controller.Camera.Clone(), gizmo, Controller.GuideLines,
            Controller.Editor?.Scene.Cursor, (float)Math.Max(Bounds.Height, 1));
    }

    protected override void OnOpenGlInit(GlInterface gl)
    {
        try
        {
            bool isGles = GlVersion.Type == GlProfileType.OpenGLES;
            _renderer = new ViewportRenderer(gl.GetProcAddress, isGles);
            RendererReady?.Invoke(_renderer.GlInfo);
        }
        catch (Exception ex)
        {
            _renderer = null;
            RendererFailed?.Invoke(ex);
        }
    }

    protected override void OnOpenGlDeinit(GlInterface gl)
    {
        _renderer?.Dispose();
        _renderer = null;
    }

    protected override void OnOpenGlRender(GlInterface gl, int fb)
    {
        if (_renderer is null || _frame is not { } frame) return;

        _renderer.ShowGrid = _showGrid;
        _renderer.Shading = _shading;

        // Bounds are in device-independent pixels; the framebuffer is in real pixels.
        double scale = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1.0;
        int width = Math.Max(1, (int)(Bounds.Width * scale));
        int height = Math.Max(1, (int)(Bounds.Height * scale));
        _renderer.Render((uint)fb, width, height, frame);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BoundsProperty)
        {
            Controller.Size = new Vector2((float)Bounds.Width, (float)Bounds.Height);
            Invalidate();
        }
    }

    // ----- Input translation -------------------------------------------------------------

    /// <summary>The whole viewport rectangle receives the pointer.</summary>
    public bool HitTest(Point point) => new Rect(Bounds.Size).Contains(point);

    private static Vector2 V(Point p) => new((float)p.X, (float)p.Y);

    private static InputModifiers Mods(KeyModifiers m) =>
        (m.HasFlag(KeyModifiers.Shift) ? InputModifiers.Shift : 0) |
        (m.HasFlag(KeyModifiers.Control) ? InputModifiers.Ctrl : 0) |
        (m.HasFlag(KeyModifiers.Alt) ? InputModifiers.Alt : 0);

    private static ViewportKey MapKey(Key key) => key switch
    {
        >= Key.A and <= Key.Z => Enum.TryParse(key.ToString(), out ViewportKey letter) ? letter : ViewportKey.Other,
        Key.Delete => ViewportKey.Delete,
        Key.Back => ViewportKey.Backspace,
        Key.Enter => ViewportKey.Enter, // Key.Return is the same value
        Key.Space => ViewportKey.Space,
        Key.Escape => ViewportKey.Escape,
        Key.Tab => ViewportKey.Tab,
        Key.Home => ViewportKey.Home,
        Key.F1 => ViewportKey.F1,
        Key.F2 => ViewportKey.F2,
        Key.LeftCtrl or Key.RightCtrl => ViewportKey.Ctrl,
        Key.LeftShift or Key.RightShift => ViewportKey.Shift,
        >= Key.D0 and <= Key.D9 => ViewportKey.D0 + (key - Key.D0),
        Key.OemPeriod => ViewportKey.Period,
        Key.OemMinus => ViewportKey.Minus,
        >= Key.NumPad0 and <= Key.NumPad9 => ViewportKey.Numpad0 + (key - Key.NumPad0),
        Key.Decimal => ViewportKey.NumpadDecimal,
        Key.Subtract => ViewportKey.NumpadMinus,
        Key.Add => ViewportKey.NumpadPlus,
        _ => ViewportKey.Other,
    };

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        HandlePointer(e);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        HandlePointer(e);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        HandlePointer(e);
    }

    /// <summary>
    /// All three pointer events come through here. Avalonia only raises Pressed for the first
    /// button down and Released for the last one up; a second button pressed meanwhile (the right
    /// one to cancel a left drag, say) arrives as a Moved event, and only the update kind tells.
    /// </summary>
    private void HandlePointer(PointerEventArgs e)
    {
        var point = e.GetCurrentPoint(this);
        var at = V(point.Position);
        var mods = Mods(e.KeyModifiers);
        switch (point.Properties.PointerUpdateKind)
        {
            case PointerUpdateKind.LeftButtonPressed: Controller.PointerDown(at, PointerButton.Left, mods); break;
            case PointerUpdateKind.MiddleButtonPressed: Controller.PointerDown(at, PointerButton.Middle, mods); break;
            case PointerUpdateKind.RightButtonPressed: Controller.PointerDown(at, PointerButton.Right, mods); break;
            case PointerUpdateKind.LeftButtonReleased: Controller.PointerUp(at, PointerButton.Left); break;
            case PointerUpdateKind.MiddleButtonReleased: Controller.PointerUp(at, PointerButton.Middle); break;
            case PointerUpdateKind.RightButtonReleased: Controller.PointerUp(at, PointerButton.Right); break;
            default: Controller.PointerMove(at, mods); break;
        }
        if (Controller.WantsCapture && e.Pointer.Captured != this) e.Pointer.Capture(this);
        else if (!Controller.WantsCapture && e.Pointer.Captured == this && e is PointerReleasedEventArgs) e.Pointer.Capture(null);
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        Controller.CaptureLost();
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        Controller.Wheel((float)e.Delta.Y);
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (Controller.KeyDown(MapKey(e.Key), Mods(e.KeyModifiers))) e.Handled = true;
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        Controller.KeyUp(MapKey(e.Key), Mods(e.KeyModifiers));
    }
}
