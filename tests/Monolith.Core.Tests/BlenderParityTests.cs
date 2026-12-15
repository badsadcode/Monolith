using System.Numerics;
using Monolith.Core.Editing;
using Monolith.Core.Geometry;
using Monolith.Core.Scenes;

namespace Monolith.Core.Tests;

/// <summary>
/// The same transforms as in Blender give the same numbers. The expected values were recorded from
/// Blender 5.2.3 (blender --background --factory-startup, bpy.ops.transform.*), not worked out by
/// hand: if one of these fails, Monolith is wrong.
/// </summary>
public class BlenderParityTests
{
    private static readonly Transform Turned30 = new(new(1, 2, 3), new(0, 0, 30), Vector3.One);
    private static readonly Transform Awkward = new(new(1, 2, 3), new(20, 35, 50), new(1, 2, 0.5f));
    private static readonly Transform Straight = new(new(1, 2, 3), Vector3.Zero, Vector3.One);
    private static readonly Transform Other = new(new(4, -2, 1), Vector3.Zero, Vector3.One);
    private static readonly Transform Other90 = new(new(4, -2, 1), new(0, 0, 90), Vector3.One);

    /// <summary>Run key presses on these objects (the last one active) and return their transforms.</summary>
    private static Transform[] Run(Transform[] start, string keys, PivotPoint pivot = PivotPoint.MedianPoint, Vector3 cursor = default)
    {
        var editor = new Editor();
        foreach (var t in start) editor.Scene.Add(new SceneObject("Cube", Primitives.Cube(), t));
        editor.Scene.SetSelection(editor.Scene.Objects, editor.Scene.Objects[^1]);
        editor.Scene.SetPivotPoint(pivot);
        editor.Scene.SetCursor(cursor);
        var view = new ViewportController { Size = new(1000, 700), Editor = editor };
        view.PointerMove(new(700, 300), InputModifiers.None);
        foreach (var key in keys.Split(' '))
        {
            bool shift = key.StartsWith('+');
            var k = key.TrimStart('+') switch
            {
                "-" => ViewportKey.Minus,
                "." => ViewportKey.Period,
                "Enter" => ViewportKey.Enter,
                "Tab" => ViewportKey.Tab,
                [>= '0' and <= '9'] digit => ViewportKey.D0 + (digit[0] - '0'),
                var letter => Enum.Parse<ViewportKey>(letter),
            };
            Assert.True(view.KeyDown(k, shift ? InputModifiers.Shift : InputModifiers.None), $"key {key} was ignored");
        }
        return [.. editor.Scene.Objects.Select(o => o.Transform)];
    }

    private static void Same(Vector3 location, Vector3 rotation, Vector3 scale, Transform actual)
    {
        Near(location, actual.Position, 2e-4f, "location");
        Near(rotation, actual.RotationDegrees, 2e-3f, "rotation");
        Near(scale, actual.Scale, 2e-4f, "scale");
    }

    private static void Near(Vector3 expected, Vector3 actual, float tolerance, string what) =>
        Assert.True(Vector3.Distance(expected, actual) < tolerance, $"{what}: Blender {expected}, Monolith {actual}");

    // ----- One turned object -------------------------------------------------------------

    [Fact]
    public void Scale_along_global_X_spreads_over_the_objects_own_axes()
    {
        Same(new(1, 2, 3), new(0, 0, 30), new(1.8028f, 1.3229f, 1), Run([Turned30], "S X 2 Enter")[0]);
        Same(new(1, 2, 3), new(20, 35, 50), new(1.3534f, 2.8689f, 0.7264f), Run([Awkward], "S X 2 Enter")[0]);
    }

    [Fact]
    public void Scale_along_local_X_changes_only_X()
    {
        Same(new(1, 2, 3), new(0, 0, 30), new(2, 1, 1), Run([Turned30], "S X X 2 Enter")[0]);
        Same(new(1, 2, 3), new(20, 35, 50), new(2, 2, 0.5f), Run([Awkward], "S X X 2 Enter")[0]);
    }

