using System.Numerics;

namespace Monolith.Core.Geometry;

/// <summary>
/// Built-in shapes. Axes as in Blender: +Z up, the floor is X by Y. Game assets usually have
/// their origin at the base (so they sit on the floor when placed at z = 0), so primitives are
/// built resting on the floor, centred in X and Y.
/// </summary>
public static class Primitives
{
    /// <summary>
    /// A cube resting on the floor. Each face gets its own four vertices so it can have a flat
    /// normal (24 GPU vertices, 8 logical corners).
    /// </summary>
    public static Mesh Cube(float size = 2f)
    {
        float h = size / 2f;
        var centre = new Vector3(0, 0, h);
        var faces = new[] { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ }
            .Select(n => (n, Square(centre + n * h, n, h)))
            .ToArray();
        return FromQuads(faces, logicalVertices: 8, logicalEdges: 12);
    }

    /// <summary>A flat square on the floor, facing up (+Z).</summary>
    public static Mesh Plane(float size = 2f)
    {
        (Vector3, Vector3[])[] faces = [(Vector3.UnitZ, Square(Vector3.Zero, Vector3.UnitZ, size / 2f))];
        return FromQuads(faces, logicalVertices: 4, logicalEdges: 4);
    }

    /// <summary>
    /// Four corners of a square around <paramref name="centre"/> facing <paramref name="normal"/>,
    /// counter-clockwise when seen from the side the normal points to (the "outside").
    /// </summary>
    private static Vector3[] Square(Vector3 centre, Vector3 normal, float half)
    {
        // Two in-plane directions with u × v = normal, so the corner order below is CCW.
        var helper = MathF.Abs(normal.Z) > 0.9f ? Vector3.UnitX : Vector3.UnitZ;
        var u = Vector3.Normalize(Vector3.Cross(helper, normal));
        var v = Vector3.Cross(normal, u);
        return
        [
            centre + (-u - v) * half,
            centre + (u - v) * half,
            centre + (u + v) * half,
            centre + (-u + v) * half,
        ];
    }

    private static Mesh FromQuads((Vector3 Normal, Vector3[] Corners)[] faces, int logicalVertices, int logicalEdges)
    {
        var positions = new List<Vector3>();
        var normals = new List<Vector3>();
        var indices = new List<uint>();
        var edges = new List<uint>();

        foreach (var (normal, corners) in faces)
        {
            uint start = (uint)positions.Count;
            foreach (var c in corners)
            {
                positions.Add(c);
                normals.Add(normal);
            }

            indices.AddRange([start, start + 1, start + 2, start, start + 2, start + 3]);

            // Outline of the quad. Shared edges get drawn twice; harmless at this scale.
            for (uint i = 0; i < 4; i++)
                edges.AddRange([start + i, start + (i + 1) % 4]);
        }

        return new Mesh
        {
            Positions = [.. positions],
            Normals = [.. normals],
            Indices = [.. indices],
            EdgeIndices = [.. edges],
            LogicalVertexCount = logicalVertices,
            LogicalEdgeCount = logicalEdges,
            FaceCount = faces.Length,
        };
    }
}
