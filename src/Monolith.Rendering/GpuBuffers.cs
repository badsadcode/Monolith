using System.Numerics;
using System.Runtime.InteropServices;
using Monolith.Core.Geometry;
using Silk.NET.OpenGL;

namespace Monolith.Rendering;

[StructLayout(LayoutKind.Sequential)]
public readonly record struct LineVertex(Vector3 Position, Vector4 Color);

/// <summary>A <see cref="Mesh"/> uploaded to the GPU: shaded triangles plus the edge overlay.</summary>
internal sealed unsafe class GpuMesh : IDisposable
{
    private readonly GL _gl;
    private readonly uint _vao, _vbo, _triangleIbo, _edgeIbo, _edgeVao;
    private readonly uint _triangleCount, _edgeIndexCount;

    public GpuMesh(GL gl, Mesh mesh)
    {
        _gl = gl;
        _triangleCount = (uint)mesh.Indices.Length;
        _edgeIndexCount = (uint)mesh.EdgeIndices.Length;

        // Interleave position + normal: 6 floats per vertex.
        var data = new float[mesh.Positions.Length * 6];
        for (int i = 0; i < mesh.Positions.Length; i++)
        {
            var p = mesh.Positions[i];
            var n = mesh.Normals[i];
            data[i * 6 + 0] = p.X; data[i * 6 + 1] = p.Y; data[i * 6 + 2] = p.Z;
            data[i * 6 + 3] = n.X; data[i * 6 + 4] = n.Y; data[i * 6 + 5] = n.Z;
        }

        _vbo = gl.GenBuffer();
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vbo);
        gl.BufferData<float>(BufferTargetARB.ArrayBuffer, data, BufferUsageARB.StaticDraw);

        // Triangles: position (0) + normal (1).
        _vao = gl.GenVertexArray();
        gl.BindVertexArray(_vao);
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vbo);
        gl.EnableVertexAttribArray(0);
        gl.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 6 * sizeof(float), (void*)0);
        gl.EnableVertexAttribArray(1);
        gl.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, 6 * sizeof(float), (void*)(3 * sizeof(float)));
        _triangleIbo = gl.GenBuffer();
        gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, _triangleIbo);
        gl.BufferData<uint>(BufferTargetARB.ElementArrayBuffer, mesh.Indices, BufferUsageARB.StaticDraw);

        // Edges: same positions, constant colour from attribute 1 set at draw time.
        _edgeVao = gl.GenVertexArray();
        gl.BindVertexArray(_edgeVao);
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vbo);
        gl.EnableVertexAttribArray(0);
        gl.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 6 * sizeof(float), (void*)0);
        gl.DisableVertexAttribArray(1);
        _edgeIbo = gl.GenBuffer();
        gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, _edgeIbo);
        gl.BufferData<uint>(BufferTargetARB.ElementArrayBuffer, mesh.EdgeIndices, BufferUsageARB.StaticDraw);

        gl.BindVertexArray(0);
    }

    public void DrawTriangles()
    {
        _gl.BindVertexArray(_vao);
        _gl.DrawElements(PrimitiveType.Triangles, _triangleCount, DrawElementsType.UnsignedInt, (void*)0);
    }

    public void DrawEdges(Vector4 color)
    {
        _gl.BindVertexArray(_edgeVao);
        _gl.VertexAttrib4(1, color.X, color.Y, color.Z, color.W);
        _gl.DrawElements(PrimitiveType.Lines, _edgeIndexCount, DrawElementsType.UnsignedInt, (void*)0);
    }

    public void Dispose()
    {
        _gl.DeleteVertexArray(_vao);
        _gl.DeleteVertexArray(_edgeVao);
        _gl.DeleteBuffer(_vbo);
        _gl.DeleteBuffer(_triangleIbo);
        _gl.DeleteBuffer(_edgeIbo);
    }
}

/// <summary>
/// A static batch of coloured vertices drawn unlit: line segments (grid, axes) or, with
/// <see cref="PrimitiveType.Triangles"/>, solid flat-coloured shapes (gizmo).
/// </summary>
internal sealed unsafe class GpuLines : IDisposable
{
    private readonly GL _gl;
    private readonly uint _vao, _vbo, _count;
    private readonly PrimitiveType _primitive;

    public GpuLines(GL gl, LineVertex[] vertices, PrimitiveType primitive = PrimitiveType.Lines)
    {
        _gl = gl;
        _primitive = primitive;
        _count = (uint)vertices.Length;
        _vao = gl.GenVertexArray();
        gl.BindVertexArray(_vao);
        _vbo = gl.GenBuffer();
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vbo);
        gl.BufferData<LineVertex>(BufferTargetARB.ArrayBuffer, vertices, BufferUsageARB.StaticDraw);
        uint stride = (uint)sizeof(LineVertex);
        gl.EnableVertexAttribArray(0);
        gl.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, (void*)0);
        gl.EnableVertexAttribArray(1);
        gl.VertexAttribPointer(1, 4, VertexAttribPointerType.Float, false, stride, (void*)(3 * sizeof(float)));
        gl.BindVertexArray(0);
    }

    public void Draw()
    {
        _gl.BindVertexArray(_vao);
        _gl.DrawArrays(_primitive, 0, _count);
    }

    public void Dispose()
    {
        _gl.DeleteVertexArray(_vao);
        _gl.DeleteBuffer(_vbo);
    }
}
