using System.Numerics;
using Monolith.Core.Geometry;
using Monolith.Core.Scenes;

namespace Monolith.Core.Mathematics;

/// <summary>Box selection: does an object show up inside a rectangle drawn on screen?</summary>
public static class ScreenRect
{
    /// <summary>
    /// True if any part of the object's wireframe falls inside the rectangle: a corner inside it,
    /// an edge crossing it, or the rectangle lying entirely on one of its faces.
    /// Hidden surfaces aren't excluded (as Blender's object box select with X-ray).
    /// </summary>
    public static bool Touches(SceneObject obj, OrbitCamera camera, Vector2 a, Vector2 b, Vector2 viewport)
    {
        var min = Vector2.Min(a, b);
        var max = Vector2.Max(a, b);
        var world = obj.Transform.Matrix;
        Mesh mesh = obj.Mesh;

        var screen = new Vector2?[mesh.Positions.Length];
        for (int i = 0; i < screen.Length; i++)
        {
            screen[i] = camera.WorldToScreen(Vector3.Transform(mesh.Positions[i], world), viewport.X, viewport.Y);
            if (screen[i] is { } p && Inside(p, min, max)) return true;
        }

        var e = mesh.EdgeIndices;
        for (int i = 0; i < e.Length; i += 2)
            if (screen[e[i]] is { } p && screen[e[i + 1]] is { } q && SegmentCrossesRect(p, q, min, max))
                return true;

        // A small box drawn in the middle of a big face touches no corner or edge.
        var centre = (min + max) / 2;
        var ray = camera.ScreenRay(centre.X, centre.Y, viewport.X, viewport.Y);
        return Picking.RayMesh(ray, mesh, world) is not null;
    }

    private static bool Inside(Vector2 p, Vector2 min, Vector2 max) =>
        p.X >= min.X && p.X <= max.X && p.Y >= min.Y && p.Y <= max.Y;

    /// <summary>Liang–Barsky clip: does segment pq pass through the rectangle?</summary>
    private static bool SegmentCrossesRect(Vector2 p, Vector2 q, Vector2 min, Vector2 max)
    {
        float t0 = 0, t1 = 1;
        var d = q - p;
        float[] pk = [-d.X, d.X, -d.Y, d.Y];
        float[] qk = [p.X - min.X, max.X - p.X, p.Y - min.Y, max.Y - p.Y];
        for (int i = 0; i < 4; i++)
        {
            if (MathF.Abs(pk[i]) < 1e-9f)
            {
                if (qk[i] < 0) return false;
                continue;
            }
            float t = qk[i] / pk[i];
            if (pk[i] < 0) t0 = MathF.Max(t0, t);
            else t1 = MathF.Min(t1, t);
            if (t0 > t1) return false;
        }
        return true;
    }
}
