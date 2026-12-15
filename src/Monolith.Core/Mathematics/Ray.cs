using System.Numerics;

namespace Monolith.Core.Mathematics;

/// <summary>A half-line: everything at <c>Origin + t * Direction</c> for t ≥ 0. Direction is unit length.</summary>
public readonly record struct Ray
{
    public Ray(Vector3 origin, Vector3 direction)
    {
        Origin = origin;
        Direction = Vector3.Normalize(direction);
    }

    public Vector3 Origin { get; }
    public Vector3 Direction { get; }

    public Vector3 At(float t) => Origin + Direction * t;

    /// <summary>Distance along the ray to a plane, or null if parallel or behind.</summary>
    public float? IntersectPlane(Vector3 pointOnPlane, Vector3 normal)
    {
        float denom = Vector3.Dot(Direction, normal);
        if (MathF.Abs(denom) < 1e-6f) return null;
        float t = Vector3.Dot(pointOnPlane - Origin, normal) / denom;
        return t >= 0 ? t : null;
    }

    /// <summary>The point on a plane, even behind the origin (orthographic rays start far back); null if parallel.</summary>
    public Vector3? IntersectPlaneBothWays(Vector3 pointOnPlane, Vector3 normal)
    {
        float denom = Vector3.Dot(Direction, normal);
        if (MathF.Abs(denom) < 1e-6f) return null;
        return At(Vector3.Dot(pointOnPlane - Origin, normal) / denom);
    }

    /// <summary>
    /// For the infinite line <c>point + s * axis</c>, the s of the point closest to this ray.
    /// Null when the ray runs (almost) parallel to the line, where "closest" is meaningless.
    /// </summary>
    public float? ClosestParameterOnLine(Vector3 point, Vector3 axis)
    {
        Vector3 w0 = point - Origin;
        float a = Vector3.Dot(axis, axis);
        float b = Vector3.Dot(axis, Direction);
        float c = Vector3.Dot(Direction, Direction);
        float d = Vector3.Dot(axis, w0);
        float e = Vector3.Dot(Direction, w0);
        float denom = a * c - b * b;
        if (MathF.Abs(denom) < 1e-5f * a * c) return null;
        return (b * e - c * d) / denom;
    }
}
