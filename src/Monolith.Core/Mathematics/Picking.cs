using System.Numerics;
using Monolith.Core.Geometry;

namespace Monolith.Core.Mathematics;

/// <summary>Ray-vs-geometry tests used for clicking on things in the viewport.</summary>
public static class Picking
{
    /// <summary>
    /// World-space distance from the ray origin to the nearest triangle of the mesh placed with
    /// <paramref name="world"/>, or null if missed. Brute force over all triangles: fine for
    /// game-asset object counts; a BVH comes when scenes get heavy.
    /// </summary>
    public static float? RayMesh(Ray ray, Mesh mesh, Matrix4x4 world)
    {
        if (!Matrix4x4.Invert(world, out var toLocal)) return RayFlattened(ray, mesh, world);

        // Move the ray into the mesh's own space instead of moving every vertex into world space.
        // The direction is deliberately not re-normalised, so t stays a world-space distance.
        var origin = Vector3.Transform(ray.Origin, toLocal);
        var dir = Vector3.TransformNormal(ray.Direction, toLocal);

        var (min, max) = mesh.Bounds();
        if (!RayHitsBox(origin, dir, min, max)) return null;

        float? best = null;
        var p = mesh.Positions;
        var idx = mesh.Indices;
        for (int i = 0; i < idx.Length; i += 3)
        {
            if (RayTriangle(origin, dir, p[idx[i]], p[idx[i + 1]], p[idx[i + 2]]) is { } t && (best is null || t < best))
                best = t;
        }
        return best;
    }

    /// <summary>An object scaled to 0 along an axis has no way back into its own space: test it in the world instead.</summary>
    private static float? RayFlattened(Ray ray, Mesh mesh, Matrix4x4 world)
    {
        var p = mesh.Positions.Select(v => Vector3.Transform(v, world)).ToArray();
        float? best = null;
        for (int i = 0; i < mesh.Indices.Length; i += 3)
            if (RayTriangle(ray.Origin, ray.Direction, p[mesh.Indices[i]], p[mesh.Indices[i + 1]], p[mesh.Indices[i + 2]]) is { } t && (best is null || t < best))
                best = t;
        return best;
    }

    /// <summary>Möller–Trumbore, double-sided. Returns t along <paramref name="dir"/>, or null.</summary>
    public static float? RayTriangle(Vector3 origin, Vector3 dir, Vector3 a, Vector3 b, Vector3 c)
    {
        const float eps = 1e-7f;
        Vector3 e1 = b - a, e2 = c - a;
        Vector3 pv = Vector3.Cross(dir, e2);
        float det = Vector3.Dot(e1, pv);
        if (MathF.Abs(det) < eps) return null;
        float inv = 1f / det;
        Vector3 tv = origin - a;
        float u = Vector3.Dot(tv, pv) * inv;
        if (u < 0 || u > 1) return null;
        Vector3 qv = Vector3.Cross(tv, e1);
        float v = Vector3.Dot(dir, qv) * inv;
        if (v < 0 || u + v > 1) return null;
        float t = Vector3.Dot(e2, qv) * inv;
        return t > eps ? t : null;
    }

    /// <summary>Slab test. Boxes with zero thickness (a plane) are padded a hair so they still hit.</summary>
    private static bool RayHitsBox(Vector3 origin, Vector3 dir, Vector3 min, Vector3 max)
    {
        var pad = new Vector3(1e-4f);
        min -= pad;
        max += pad;
        float tMin = 0, tMax = float.MaxValue;
        for (int i = 0; i < 3; i++)
        {
            float o = origin[i], d = dir[i];
            if (MathF.Abs(d) < 1e-12f)
            {
                if (o < min[i] || o > max[i]) return false;
                continue;
            }
            float t1 = (min[i] - o) / d, t2 = (max[i] - o) / d;
            if (t1 > t2) (t1, t2) = (t2, t1);
            tMin = MathF.Max(tMin, t1);
            tMax = MathF.Min(tMax, t2);
            if (tMin > tMax) return false;
        }
        return true;
    }
}
