using System.Numerics;
using Monolith.Core.Editing;
using Monolith.Core.Geometry;
using Monolith.Core.Mathematics;
using Monolith.Core.Scenes;
using Silk.NET.OpenGL;

namespace Monolith.Rendering;

public enum ShadingMode { Wireframe, Solid }

public enum SelectionState { None, Selected, Active }

/// <summary>One object to draw this frame.</summary>
public readonly record struct RenderItem(Mesh Mesh, Matrix4x4 World, SelectionState Selection);

/// <summary>The gizmo, if shown: which one, where, how big (metres), and which handle is highlighted.</summary>
public readonly record struct GizmoDraw(TransformKind Kind, Vector3 Pivot, float Size, GizmoHandle Hot);

/// <summary>
/// Everything the renderer needs for one frame. Built by the host from the scene.
/// ViewportHeight is in the host's units (not pixels), for things with a fixed size on screen.
/// </summary>
public sealed record FrameDescription(
    IReadOnlyList<RenderItem> Items,
    OrbitCamera Camera,
    GizmoDraw? Gizmo = null,
    IReadOnlyList<GuideLine>? GuideLines = null,
    Vector3? Cursor = null,
    float ViewportHeight = 1f);

/// <summary>
/// Draws one 3D viewport: gradient background, meshes (solid + edge overlay, tinted when
/// selected), the ground grid, and the transform gizmo on top. Knows nothing about Avalonia: the
/// host hands it a GL loader and a framebuffer to present into.
///
/// Must be created, used and disposed on the thread that owns the GL context.
/// </summary>
public sealed class ViewportRenderer : IDisposable
{
    private static readonly Vector3 BackgroundTop = new(0.11f, 0.10f, 0.17f);
    private static readonly Vector3 BackgroundBottom = new(0.05f, 0.05f, 0.08f);
    private static readonly Vector3 MeshColor = new(0.72f, 0.71f, 0.76f);
    private static readonly Vector3 SelectedTint = new(0.66f, 0.55f, 0.98f);
    private static readonly Vector4 EdgeColor = new(0.07f, 0.06f, 0.10f, 1f);
    private static readonly Vector4 WireColor = new(0.62f, 0.60f, 0.70f, 1f);
    private static readonly Vector4 SelectedEdgeColor = new(0.55f, 0.36f, 0.96f, 1f);
    private static readonly Vector4 ActiveEdgeColor = new(0.86f, 0.77f, 1.00f, 1f);
    private static readonly Vector4 GizmoHotColor = new(1.00f, 0.86f, 0.45f, 1f);

    internal static readonly Vector4[] AxisColors =
    [
        new(0.95f, 0.33f, 0.40f, 1f), // X red
        new(0.45f, 0.85f, 0.35f, 1f), // Y green
        new(0.35f, 0.55f, 0.98f, 1f), // Z blue
    ];

    private readonly GL _gl;
    private readonly ShaderProgram _background, _mesh, _lines;
    private readonly uint _emptyVao;
    private readonly GpuLines _grid;
    private readonly GpuLines[] _moveArrows, _rotateRings, _scaleHandles;
    private readonly GpuLines _moveCenter, _rotateViewRing, _rotateOccluder, _scaleRing;
    private readonly GpuLines _cursorRing, _cursorCross;
    private readonly GpuLines[] _axisLines;
    private readonly OffscreenTarget _target;

    // Meshes are uploaded once and shared by every object that uses them.
    private readonly Dictionary<Mesh, GpuMesh> _gpuMeshes = new(ReferenceEqualityComparer.Instance);

    public string GlInfo { get; }

    /// <summary>Draw the ground grid and axis lines.</summary>
    public bool ShowGrid { get; set; } = true;

    /// <summary>How meshes are drawn: solid shaded with edges, or edges only.</summary>
    public ShadingMode Shading { get; set; } = ShadingMode.Solid;

