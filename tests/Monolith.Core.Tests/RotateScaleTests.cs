using System.Numerics;
using Monolith.Core.Editing;
using Monolith.Core.Scenes;

namespace Monolith.Core.Tests;

/// <summary>R and S, their gizmos, and the angle maths behind them, driven through real key presses and drags.</summary>
public class RotateScaleTests
{
    private static readonly Vector2 Size = new(1000, 700);

    private static (ViewportController View, Editor Editor, SceneObject Cube) Setup()
    {
        var editor = Editor.WithDefaultScene();
        var view = new ViewportController { Size = Size };
        view.Editor = editor;
        view.PointerMove(PivotOf(view) + new Vector2(100, 0), InputModifiers.None);
        return (view, editor, editor.Scene.Objects[0]);
    }

    private static Vector2 ScreenOf(ViewportController view, Vector3 p) => view.Camera.WorldToScreen(p, Size.X, Size.Y)!.Value;
    private static Vector2 PivotOf(ViewportController view) => ScreenOf(view, view.Editor!.Scene.SelectionPivot()!.Value);

    private static void Keys(ViewportController view, params ViewportKey[] keys)
    {
        foreach (var k in keys) view.KeyDown(k, InputModifiers.None);
    }

    /// <summary>Sweep the mouse around the pivot, counter-clockwise on screen, from where it is to the right of it.</summary>
    private static void Sweep(ViewportController view, float degrees, InputModifiers mods = InputModifiers.None)
    {
        var pivot = PivotOf(view);
        int steps = (int)MathF.Ceiling(MathF.Abs(degrees) / 10f);
        for (int i = 1; i <= steps; i++)
        {
            float a = degrees * i / steps * MathF.PI / 180f;
            view.PointerMove(pivot + new Vector2(MathF.Cos(a), -MathF.Sin(a)) * 100f, mods);
        }
    }

    private static void Near(Vector3 expected, Vector3 actual, float tolerance = 0.01f) =>
        Assert.True(Vector3.Distance(expected, actual) < tolerance, $"expected {expected}, got {actual}");

    // ----- Angles ------------------------------------------------------------------------

