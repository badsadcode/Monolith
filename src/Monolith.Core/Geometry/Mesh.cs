using System.Numerics;

namespace Monolith.Core.Geometry;

/// <summary>
/// A plain indexed triangle mesh: what the GPU wants to draw.
/// This is the "render" representation. Editable topology (vertices/edges/faces with
/// adjacency, for extrude/bevel/loop cut) will live in a separate structure later and
/// produce one of these for display.
///
/// Conventions: right-handed, metres, +Z up as in Blender (the floor is X by Y). Exporters turn
/// this into Noor Interchange's +Y up when writing files.
/// </summary>
public sealed class Mesh
{
    public required Vector3[] Positions { get; init; }
    public required Vector3[] Normals { get; init; }

    /// <summary>Triangle list, three indices per triangle.</summary>
    public required uint[] Indices { get; init; }

    /// <summary>
    /// Edges to draw in the wireframe overlay, as pairs of indices into <see cref="Positions"/>.
    /// Kept separate from the triangles so we can show quads as quads (no diagonal lines).
    /// </summary>
    public required uint[] EdgeIndices { get; init; }

    /// <summary>Number of distinct corner points, as a modeller would count them (a cube has 8).</summary>
    public required int LogicalVertexCount { get; init; }

    /// <summary>Number of distinct edges, as a modeller would count them (a cube has 12).</summary>
    public required int LogicalEdgeCount { get; init; }

    /// <summary>Number of polygons as a modeller would count them (a cube has 6 quads).</summary>
    public required int FaceCount { get; init; }

    public int TriangleCount => Indices.Length / 3;

    /// <summary>A copy with every point moved by <paramref name="m"/>. Mirroring flips the faces so they still face outward.</summary>
    public Mesh Transformed(Matrix4x4 m)
    {
        var normalMatrix = Mathematics.Normals.Matrix(m);
        var indices = (uint[])Indices.Clone();
        if (m.GetDeterminant() < 0)
            for (int i = 0; i < indices.Length; i += 3) (indices[i + 1], indices[i + 2]) = (indices[i + 2], indices[i + 1]);
        return new Mesh
        {
            Positions = [.. Positions.Select(p => Vector3.Transform(p, m))],
            Normals = [.. Normals.Select(n => Vector3.TransformNormal(n, normalMatrix) is var t && t.LengthSquared() > 0 ? Vector3.Normalize(t) : n)],
            Indices = indices,
            EdgeIndices = EdgeIndices,
            LogicalVertexCount = LogicalVertexCount,
            LogicalEdgeCount = LogicalEdgeCount,
            FaceCount = FaceCount,
        };
    }

    /// <summary>The average of the distinct corner points: what Blender calls the geometry's median.</summary>
    public Vector3 Median()
    {
        var corners = Positions.Distinct().ToList();
        return corners.Aggregate(Vector3.Zero, (a, b) => a + b) / corners.Count;
    }

    public (Vector3 Min, Vector3 Max) Bounds()
    {
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        foreach (var p in Positions)
        {
            min = Vector3.Min(min, p);
            max = Vector3.Max(max, p);
        }
        return (min, max);
    }
}
