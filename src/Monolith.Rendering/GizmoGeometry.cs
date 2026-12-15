using System.Numerics;
using Monolith.Core.Editing;

namespace Monolith.Rendering;

/// <summary>
/// Triangle soup for the move gizmo, in unit size (the renderer scales it to stay a constant
/// size on screen). Proportions come from <see cref="MoveGizmo"/> so drawing matches hit-testing.
/// </summary>
internal static class GizmoGeometry
{
    private const int Segments = 16;

    /// <summary>A shaft from the origin to <see cref="MoveGizmo.ConeStart"/>, then a cone to length 1.</summary>
    public static LineVertex[] Arrow(Vector3 axis, Vector4 color)
    {
        // Two directions perpendicular to the axis, to build circles around it.
        var u = Vector3.Normalize(Vector3.Cross(axis, MathF.Abs(axis.Y) > 0.9f ? Vector3.UnitX : Vector3.UnitY));
        var v = Vector3.Cross(axis, u);
        Vector3 Ring(float along, float radius, int i)
        {
            float a = i * MathF.Tau / Segments;
            return axis * along + (u * MathF.Cos(a) + v * MathF.Sin(a)) * radius;
        }

        // Slightly darker sides than caps, so the shape reads as 3D without lighting.
        var side = color with { X = color.X * 0.85f, Y = color.Y * 0.85f, Z = color.Z * 0.85f };
        var tris = new List<LineVertex>();
        float start = MoveGizmo.CenterHalfSize * 1.2f;
        for (int i = 0; i < Segments; i++)
        {
            // Shaft (cylinder side).
            var a0 = Ring(start, MoveGizmo.ShaftRadius, i);
            var a1 = Ring(start, MoveGizmo.ShaftRadius, i + 1);
            var b0 = Ring(MoveGizmo.ConeStart, MoveGizmo.ShaftRadius, i);
            var b1 = Ring(MoveGizmo.ConeStart, MoveGizmo.ShaftRadius, i + 1);
            tris.AddRange([new(a0, side), new(b0, side), new(b1, side), new(a0, side), new(b1, side), new(a1, side)]);

            // Cone side and its base disc.
            var c0 = Ring(MoveGizmo.ConeStart, MoveGizmo.ConeRadius, i);
            var c1 = Ring(MoveGizmo.ConeStart, MoveGizmo.ConeRadius, i + 1);
            tris.AddRange([new(c0, color), new(axis, color), new(c1, color)]);
            tris.AddRange([new(c0, side), new(c1, side), new(axis * MoveGizmo.ConeStart, side)]);
        }
        return [.. tris];
    }

    /// <summary>A small cube centred on the origin (the "move freely" handle).</summary>
    public static LineVertex[] Box(float half, Vector4 color)
    {
        var tris = new List<LineVertex>();
        // Each face: normal axis n, with in-plane axes s and t.
        foreach (var (n, s, t, shade) in new (Vector3, Vector3, Vector3, float)[]
                 {
                     (Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, 0.8f), (-Vector3.UnitX, Vector3.UnitZ, Vector3.UnitY, 0.8f),
                     (Vector3.UnitY, Vector3.UnitZ, Vector3.UnitX, 1.0f), (-Vector3.UnitY, Vector3.UnitX, Vector3.UnitZ, 0.6f),
                     (Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY, 0.9f), (-Vector3.UnitZ, Vector3.UnitY, Vector3.UnitX, 0.9f),
                 })
        {
            var c = color with { X = color.X * shade, Y = color.Y * shade, Z = color.Z * shade };
            Vector3 P(float a, float b) => (n + s * a + t * b) * half;
            tris.AddRange([new(P(-1, -1), c), new(P(1, -1), c), new(P(1, 1), c), new(P(-1, -1), c), new(P(1, 1), c), new(P(-1, 1), c)]);
        }
        return [.. tris];
    }
}