    [Fact]
    public void Euler_angles_round_trip_including_straight_up_and_down()
    {
        float[] angles = [-170, -90, -35, 0, 20, 90, 135, 180];
        foreach (float x in angles)
            foreach (float y in angles)
                foreach (float z in angles)
                {
                    var t = Transform.Identity with { RotationDegrees = new Vector3(x, y, z) };
                    var back = t with { RotationDegrees = Transform.EulerDegrees(t.RotationMatrix, near: new Vector3(10, 5, -20)) };
                    foreach (var v in new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ })
                        Near(Vector3.TransformNormal(v, t.RotationMatrix), Vector3.TransformNormal(v, back.RotationMatrix), 1e-3f);
                }
    }

    // ----- Rotate ------------------------------------------------------------------------

    [Fact]
    public void R_Z_90_turns_about_Z_and_undoes()
    {
        var (view, editor, cube) = Setup();
        Keys(view, ViewportKey.R, ViewportKey.Z, ViewportKey.D9, ViewportKey.D0, ViewportKey.Enter);
        Near(new Vector3(0, 0, 90), cube.Transform.RotationDegrees);
        Assert.Equal("Rotate Cube", editor.Undo.UndoLabel);
        // Right-handed: +X turns towards +Y.
        Near(Vector3.UnitY, Vector3.TransformNormal(Vector3.UnitX, cube.Transform.Matrix));

        editor.Undo.Undo();
        Assert.Equal(Vector3.Zero, cube.Transform.RotationDegrees);
    }

    [Fact]
    public void Rotation_follows_the_mouse_around_the_pivot()
    {
        var (view, _, cube) = Setup(); // camera above: Z points towards us
        Keys(view, ViewportKey.R, ViewportKey.Z);
        Sweep(view, 40);
        Near(new Vector3(0, 0, 40), cube.Transform.RotationDegrees, 0.05f);
    }

    [Fact]
    public void An_axis_pointing_away_still_follows_the_mouse()
    {
        var (view, _, cube) = Setup();
        view.ViewTop(opposite: true); // from below, Z points away from us
        view.PointerMove(PivotOf(view) + new Vector2(100, 0), InputModifiers.None);
        Keys(view, ViewportKey.R, ViewportKey.Z);
        Sweep(view, 40);
        Near(new Vector3(0, 0, -40), cube.Transform.RotationDegrees, 0.05f);
    }

    [Fact]
    public void Going_round_more_than_half_a_turn_keeps_counting()
    {
        var (view, _, _) = Setup();
        Keys(view, ViewportKey.R, ViewportKey.Z);
        Sweep(view, 400);
        Assert.Equal(400f, ((RotateOperation)view.Operation!).Degrees, 1);
    }

    [Fact]
    public void Ctrl_rotates_in_5_degree_steps()
    {
        var (view, _, cube) = Setup();
        Keys(view, ViewportKey.R, ViewportKey.Z);
        Sweep(view, 33, InputModifiers.Ctrl);
        Near(new Vector3(0, 0, 35), cube.Transform.RotationDegrees);
    }

    [Fact]
    public void Free_rotation_turns_about_the_line_of_sight()
    {
        var (view, _, cube) = Setup();
        view.ViewFront(); // Blender: without an axis, positive is clockwise on screen
        Keys(view, ViewportKey.R, ViewportKey.D3, ViewportKey.D0, ViewportKey.Enter);
        Near(new Vector3(0, 30, 0), cube.Transform.RotationDegrees);
    }

    [Fact]
    public void Several_objects_orbit_their_shared_middle()
    {
        var (view, editor, cube) = Setup();
        var other = editor.AddPrimitive(PrimitiveKind.Cube, new Vector3(4, 0, 0));
        editor.Scene.SelectAll();
        Keys(view, ViewportKey.R, ViewportKey.Z, ViewportKey.D9, ViewportKey.D0, ViewportKey.Enter);
        Near(new Vector3(2, -2, 0), cube.Transform.Position);
        Near(new Vector3(2, 2, 0), other.Transform.Position);
        Near(new Vector3(0, 0, 90), other.Transform.RotationDegrees);
    }

    // ----- Scale -------------------------------------------------------------------------

    [Fact]
    public void Scale_follows_the_mouses_distance_from_the_pivot()
    {
        var (view, _, cube) = Setup();
        Keys(view, ViewportKey.S);
        view.PointerMove(PivotOf(view) + new Vector2(0, 250), InputModifiers.None);
        Near(new Vector3(2.5f), cube.Transform.Scale);
        view.PointerMove(PivotOf(view) + new Vector2(0, 247), InputModifiers.Ctrl);
        Near(new Vector3(2.5f), cube.Transform.Scale, 1e-4f);
        Keys(view, ViewportKey.Escape);
        Assert.Equal(Vector3.One, cube.Transform.Scale);
    }

    [Fact]
    public void Typed_scale_on_one_axis_and_on_a_plane()
    {
        var (view, _, cube) = Setup();
        Keys(view, ViewportKey.S, ViewportKey.Z, ViewportKey.D2, ViewportKey.Enter);
        Near(new Vector3(1, 1, 2), cube.Transform.Scale);

        view.KeyDown(ViewportKey.S, InputModifiers.None);
        view.KeyDown(ViewportKey.Z, InputModifiers.Shift);
        Keys(view, ViewportKey.D3, ViewportKey.Enter);
        Near(new Vector3(3, 3, 2), cube.Transform.Scale);
    }

    [Fact]
    public void Scaling_several_objects_spreads_them_out()
    {
        var (view, editor, cube) = Setup();
        var other = editor.AddPrimitive(PrimitiveKind.Cube, new Vector3(4, 2, 0));
        editor.Scene.SelectAll();
        Keys(view, ViewportKey.S, ViewportKey.X, ViewportKey.D2, ViewportKey.Enter);
        Near(new Vector3(-2, 0, 0), cube.Transform.Position);
        Near(new Vector3(6, 2, 0), other.Transform.Position);
    }

    // ----- Switching, clearing, doing nothing --------------------------------------------

    [Fact]
    public void Pressing_R_during_G_starts_over_as_a_rotation()
    {
        var (view, editor, cube) = Setup();
        Keys(view, ViewportKey.G, ViewportKey.X, ViewportKey.D5);
        Assert.Equal(5f, cube.Transform.Position.X, 3);
        Keys(view, ViewportKey.R);
        Assert.Equal(Vector3.Zero, cube.Transform.Position);
        Assert.Equal(TransformKind.Rotate, view.Operation!.Kind);
        Keys(view, ViewportKey.X, ViewportKey.D4, ViewportKey.D5, ViewportKey.Enter);
        Near(new Vector3(45, 0, 0), cube.Transform.RotationDegrees);
        editor.Undo.Undo();
        Assert.False(editor.Undo.CanUndo); // one step, not two
    }

    [Fact]
    public void Confirming_without_a_change_leaves_no_undo_step()
    {
        var (view, editor, _) = Setup();
        Keys(view, ViewportKey.R, ViewportKey.Enter, ViewportKey.S, ViewportKey.Enter);
        Assert.False(editor.Undo.CanUndo);
    }

    [Fact]
    public void Alt_R_and_Alt_S_clear_rotation_and_scale()
    {
        var (view, editor, cube) = Setup();
        editor.SetTransform(cube, new Transform(new Vector3(1, 2, 3), new Vector3(10, 20, 30), new Vector3(2)));
        view.KeyDown(ViewportKey.R, InputModifiers.Alt);
        view.KeyDown(ViewportKey.S, InputModifiers.Alt);
        Assert.Equal(new Transform(new Vector3(1, 2, 3), Vector3.Zero, Vector3.One), cube.Transform);
    }

    // ----- Gizmos ------------------------------------------------------------------------

    [Fact]
    public void Dragging_the_Z_ring_turns_the_object_with_the_mouse()
    {
        var (view, _, cube) = Setup();
        view.ViewTop();
        view.Tool = ViewportTool.Rotate;
        var pivot = PivotOf(view);
        float r = TransformGizmo.AxisRingRadius * TransformGizmo.ScreenLength;
        var from = pivot + new Vector2(r, 0);
        view.PointerMove(from, InputModifiers.None);
        Assert.Equal(GizmoHandle.AxisZ, view.HotHandle);

        view.PointerDown(from, PointerButton.Left, InputModifiers.None);
        var to = pivot + new Vector2(0, -r); // a quarter turn counter-clockwise
        view.PointerMove(to, InputModifiers.None);
        view.PointerUp(to, PointerButton.Left);
        Near(new Vector3(0, 0, 90), cube.Transform.RotationDegrees, 0.1f);
        Assert.False(view.IsBusy);
    }

    [Fact]
    public void Edge_on_rings_cannot_be_grabbed_and_the_white_ring_turns_about_the_view()
    {
        var (view, _, _) = Setup();
        view.ViewTop();
        view.Tool = ViewportTool.Rotate;
        var pivot = PivotOf(view);
        view.PointerMove(pivot + new Vector2(40, 0), InputModifiers.None); // on the edge-on Y ring
        Assert.Equal(GizmoHandle.None, view.HotHandle);
        view.PointerMove(pivot + new Vector2(0, TransformGizmo.ViewRingRadius * TransformGizmo.ScreenLength), InputModifiers.None);
        Assert.Equal(GizmoHandle.Center, view.HotHandle);
    }

    [Fact]
    public void Dragging_scale_handles_scales_one_axis_or_evenly()
    {
        var (view, _, cube) = Setup();
        view.Tool = ViewportTool.Scale;
        var pivot = PivotOf(view);
        var gizmo = view.Gizmo!.Value;

        var tip = ScreenOf(view, gizmo.Pivot + Vector3.UnitZ * gizmo.Size * 0.9f);
        Drag(tip, pivot + (tip - pivot) * 2);
        Near(new Vector3(1, 1, 2), cube.Transform.Scale);

        var onRing = pivot + Vector2.Normalize(new Vector2(1, 2)) * TransformGizmo.ScaleRingRadius * TransformGizmo.ScreenLength;
        Drag(onRing, pivot + (onRing - pivot) * 3);
        Near(new Vector3(3, 3, 6), cube.Transform.Scale);

        void Drag(Vector2 from, Vector2 to)
        {
            view.PointerMove(from, InputModifiers.None);
            view.PointerDown(from, PointerButton.Left, InputModifiers.None);
            Assert.True(view.IsBusy);
            view.PointerMove(to, InputModifiers.None);
            view.PointerUp(to, PointerButton.Left);
        }
    }
}
