using System.Numerics;

namespace Monolith.Core.Scenes;

/// <summary>
/// Where an object is, how it's turned and how big it is. An immutable value: change it with
/// <c>with { Position = ... }</c>, which keeps undo snapshots trivially safe.
///
/// Rotation is stored as Euler angles in degrees because that's what people type into the
/// properties panel. Applied X, then Y, then Z, around the world axes.
/// Units: metres. Axes: right-handed, +Z up as in Blender; exporters convert to Noor Interchange's +Y up.
/// </summary>
public readonly record struct Transform(Vector3 Position, Vector3 RotationDegrees, Vector3 Scale)
{
    public static readonly Transform Identity = new(Vector3.Zero, Vector3.Zero, Vector3.One);

    public static Transform At(Vector3 position) => Identity with { Position = position };

    /// <summary>Local-to-world matrix (System.Numerics row-vector order: scale, rotate, translate).</summary>
    public Matrix4x4 Matrix
    {
        get
        {
            return Matrix4x4.CreateScale(Scale) * RotationMatrix * Matrix4x4.CreateTranslation(Position);
        }
    }

    /// <summary>The rotation on its own.</summary>
    public Matrix4x4 RotationMatrix
    {
        get
        {
            var r = RotationDegrees * (MathF.PI / 180f);
            return Matrix4x4.CreateRotationX(r.X) * Matrix4x4.CreateRotationY(r.Y) * Matrix4x4.CreateRotationZ(r.Z);
        }
    }

    /// <summary>
    /// The X, Y, Z angles of a rotation matrix: the inverse of <see cref="RotationMatrix"/>.
    /// Every rotation can be written in many ways (190° is also −170°; 180° about X and Y is 180°
    /// about Z), so this picks the one closest to <paramref name="near"/>. Turning about Z then
    /// changes only the Z number, which is what people expect to see.
    /// </summary>
    public static Vector3 EulerDegrees(Matrix4x4 m, Vector3 near)
    {
        const float toDeg = 180f / MathF.PI;
        float cosY = MathF.Sqrt(m.M11 * m.M11 + m.M12 * m.M12);
        float y = MathF.Atan2(-m.M13, cosY) * toDeg;

        // Pointing straight up or down (gimbal lock), X and Z turn about the same line: only their
        // combination is known, so keep Z as it was and let X carry the rest.
        if (cosY < 1e-4f)
        {
            float sign = y > 0 ? 1f : -1f;
            float combined = MathF.Atan2(-m.M32, m.M22) * toDeg; // X when Z is 0
            return Tidy(Nearest(new Vector3(combined + sign * near.Z, y, near.Z), near));
        }

        var a = Nearest(new Vector3(MathF.Atan2(m.M23, m.M33) * toDeg, y, MathF.Atan2(m.M12, m.M11) * toDeg), near);
        var b = Nearest(new Vector3(a.X + 180f, 180f - a.Y, a.Z + 180f), near); // the same rotation, the other way
        return Tidy(Distance(a, near) <= Distance(b, near) + 1e-3f ? a : b);

        static Vector3 Nearest(Vector3 angles, Vector3 near)
        {
            for (int i = 0; i < 3; i++)
                angles[i] -= MathF.Round((angles[i] - near[i]) / 360f) * 360f;
            return angles;
        }
        static float Distance(Vector3 p, Vector3 q) => MathF.Abs(p.X - q.X) + MathF.Abs(p.Y - q.Y) + MathF.Abs(p.Z - q.Z);
        // Drop float noise (89.99999 is 90); far finer than anyone can see.
        static Vector3 Tidy(Vector3 v) => new(Round(v.X), Round(v.Y), Round(v.Z));
        static float Round(float v) => MathF.Round(v, 3) + 0f;
    }
}