    public ViewportRenderer(Func<string, nint> getProcAddress, bool isGles)
    {
        _gl = GL.GetApi(getProcAddress);
        GlInfo = $"{_gl.GetStringS(StringName.Version)} · {_gl.GetStringS(StringName.Renderer)}";

        _background = new ShaderProgram(_gl, isGles, Shaders.BackgroundVertex, Shaders.BackgroundFragment);
        _mesh = new ShaderProgram(_gl, isGles, Shaders.MeshVertex, Shaders.MeshFragment);
        _lines = new ShaderProgram(_gl, isGles, Shaders.LineVertex, Shaders.LineFragment);
        _emptyVao = _gl.GenVertexArray(); // core profiles refuse to draw with no VAO bound
        _grid = new GpuLines(_gl, BuildGrid(halfExtent: 50, spacing: 1f));

        var white = new Vector4(0.95f, 0.94f, 1f, 1f);
        GpuLines Shape(LineVertex[] triangles) => new(_gl, triangles, PrimitiveType.Triangles);
        GpuLines[] PerAxis(Func<Vector3, Vector4, LineVertex[]> build) =>
            [.. Enumerable.Range(0, 3).Select(a => Shape(build(TransformOperation.AxisVector(a), AxisColors[a])))];
        _moveArrows = PerAxis(GizmoGeometry.Arrow);
        _moveCenter = Shape(GizmoGeometry.Box(TransformGizmo.CenterHalfSize, white));
        _rotateRings = PerAxis((axis, color) => GizmoGeometry.Ring(axis, TransformGizmo.AxisRingRadius, color));
        _rotateViewRing = Shape(GizmoGeometry.Ring(Vector3.UnitZ, TransformGizmo.ViewRingRadius, white));
        _rotateOccluder = Shape(GizmoGeometry.RingOccluder());
        _scaleHandles = PerAxis(GizmoGeometry.ScaleHandle);
        _scaleRing = Shape(GizmoGeometry.Ring(Vector3.UnitZ, TransformGizmo.ScaleRingRadius, white));
        _cursorRing = Shape(GizmoGeometry.CursorRing());
        _cursorCross = new GpuLines(_gl, GizmoGeometry.CursorCross());
        _axisLines = [.. Enumerable.Range(0, 3).Select(a =>
        {
            var dir = TransformOperation.AxisVector(a) * 1000f;
            var c = AxisColors[a] with { W = 0.8f };
            return new GpuLines(_gl, [new LineVertex(-dir, c), new LineVertex(dir, c)]);
        })];

        int maxSamples = _gl.GetInteger(GLEnum.MaxSamples);
        _target = new OffscreenTarget(_gl, (uint)Math.Clamp(maxSamples, 0, 4));
    }

    public void Render(uint hostFramebuffer, int width, int height, FrameDescription frame)
    {
        if (width <= 0 || height <= 0) return;

        var camera = frame.Camera;
        _target.EnsureSize(width, height);
        _target.Bind();

        var viewProjection = camera.View * camera.Projection(width / (float)height);
        var cameraPosition = camera.Position;

        // 1. Background gradient (also clears colour).
        _gl.Disable(EnableCap.DepthTest);
        _gl.Disable(EnableCap.Blend);
        _gl.DepthMask(true);
        _gl.Clear(ClearBufferMask.DepthBufferBit);
        _background.Use();
        _background.Set("uTop", BackgroundTop);
        _background.Set("uBottom", BackgroundBottom);
        _gl.BindVertexArray(_emptyVao);
        _gl.DrawArrays(PrimitiveType.Triangles, 0, 3);

        _gl.Enable(EnableCap.DepthTest);
        _gl.DepthFunc(DepthFunction.Lequal);

        // 2. Meshes. Solid pass is pushed slightly back so the edge lines sit cleanly on top.
        if (Shading == ShadingMode.Solid)
        {
            _gl.Enable(EnableCap.PolygonOffsetFill);
            _gl.PolygonOffset(1f, 1f);
            _mesh.Use();
            _mesh.Set("uViewProjection", viewProjection);
            _mesh.Set("uCameraPosition", cameraPosition);
            foreach (var item in frame.Items)
            {
                _mesh.Set("uModel", item.World);
                _mesh.Set("uNormalMatrix", Normals.Matrix(item.World));
                _mesh.Set("uBaseColor", item.Selection == SelectionState.None
                    ? MeshColor
                    : Vector3.Lerp(MeshColor, SelectedTint, 0.35f));
                GpuMeshFor(item.Mesh).DrawTriangles();
            }
            _gl.Disable(EnableCap.PolygonOffsetFill);
        }

        BeginLines(viewProjection, cameraPosition, fadeStart: 1e6f, fadeEnd: 2e6f);
        foreach (var item in frame.Items)
        {
            _lines.Set("uModel", item.World);
            var color = item.Selection switch
            {
                SelectionState.Active => ActiveEdgeColor,
                SelectionState.Selected => SelectedEdgeColor,
                _ => Shading == ShadingMode.Solid ? EdgeColor : WireColor,
            };
            GpuMeshFor(item.Mesh).DrawEdges(color);
        }

        // 3. Grid, depth-tested but not depth-writing, so it only shows where it's in front
        //    of geometry and blends softly into the background.
        if (ShowGrid) DrawGrid(camera, viewProjection, cameraPosition);

        // 4. Overlays that must never be hidden by geometry.
        foreach (var line in frame.GuideLines ?? []) DrawGuideLine(line, viewProjection, cameraPosition);
        if (frame.Cursor is { } cursor) DrawCursor(cursor, camera, frame.ViewportHeight, viewProjection, cameraPosition);
        if (frame.Gizmo is { } gizmo) DrawGizmo(gizmo, camera, viewProjection, cameraPosition);

        _gl.BindVertexArray(0);
        ReleaseUnusedMeshes(frame.Items);
        _target.PresentTo(hostFramebuffer);
    }

