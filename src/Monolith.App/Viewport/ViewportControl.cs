using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.OpenGL;
using Avalonia.OpenGL.Controls;
using Monolith.Core.Geometry;
using Monolith.Core.Scene;
using Monolith.Rendering;

namespace Monolith.App.Viewport;

/// <summary>
/// The 3D viewport as an Avalonia control. All drawing is delegated to
/// <see cref="ViewportRenderer"/>; this class only bridges Avalonia's GL context and
/// turns mouse/keyboard input into camera moves.
///
/// Controls (Blender-style):
///   Middle drag / Alt + left drag ........ orbit
///   Shift + middle drag .................. pan
///   Wheel ................................ zoom
///   Home / F / Numpad . .................. frame the model
///   Numpad 1 / 3 / 7 (Ctrl = opposite) ... front / right / top
/// </summary>
public sealed class ViewportControl : OpenGlControlBase
{
    private enum DragMode { None, Orbit, Pan }

    private readonly OrbitCamera _camera = new();
    private ViewportRenderer? _renderer;
    private Mesh? _mesh;
    private Matrix4x4 _model = Matrix4x4.Identity;
    private bool _meshDirty;

    private bool _showGrid = true;
    private ShadingMode _shading = ShadingMode.Solid;

    private DragMode _drag;
    private Point _lastPointer;

    /// <summary>Raised once the GL context is up, with a description of the driver.</summary>
    public event Action<string>? RendererReady;

    /// <summary>Raised if the viewport fails to initialise (old driver, missing GL features).</summary>
    public event Action<Exception>? RendererFailed;

    public ViewportControl()
    {
        Focusable = true;
        ClipToBounds = true;
    }

    public void ShowMesh(Mesh mesh, Matrix4x4 model)
    {
        _mesh = mesh;
        _model = model;
        _meshDirty = true;
        FrameModel();
    }

    public bool ShowGrid
    {
        get => _showGrid;
        set { _showGrid = value; RequestNextFrameRendering(); }
    }

    public ShadingMode Shading
    {
        get => _shading;
        set { _shading = value; RequestNextFrameRendering(); }
    }

    public void FrameModel()
    {
        if (_mesh is null) return;
        var (min, max) = _mesh.Bounds();
        _camera.Frame(Vector3.Transform(min, _model), Vector3.Transform(max, _model));
        RequestNextFrameRendering();
    }

    public void ViewFrom(float yaw, float pitch)
    {
        _camera.Yaw = yaw;
        _camera.Pitch = pitch;
        RequestNextFrameRendering();
    }

    protected override void OnOpenGlInit(GlInterface gl)
    {
        try
        {
            bool isGles = GlVersion.Type == GlProfileType.OpenGLES;
            _renderer = new ViewportRenderer(gl.GetProcAddress, isGles);
            _meshDirty = true;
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
        if (_renderer is null) return;

        if (_meshDirty && _mesh is not null)
        {
            _renderer.SetMesh(_mesh, _model);
            _meshDirty = false;
        }

        _renderer.ShowGrid = _showGrid;
        _renderer.Shading = _shading;

        // Bounds are in device-independent pixels; the framebuffer is in real pixels.
        double scale = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1.0;
        int width = Math.Max(1, (int)(Bounds.Width * scale));
        int height = Math.Max(1, (int)(Bounds.Height * scale));
        _renderer.Render((uint)fb, width, height, _camera);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BoundsProperty) RequestNextFrameRendering();
    }

    // ----- Input -------------------------------------------------------------------------

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        var props = e.GetCurrentPoint(this).Properties;
        bool orbitButton = props.IsMiddleButtonPressed
                           || (props.IsLeftButtonPressed && e.KeyModifiers.HasFlag(KeyModifiers.Alt));
        if (!orbitButton) return;

        _drag = e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? DragMode.Pan : DragMode.Orbit;
        _lastPointer = e.GetPosition(this);
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_drag == DragMode.None) return;

        var p = e.GetPosition(this);
        var d = p - _lastPointer;
        _lastPointer = p;

        if (_drag == DragMode.Orbit) _camera.Orbit((float)d.X, (float)d.Y);
        else _camera.Pan((float)d.X, (float)d.Y, (float)Bounds.Height);

        RequestNextFrameRendering();
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_drag == DragMode.None) return;
        _drag = DragMode.None;
        e.Pointer.Capture(null);
        e.Handled = true;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _drag = DragMode.None;
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        _camera.Zoom((float)e.Delta.Y);
        RequestNextFrameRendering();
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        bool opposite = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        const float half = MathF.PI / 2f;

        switch (e.Key)
        {
            case Key.Home or Key.F or Key.Decimal:
                FrameModel();
                break;
            case Key.NumPad1: // front: looking from +Z
                ViewFrom(opposite ? MathF.PI : 0f, 0f);
                break;
            case Key.NumPad3: // right: looking from +X
                ViewFrom(opposite ? -half : half, 0f);
                break;
            case Key.NumPad7: // top
                ViewFrom(0f, opposite ? -1.55f : 1.55f);
                break;
            default:
                return;
        }
        e.Handled = true;
    }
}
