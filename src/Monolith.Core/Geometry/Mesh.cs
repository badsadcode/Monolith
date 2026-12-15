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
