using System.Numerics;

namespace Monolith.Core.Mathematics;

public static class Normals
{
    /// <summary>
    /// Turns surface directions the way <paramref name="m"/> turns surfaces. Not the same matrix:
    /// stretching a slope sideways makes it flatter, so its normal tips the other way. Built from
    /// cross products (the cofactors) rather than an inverse, so it also works when an object is
    /// scaled to 0 along an axis. The sign keeps normals outward on mirrored objects.
    /// </summary>
    public static Matrix4x4 Matrix(Matrix4x4 m)
    {
        Vector3 x = new(m.M11, m.M12, m.M13), y = new(m.M21, m.M22, m.M23), z = new(m.M31, m.M32, m.M33);
        float sign = Vector3.Dot(x, Vector3.Cross(y, z)) < 0 ? -1f : 1f;
        Vector3 a = Vector3.Cross(y, z) * sign, b = Vector3.Cross(z, x) * sign, c = Vector3.Cross(x, y) * sign;
        return new Matrix4x4(a.X, a.Y, a.Z, 0, b.X, b.Y, b.Z, 0, c.X, c.Y, c.Z, 0, 0, 0, 0, 1);
    }
}