    [Fact]
    public void Scale_in_the_global_XY_plane()
    {
        Same(new(1, 2, 3), new(0, 0, 30), new(2, 2, 1), Run([Turned30], "S +Z 2 Enter")[0]);
        Same(new(1, 2, 3), new(20, 35, 50), new(1.7358f, 3.8805f, 0.7454f), Run([Awkward], "S +Z 2 Enter")[0]);
    }

    [Fact]
    public void Negative_and_zero_scale()
    {
        Same(new(1, 2, 3), new(20, 35, 50), new(-2, -4, -1), Run([Awkward], "S - 2 Enter")[0]);
        Same(new(1, 2, 3), Vector3.Zero, new(1, 1, 0), Run([Straight], "S Z 0 Enter")[0]);
    }

    [Fact]
    public void Rotate_about_global_and_local_Z()
    {
        Same(new(1, 2, 3), new(0, 0, 70), Vector3.One, Run([Turned30], "R Z 4 0 Enter")[0]);
        Same(new(1, 2, 3), new(20, 35, 90), new(1, 2, 0.5f), Run([Awkward], "R Z 4 0 Enter")[0]);
        Same(new(1, 2, 3), new(37.154f, 15.028f, 88.713f), new(1, 2, 0.5f), Run([Awkward], "R Z Z 4 0 Enter")[0]);
    }

    [Fact]
    public void Move_along_local_X()
    {
        Same(new(2.7321f, 3, 3), new(0, 0, 30), Vector3.One, Run([Turned30], "G X X 2 Enter")[0]);
        Same(new(2.0531f, 3.255f, 1.8528f), new(20, 35, 50), new(1, 2, 0.5f), Run([Awkward], "G X X 2 Enter")[0]);
    }

    // ----- Two objects, every pivot point ------------------------------------------------

    [Theory]
    [InlineData(PivotPoint.MedianPoint, -0.5f, 4, 4, 5.5f, -4, 0)]
    [InlineData(PivotPoint.BoundingBoxCenter, -0.5f, 4, 4, 5.5f, -4, 0)]
    [InlineData(PivotPoint.Cursor, 1, 3, 5, 7, -5, 1)]
    [InlineData(PivotPoint.IndividualOrigins, 1, 2, 3, 4, -2, 1)]
    [InlineData(PivotPoint.ActiveElement, -2, 6, 5, 4, -2, 1)]
    public void Scaling_two_objects(PivotPoint pivot, float ax, float ay, float az, float bx, float by, float bz)
    {
        var result = Run([Straight, Other], "S 2 Enter", pivot, cursor: new(1, 1, 1));
        Same(new(ax, ay, az), Vector3.Zero, new(2), result[0]);
        Same(new(bx, by, bz), Vector3.Zero, new(2), result[1]);
    }

    [Theory]
    [InlineData(PivotPoint.MedianPoint, 0.5f, -1.5f, 3, 4.5f, 1.5f, 1)]
    [InlineData(PivotPoint.Cursor, 0, 1, 3, 4, 4, 1)]
    [InlineData(PivotPoint.IndividualOrigins, 1, 2, 3, 4, -2, 1)]
    [InlineData(PivotPoint.ActiveElement, 0, -5, 3, 4, -2, 1)]
    public void Rotating_two_objects(PivotPoint pivot, float ax, float ay, float az, float bx, float by, float bz)
    {
        var result = Run([Straight, Other], "R Z 9 0 Enter", pivot, cursor: new(1, 1, 1));
        Same(new(ax, ay, az), new(0, 0, 90), Vector3.One, result[0]);
        Same(new(bx, by, bz), new(0, 0, 90), Vector3.One, result[1]);
    }