    private GpuMesh GpuMeshFor(Mesh mesh)
    {
        if (!_gpuMeshes.TryGetValue(mesh, out var gpu))
            _gpuMeshes[mesh] = gpu = new GpuMesh(_gl, mesh);
        return gpu;
    }

    private void ReleaseUnusedMeshes(IReadOnlyList<RenderItem> items)
    {
        // Meshes of deleted objects stay cached while undo might bring them back; only trim
        // when the cache has grown well past what's on screen.
        if (_gpuMeshes.Count <= items.Count + 32) return;
        var used = items.Select(i => i.Mesh).ToHashSet(ReferenceEqualityComparer.Instance);
        foreach (var mesh in _gpuMeshes.Keys.Where(m => !used.Contains(m)).ToList())
        {
            _gpuMeshes[mesh].Dispose();
            _gpuMeshes.Remove(mesh);
        }
    }

    private void BeginLines(Matrix4x4 viewProjection, Vector3 cameraPosition, float fadeStart, float fadeEnd)
    {
        _lines.Use();
        _lines.Set("uViewProjection", viewProjection);
        _lines.Set("uCameraPosition", cameraPosition);
        _lines.Set("uFadeStart", fadeStart);
        _lines.Set("uFadeEnd", fadeEnd);
        _lines.Set("uTint", Vector4.Zero);
    }

    private void DrawGrid(OrbitCamera camera, Matrix4x4 viewProjection, Vector3 cameraPosition)
    {
        _gl.Enable(EnableCap.Blend);
        _gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        _gl.DepthMask(false);
        float fadeEnd = MathF.Max(camera.Distance * 4f, 20f);
        BeginLines(viewProjection, cameraPosition, fadeEnd * 0.25f, fadeEnd);
        _lines.Set("uModel", Matrix4x4.Identity);
        _grid.Draw();
        _gl.DepthMask(true);
        _gl.Disable(EnableCap.Blend);
    }

    private void DrawGuideLine(GuideLine line, Matrix4x4 viewProjection, Vector3 cameraPosition)
    {
        _gl.Disable(EnableCap.DepthTest);
        _gl.Enable(EnableCap.Blend);
        _gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        BeginLines(viewProjection, cameraPosition, 1e6f, 2e6f);
        // The stored line lies along a world axis; this row of the matrix points it where it should go.
        var d = line.Direction;
        var p = line.Through;
        var model = new Matrix4x4(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, p.X, p.Y, p.Z, 1);
        for (int i = 0; i < 3; i++) model[line.Axis, i] = d[i];
        _lines.Set("uModel", model);
        _axisLines[line.Axis].Draw();
        _gl.Disable(EnableCap.Blend);
        _gl.Enable(EnableCap.DepthTest);
    }

    /// <summary>The 3D cursor: always on top and always the same size on screen.</summary>
    private void DrawCursor(Vector3 cursor, OrbitCamera camera, float viewportHeight, Matrix4x4 viewProjection, Vector3 cameraPosition)
    {
        const float radiusOnScreen = 9f;
        _gl.Disable(EnableCap.DepthTest);
        BeginLines(viewProjection, cameraPosition, 1e6f, 2e6f);
        float size = camera.WorldSizeForPixels(cursor, radiusOnScreen, viewportHeight);
        var place = Matrix4x4.CreateScale(size) * Matrix4x4.CreateTranslation(cursor);
        _lines.Set("uModel", place);
        _cursorCross.Draw();
        _lines.Set("uModel", FacingViewer(camera) * place);
        _cursorRing.Draw();
        _gl.Enable(EnableCap.DepthTest);
    }

