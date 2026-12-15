using System.Numerics;
using Monolith.Core.Geometry;
using Monolith.Core.Mathematics;
using Monolith.Core.Scenes;

namespace Monolith.Core.Tests;

public class PickingTests
{
    [Fact]
    public void Ray_straight_down_hits_top_of_cube()
    {
        // Cube rests on the floor, 2 m tall: top face at z = 2 (+Z is up).
        var ray = new Ray(new Vector3(0, 0, 10), -Vector3.UnitZ);
        var d = Picking.RayMesh(ray, Primitives.Cube(2f), Matrix4x4.Identity);
        Assert.NotNull(d);
        Assert.Equal(8f, d!.Value, 3);
    }

    [Fact]
    public void Ray_that_passes_beside_cube_misses()
    {
        var ray = new Ray(new Vector3(5, 0, 10), -Vector3.UnitZ);
        Assert.Null(Picking.RayMesh(ray, Primitives.Cube(2f), Matrix4x4.Identity));
    }

    [Fact]
    public void Picking_respects_object_transform_and_reports_world_distance()
    {
        // Scaled 3x and moved 10 m along X: top face now at z = 6.
        var t = new Transform(new Vector3(10, 0, 0), Vector3.Zero, new Vector3(3));
        var ray = new Ray(new Vector3(10, 0, 20), -Vector3.UnitZ);
        var d = Picking.RayMesh(ray, Primitives.Cube(2f), t.Matrix);
        Assert.NotNull(d);
        Assert.Equal(14f, d!.Value, 3);
    }

    [Fact]
    public void Flat_plane_can_be_picked()
    {
        var ray = new Ray(new Vector3(0.5f, 0.5f, 3), -Vector3.UnitZ);
        Assert.NotNull(Picking.RayMesh(ray, Primitives.Plane(2f), Matrix4x4.Identity));
    }

    [Fact]
    public void Scene_pick_returns_nearest_and_skips_hidden()
    {
        var scene = new Scene();
        var near = new SceneObject("Near", Primitives.Cube(2f), Transform.At(new Vector3(0, -5, 0)));
        var far = new SceneObject("Far", Primitives.Cube(2f), Transform.Identity);
        scene.Add(far);
        scene.Add(near);
        var ray = new Ray(new Vector3(0, -20, 1), Vector3.UnitY);

        Assert.Equal(near, scene.Pick(ray)?.Object);

        near.Visible = false;
        Assert.Equal(far, scene.Pick(ray)?.Object);
    }

    [Fact]
    public void Primitives_are_Z_up_and_rest_on_the_floor_with_outward_normals()
    {
        var cube = Primitives.Cube(2f);
        var (min, max) = cube.Bounds();
        Assert.Equal(new Vector3(-1, -1, 0), min);
        Assert.Equal(new Vector3(1, 1, 2), max);

        // Every triangle winds counter-clockwise seen from outside: its geometric normal agrees
        // with the stored normal.
        for (int i = 0; i < cube.Indices.Length; i += 3)
        {
            var a = cube.Positions[cube.Indices[i]];
            var b = cube.Positions[cube.Indices[i + 1]];
            var c = cube.Positions[cube.Indices[i + 2]];
            var geometric = Vector3.Normalize(Vector3.Cross(b - a, c - a));
            Assert.True(Vector3.Dot(geometric, cube.Normals[cube.Indices[i]]) > 0.99f);
        }

        Assert.Equal(Vector3.UnitZ, Primitives.Plane().Normals[0]);
    }

    [Fact]
    public void Front_view_looks_from_minus_Y_like_Blender()
    {
        var cam = new OrbitCamera { Yaw = 0, Pitch = 0, Distance = 10 };
        Assert.True(Vector3.Distance(cam.Position, new Vector3(0, -10, 0)) < 1e-4f);
        cam.Yaw = MathF.PI / 2; // right view: from +X
        Assert.True(Vector3.Distance(cam.Position, new Vector3(10, 0, 0)) < 1e-4f);
    }

    [Fact]
    public void Orthographic_picking_and_projection_agree()
    {
        var cam = new OrbitCamera { Orthographic = true, Yaw = 0.3f, Pitch = 0.4f };
        var point = new Vector3(1, 2, 0.5f);
        var screen = cam.WorldToScreen(point, 800, 600)!.Value;
        var ray = cam.ScreenRay(screen.X, screen.Y, 800, 600);
        var closest = ray.At(Vector3.Dot(point - ray.Origin, ray.Direction));
        Assert.True(Vector3.Distance(closest, point) < 1e-3f);
        Assert.True(Vector3.Dot(ray.Direction, cam.Forward) > 0.9999f); // parallel rays
    }

    [Fact]
    public void Screen_centre_ray_points_at_camera_target()
    {
        var cam = new OrbitCamera { Target = new Vector3(1, 2, 3), Distance = 10 };
        var ray = cam.ScreenRay(400, 300, 800, 600);
        var toTarget = Vector3.Normalize(cam.Target - ray.Origin);
        Assert.True(Vector3.Dot(ray.Direction, toTarget) > 0.9999f);
    }

    [Fact]
    public void WorldToScreen_is_inverse_of_ScreenRay()
    {
        var cam = new OrbitCamera();
        var point = new Vector3(1.5f, 0.5f, -2f);
        var screen = cam.WorldToScreen(point, 1000, 700)!.Value;
        var ray = cam.ScreenRay(screen.X, screen.Y, 1000, 700);
        var closest = ray.At(Vector3.Dot(point - ray.Origin, ray.Direction));
        Assert.True(Vector3.Distance(closest, point) < 1e-3f);
    }
}