    [Fact]
    public void Local_axes_are_each_objects_own()
    {
        var scaled = Run([Turned30, Other90], "S X X 2 Enter");
        Same(new(0.741f, 1.8505f, 3), new(0, 0, 30), new(2, 1, 1), scaled[0]);
        Same(new(4, -4, 1), new(0, 0, 90), new(2, 1, 1), scaled[1]);

        var moved = Run([Turned30, Other90], "G X X 2 Enter");
        Same(new(2.7321f, 3, 3), new(0, 0, 30), Vector3.One, moved[0]);
        Same(new(4, 0, 1), new(0, 0, 90), Vector3.One, moved[1]);

        var turned = Run([Turned30, Other90], "R X X 9 0 Enter");
        Same(new(2.741f, -1.0155f, 4.4821f), new(90, 0, 30), Vector3.One, turned[0]);
        Same(new(1.5f, -2, 0.5f), new(90, 0, 90), Vector3.One, turned[1]);
    }

    // ----- Typing ------------------------------------------------------------------------

    [Fact]
    public void Number_before_axis_means_the_same_as_after()
    {
        Assert.Equal(Run([Straight], "G X 2 Enter"), Run([Straight], "G 2 X Enter"));
        Assert.Equal(Run([Straight], "S Z 3 Enter"), Run([Straight], "S 3 Z Enter"));
    }

    [Fact]
    public void Tab_goes_to_the_next_axis()
    {
        Same(new(2, 4, 6), Vector3.Zero, Vector3.One, Run([Straight], "G 1 Tab 2 Tab 3 Enter")[0]);
        Same(new(1, 2, 3), Vector3.Zero, new(2, 3, 1), Run([Straight], "S 2 Tab 3 Enter")[0]);
        Same(new(2, 2, 5), Vector3.Zero, Vector3.One, Run([Straight], "G +Y 1 Tab 2 Enter")[0]); // X and Z
    }

    // ----- Origins -----------------------------------------------------------------------

    [Fact]
    public void A_new_cube_has_its_origin_in_the_middle()
    {
        var (min, max) = Primitives.Cube().Bounds();
        Assert.Equal(new Vector3(-1), min);
        Assert.Equal(new Vector3(1), max);
    }

    [Fact]
    public void Scaling_height_grows_both_ways()
    {
        var editor = Editor.WithDefaultScene();
        var view = new ViewportController { Size = new(1000, 700), Editor = editor };
        foreach (var k in new[] { ViewportKey.S, ViewportKey.Z, ViewportKey.D2, ViewportKey.Enter }) view.KeyDown(k, InputModifiers.None);
        var cube = editor.Scene.Objects[0];
        float[] heights = [.. cube.Mesh.Positions.Select(p => Vector3.Transform(p, cube.Transform.Matrix).Z)];
        Assert.Equal(-2f, heights.Min(), 4);
        Assert.Equal(2f, heights.Max(), 4);
    }

    [Fact]
    public void Set_origin_moves_the_origin_but_not_the_geometry()
    {
        var editor = new Editor();
        var cube = new SceneObject("Cube", Primitives.Cube(), Awkward);
        editor.Scene.Add(cube);
        editor.Scene.Select(cube);
        Vector3[] Corners() => [.. cube.Mesh.Positions.Select(p => Vector3.Transform(p, cube.Transform.Matrix))];
        var before = Corners();

        Assert.True(editor.OriginToCursor()); // the cursor is at the world origin
        Same(Vector3.Zero, new(20, 35, 50), new(1, 2, 0.5f), cube.Transform);
        Unmoved();
        Assert.True(editor.OriginToGeometry());
        Same(new(1, 2, 3), new(20, 35, 50), new(1, 2, 0.5f), cube.Transform);
        Unmoved();
        Assert.True(editor.ApplyTransform(location: false, rotation: true, scale: true));
        Same(new(1, 2, 3), Vector3.Zero, Vector3.One, cube.Transform);
        Unmoved();

        editor.Undo.Undo();
        Same(new(1, 2, 3), new(20, 35, 50), new(1, 2, 0.5f), cube.Transform);
        Unmoved();

        void Unmoved()
        {
            foreach (var (a, b) in before.Zip(Corners())) Near(a, b, 1e-3f, "corner");
        }
    }
}
