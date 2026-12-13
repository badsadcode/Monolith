using System.Numerics;

namespace Monolith.Core.Geometry;

public static class Primitives
{
    /// <summary>
    /// An axis-aligned cube centred on the origin. Each face gets its own four vertices so
    /// it can have a flat normal (24 GPU vertices, 8 logical corners).
    /// </summary>
    public static Mesh Cube(float size = 2f)
    {
        float h = size / 2f;

        // Each face: outward normal + its four corners, counter-clockwise seen from outside.
        (Vector3 Normal, Vector3[] Corners)[] faces =
        [
            (Vector3.UnitX,  [new(h, -h,  h), new(h, -h, -h), new(h,  h, -h), new(h,  h,  h)]),
            (-Vector3.UnitX, [new(-h, -h, -h), new(-h, -h,  h), new(-h,  h,  h), new(-h,  h, -h)]),
            (Vector3.UnitY,  [new(-h,  h,  h), new(h,  h,  h), new(h,  h, -h), new(-h,  h, -h)]),
            (-Vector3.UnitY, [new(-h, -h, -h), new(h, -h, -h), new(h, -h,  h), new(-h, -h,  h)]),
            (Vector3.UnitZ,  [new(-h, -h,  h), new(h, -h,  h), new(h,  h,  h), new(-h,  h,  h)]),
            (-Vector3.UnitZ, [new(h, -h, -h), new(-h, -h, -h), new(-h,  h, -h), new(h,  h, -h)]),
        ];

        var positions = new List<Vector3>(24);
        var normals = new List<Vector3>(24);
        var indices = new List<uint>(36);
        var edges = new List<uint>(48);

        foreach (var (normal, corners) in faces)
        {
            uint start = (uint)positions.Count;
            foreach (var c in corners)
            {
                positions.Add(c);
                normals.Add(normal);
            }

            indices.AddRange([start, start + 1, start + 2, start, start + 2, start + 3]);

            // Outline of the quad. Shared edges get drawn twice; harmless for a cube.
            for (uint i = 0; i < 4; i++)
                edges.AddRange([start + i, start + (i + 1) % 4]);
        }

        return new Mesh
        {
            Positions = [.. positions],
            Normals = [.. normals],
            Indices = [.. indices],
            EdgeIndices = [.. edges],
            LogicalVertexCount = 8,
            FaceCount = 6,
        };
    }
}