    /// <summary>Turns shapes that face +Z towards the viewer.</summary>
    private static Matrix4x4 FacingViewer(OrbitCamera camera)
    {
        var (right, up) = camera.ScreenAxes;
        var back = -camera.Forward;
        return new Matrix4x4(
            right.X, right.Y, right.Z, 0,
            up.X, up.Y, up.Z, 0,
            back.X, back.Y, back.Z, 0,
            0, 0, 0, 1);
    }

    private void DrawGizmo(GizmoDraw gizmo, OrbitCamera camera, Matrix4x4 viewProjection, Vector3 cameraPosition)
    {
        // Own depth range: parts hide each other correctly but nothing in the scene hides them.
        _gl.Clear(ClearBufferMask.DepthBufferBit);
        BeginLines(viewProjection, cameraPosition, 1e6f, 2e6f);

        var place = Matrix4x4.CreateScale(gizmo.Size) * Matrix4x4.CreateTranslation(gizmo.Pivot);
        var facing = FacingViewer(camera) * place; // for the white rings

        void Part(GpuLines part, GizmoHandle handle, Matrix4x4 model)
        {
            _lines.Set("uModel", model);
            _lines.Set("uTint", gizmo.Hot == handle ? GizmoHotColor : Vector4.Zero);
            part.Draw();
        }
        void AxisParts(GpuLines[] parts)
        {
            for (int a = 0; a < 3; a++) Part(parts[a], (GizmoHandle)(a + 1), place);
        }

        switch (gizmo.Kind)
        {
            case TransformKind.Move:
                AxisParts(_moveArrows);
                Part(_moveCenter, GizmoHandle.Center, place);
                break;

            case TransformKind.Rotate:
                _gl.ColorMask(false, false, false, false);
                Part(_rotateOccluder, GizmoHandle.None, place);
                _gl.ColorMask(true, true, true, true);
                for (int a = 0; a < 3; a++)
                    if (TransformGizmo.RingVisible(camera, gizmo.Pivot, a))
                        Part(_rotateRings[a], (GizmoHandle)(a + 1), place);
                Part(_rotateViewRing, GizmoHandle.Center, facing);
                break;

            case TransformKind.Scale:
                AxisParts(_scaleHandles);
                Part(_scaleRing, GizmoHandle.Center, facing);
                break;
        }
        _lines.Set("uTint", Vector4.Zero);
    }

    /// <summary>Ground grid on the floor (the XY plane), with the X axis in red and the Y axis in green, as in Blender.</summary>
    private static LineVertex[] BuildGrid(int halfExtent, float spacing)
    {
        var minor = new Vector4(1f, 1f, 1f, 0.06f);
        var major = new Vector4(1f, 1f, 1f, 0.13f);
        var xAxis = AxisColors[0] with { W = 0.9f };
        var yAxis = AxisColors[1] with { W = 0.9f };

        float e = halfExtent * spacing;
        var v = new List<LineVertex>();
        for (int i = -halfExtent; i <= halfExtent; i++)
        {
            float t = i * spacing;
            var color = i % 10 == 0 ? major : minor;
            // Line parallel to Y (constant X): it lies on the Y axis when i == 0.
            v.Add(new(new(t, -e, 0), i == 0 ? yAxis : color));
            v.Add(new(new(t, e, 0), i == 0 ? yAxis : color));
            // Line parallel to X (constant Y): it lies on the X axis when i == 0.
            v.Add(new(new(-e, t, 0), i == 0 ? xAxis : color));
            v.Add(new(new(e, t, 0), i == 0 ? xAxis : color));
        }
        return [.. v];
    }

    public void Dispose()
    {
        foreach (var gpu in _gpuMeshes.Values) gpu.Dispose();
        _gpuMeshes.Clear();
        _grid.Dispose();
        foreach (var part in (GpuLines[])[.. _moveArrows, .. _rotateRings, .. _scaleHandles, _moveCenter, _rotateViewRing, _rotateOccluder, _scaleRing, _cursorRing, _cursorCross])
            part.Dispose();
        foreach (var l in _axisLines) l.Dispose();
        _target.Dispose();
        _gl.DeleteVertexArray(_emptyVao);
        _background.Dispose();
        _mesh.Dispose();
        _lines.Dispose();
    }
}
