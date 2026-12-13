using System.Numerics;
using Monolith.Core.Geometry;
using Monolith.Core.Scene;
using Silk.NET.OpenGL;

namespace Monolith.Rendering;

public enum ShadingMode { Wireframe, Solid }

/// <summary>
/// Draws one 3D viewport: gradient background, the scene's meshes (solid + edge overlay)
/// and the ground grid. Knows nothing about Avalonia: the host hands it a GL loader and
/// a framebuffer to present into, so this can be reused for thumbnails or other UIs.
///
/// Must be created, used and disposed on the thread that owns the GL context.
/// </summary>
public sealed class ViewportRenderer : IDisposable
{
    private static readonly Vector3 BackgroundTop = new(0.11f, 0.10f, 0.17f);
    private static readonly Vector3 BackgroundBottom = new(0.05f, 0.05f, 0.08f);
    private static readonly Vector3 MeshColor = new(0.72f, 0.71f, 0.76f);
    private static readonly Vector4 EdgeColor = new(0.07f, 0.06f, 0.10f, 1f);
    private static readonly Vector4 WireColor = new(0.80f, 0.74f, 1.00f, 1f);

    private readonly GL _gl;
    private readonly ShaderProgram _background, _mesh, _lines;
    private readonly uint _emptyVao;
    private readonly GpuLines _grid;
    private readonly OffscreenTarget _target;

    private GpuMesh? _gpuMesh;
    private Matrix4x4 _model = Matrix4x4.Identity;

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

        int maxSamples = _gl.GetInteger(GLEnum.MaxSamples);
        _target = new OffscreenTarget(_gl, (uint)Math.Clamp(maxSamples, 0, 4));
    }

    public void SetMesh(Mesh mesh, Matrix4x4 model)
    {
        _gpuMesh?.Dispose();
        _gpuMesh = new GpuMesh(_gl, mesh);
        _model = model;
    }

    public void Render(uint hostFramebuffer, int width, int height, OrbitCamera camera)
    {
        if (width <= 0 || height <= 0) return;

        _target.EnsureSize(width, height);
        _target.Bind();

        var viewProjection = camera.View * camera.Projection(width / (float)height);
        var cameraPosition = camera.Position;

        // 1. Background gradient (also clears colour).
        _gl.Disable(EnableCap.DepthTest);
        _gl.Disable(EnableCap.Blend);
        _gl.Clear(ClearBufferMask.DepthBufferBit);
        _background.Use();
        _background.Set("uTop", BackgroundTop);
        _background.Set("uBottom", BackgroundBottom);
        _gl.BindVertexArray(_emptyVao);
        _gl.DrawArrays(PrimitiveType.Triangles, 0, 3);

        _gl.Enable(EnableCap.DepthTest);
        _gl.DepthFunc(DepthFunction.Lequal);

        // 2. Meshes: solid pass pushed slightly back so the edge lines sit cleanly on top.
        if (_gpuMesh is not null && Shading == ShadingMode.Solid)
        {
            _gl.Enable(EnableCap.PolygonOffsetFill);
            _gl.PolygonOffset(1f, 1f);
            _mesh.Use();
            _mesh.Set("uModel", _model);
            _mesh.Set("uViewProjection", viewProjection);
            _mesh.Set("uCameraPosition", cameraPosition);
            _mesh.Set("uBaseColor", MeshColor);
            _gpuMesh.DrawTriangles();
            _gl.Disable(EnableCap.PolygonOffsetFill);

        }

        if (_gpuMesh is not null)
        {
            _lines.Use();
            _lines.Set("uModel", _model);
            _lines.Set("uViewProjection", viewProjection);
            _lines.Set("uCameraPosition", cameraPosition);
            _lines.Set("uFadeStart", 1e6f);
            _lines.Set("uFadeEnd", 2e6f);
            _gpuMesh.DrawEdges(Shading == ShadingMode.Solid ? EdgeColor : WireColor);
        }

        // 3. Grid last, depth-tested but not depth-writing, so it only shows where it's
        //    in front of geometry and blends softly into the background.
        if (ShowGrid) DrawGrid(camera, viewProjection, cameraPosition);

        _gl.BindVertexArray(0);
        _target.PresentTo(hostFramebuffer);
    }

    private void DrawGrid(OrbitCamera camera, Matrix4x4 viewProjection, Vector3 cameraPosition)
    {
        _gl.Enable(EnableCap.Blend);
        _gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        _gl.DepthMask(false);
        _lines.Use();
        _lines.Set("uModel", Matrix4x4.Identity);
        _lines.Set("uViewProjection", viewProjection);
        _lines.Set("uCameraPosition", cameraPosition);
        float fadeEnd = MathF.Max(camera.Distance * 4f, 20f);
        _lines.Set("uFadeStart", fadeEnd * 0.25f);
        _lines.Set("uFadeEnd", fadeEnd);
        _grid.Draw();
        _gl.DepthMask(true);
        _gl.Disable(EnableCap.Blend);
    }

    /// <summary>Ground grid on the XZ plane, with the X axis in red and the Z axis in blue.</summary>
    private static LineVertex[] BuildGrid(int halfExtent, float spacing)
    {
        var minor = new Vector4(1f, 1f, 1f, 0.06f);
        var major = new Vector4(1f, 1f, 1f, 0.13f);
        var xAxis = new Vector4(0.95f, 0.33f, 0.40f, 0.9f);
        var zAxis = new Vector4(0.35f, 0.55f, 0.98f, 0.9f);

        float e = halfExtent * spacing;
        var v = new List<LineVertex>();
        for (int i = -halfExtent; i <= halfExtent; i++)
        {
            float t = i * spacing;
            var color = i % 10 == 0 ? major : minor;
            // Line parallel to Z (constant X): it lies on the Z axis when i == 0.
            v.Add(new(new(t, 0, -e), i == 0 ? zAxis : color));
            v.Add(new(new(t, 0, e), i == 0 ? zAxis : color));
            // Line parallel to X (constant Z): it lies on the X axis when i == 0.
            v.Add(new(new(-e, 0, t), i == 0 ? xAxis : color));
            v.Add(new(new(e, 0, t), i == 0 ? xAxis : color));
        }
        return [.. v];
    }

    public void Dispose()
    {
        _gpuMesh?.Dispose();
        _grid.Dispose();
        _target.Dispose();
        _gl.DeleteVertexArray(_emptyVao);
        _background.Dispose();
        _mesh.Dispose();
        _lines.Dispose();
    }
}
