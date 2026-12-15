using System.Numerics;
using Monolith.Core.Editing;
using Monolith.Core.Scenes;

namespace Monolith.Core.Tests;

/// <summary>
/// Drives the viewport the way a user does: clicks, key presses and drags at real screen
/// positions, through the real camera projection and picking. Selection is on the right
/// button (Monolith's default, old-school Blender) unless a test says otherwise.
/// </summary>
public class ViewportControllerTests
{
    private static (ViewportController View, Editor Editor, SceneObject Cube) Setup()
    {
        var editor = Editor.WithDefaultScene();
        var view = new ViewportController { Size = new Vector2(1000, 700) };
        view.Editor = editor; // frames the cube
        return (view, editor, editor.Scene.Objects[0]);
    }

    private static Vector2 ScreenOf(ViewportController view, Vector3 world) =>
        view.Camera.WorldToScreen(world, view.Size.X, view.Size.Y)!.Value;

    private static readonly Vector3 CubeCentre = new(0, 0, 1); // 2 m cube resting on the floor, +Z up

    private static void Click(ViewportController view, Vector2 at, PointerButton button = PointerButton.Right, InputModifiers mods = InputModifiers.None)
    {
        view.PointerMove(at, mods);
        view.PointerDown(at, button, mods);
        view.PointerUp(at, button);
    }

    private static void Drag(ViewportController view, Vector2 from, Vector2 to, PointerButton button = PointerButton.Right, InputModifiers mods = InputModifiers.None)
    {
        view.PointerMove(from, mods);
        view.PointerDown(from, button, mods);
        view.PointerMove(Vector2.Lerp(from, to, 0.5f), mods);
        view.PointerMove(to, mods);
        view.PointerUp(to, button);
    }

    private static void Keys(ViewportController view, params ViewportKey[] keys)
    {
        foreach (var k in keys) view.KeyDown(k, InputModifiers.None);
    }

    /// <summary>
    /// The 3D point "under the cursor" for a grab started at <paramref name="screen"/>: where the
    /// mouse ray meets the plane through the object's origin facing the camera. Moving the mouse
    /// to the screen position of this point + offset should move the object by exactly offset.
    /// </summary>
    private static Vector3 GrabPoint(ViewportController view, Vector2 screen, Vector3 pivot)
    {
        var ray = view.Camera.ScreenRay(screen.X, screen.Y, view.Size.X, view.Size.Y);
        return ray.At(ray.IntersectPlane(pivot, view.Camera.Forward)!.Value);
    }

    // ----- Selecting ---------------------------------------------------------------------

    [Fact]
    public void Right_click_selects_and_right_click_on_empty_space_deselects()
    {
        var (view, editor, cube) = Setup();

        Click(view, new Vector2(20, 20));
        Assert.Empty(editor.Scene.Selected);

        Click(view, ScreenOf(view, CubeCentre));
        Assert.True(editor.Scene.IsSelected(cube));
        Assert.Same(cube, editor.Scene.Active);
    }

    [Fact]
    public void Left_click_does_not_select_in_right_click_mode()
    {
        var (view, editor, _) = Setup();
        editor.Scene.ClearSelection();
        Click(view, ScreenOf(view, CubeCentre), PointerButton.Left);
        Assert.Empty(editor.Scene.Selected);
    }

    [Fact]
    public void Left_click_selects_when_the_setting_says_left()
    {
        var (view, editor, cube) = Setup();
        view.SelectWithRight = false;
        editor.Scene.ClearSelection();

        Click(view, ScreenOf(view, CubeCentre), PointerButton.Right);
        Assert.Empty(editor.Scene.Selected);
        Click(view, ScreenOf(view, CubeCentre), PointerButton.Left);
        Assert.True(editor.Scene.IsSelected(cube));
    }

    [Fact]
    public void Shift_click_adds_to_selection()
    {
        var (view, editor, cube) = Setup();
        var plane = editor.AddPrimitive(PrimitiveKind.Plane, new Vector3(4, 0, 0));
        editor.Scene.ClearSelection();
        view.FrameAll();

        Click(view, ScreenOf(view, CubeCentre));
        Click(view, ScreenOf(view, new Vector3(4, 0, 0)), mods: InputModifiers.Shift);

        Assert.True(editor.Scene.IsSelected(cube));
        Assert.True(editor.Scene.IsSelected(plane));
        Assert.Same(plane, editor.Scene.Active);
    }

    [Fact]
    public void Dragging_box_selects_and_Shift_adds_and_Ctrl_takes_away()
    {
        var (view, editor, cube) = Setup();
        var plane = editor.AddPrimitive(PrimitiveKind.Plane, new Vector3(5, 0, 0));
        editor.Scene.ClearSelection();
        view.FrameAll();

        var cubeAt = ScreenOf(view, CubeCentre);
        var planeAt = ScreenOf(view, new Vector3(5, 0, 0));

        // A small box around the middle of the cube only.
        Drag(view, cubeAt - new Vector2(10, 10), cubeAt + new Vector2(10, 10));
        Assert.Equal([cube], editor.Scene.Selected);

        // Shift: add the plane.
        Drag(view, planeAt - new Vector2(8, 8), planeAt + new Vector2(8, 8), mods: InputModifiers.Shift);
        Assert.Equal(2, editor.Scene.Selected.Count);

        // Ctrl: take the cube away.
        Drag(view, cubeAt - new Vector2(10, 10), cubeAt + new Vector2(10, 10), mods: InputModifiers.Ctrl);
        Assert.Equal([plane], editor.Scene.Selected);

        // A box over empty space replaces the selection with nothing.
        Drag(view, new Vector2(5, 5), new Vector2(40, 40));
        Assert.Empty(editor.Scene.Selected);
    }

    [Fact]
    public void The_box_is_reported_while_dragging()
    {
        var (view, _, _) = Setup();
        view.PointerDown(new Vector2(100, 100), PointerButton.Right, InputModifiers.None);
        Assert.Null(view.SelectionBox); // not yet: could still be a click
        view.PointerMove(new Vector2(160, 140), InputModifiers.None);
        Assert.Equal((new Vector2(100, 100), new Vector2(160, 140)), view.SelectionBox);
        view.PointerUp(new Vector2(160, 140), PointerButton.Right);
        Assert.Null(view.SelectionBox);
    }

    // ----- Moving with G -----------------------------------------------------------------

    [Fact]
    public void G_then_X_then_click_moves_along_X_only_and_is_undoable()
    {
        var (view, editor, cube) = Setup();
        var start = ScreenOf(view, CubeCentre);
        view.PointerMove(start, InputModifiers.None);

        Assert.True(view.KeyDown(ViewportKey.G, InputModifiers.None));
        Assert.True(view.IsBusy);
        view.KeyDown(ViewportKey.X, InputModifiers.None);
        Assert.Equal(0, view.Move!.Axis);

        var target = ScreenOf(view, GrabPoint(view, start, Vector3.Zero) + new Vector3(3, 0, 0));
        view.PointerMove(target, InputModifiers.None);
        view.PointerDown(target, PointerButton.Left, InputModifiers.None); // confirm

        Assert.False(view.IsBusy);
        Assert.Equal(3f, cube.Transform.Position.X, 2);
        Assert.Equal(0f, cube.Transform.Position.Y, 4);
        Assert.Equal(0f, cube.Transform.Position.Z, 4);

        editor.Undo.Undo();
        Assert.Equal(Vector3.Zero, cube.Transform.Position);
    }

    [Fact]
    public void Typing_a_number_moves_exactly_that_far()
    {
        var (view, _, cube) = Setup();
        view.PointerMove(ScreenOf(view, CubeCentre), InputModifiers.None);

        // G Z 1 . 5 Enter → up 1.5 m
        Keys(view, ViewportKey.G, ViewportKey.Z, ViewportKey.D1, ViewportKey.Period, ViewportKey.D5);
        Assert.Equal(1.5f, cube.Transform.Position.Z, 4);
        view.KeyDown(ViewportKey.Minus, InputModifiers.None); // flips the sign
        Assert.Equal(-1.5f, cube.Transform.Position.Z, 4);
        Keys(view, ViewportKey.Minus, ViewportKey.Backspace, ViewportKey.Enter); // 1. → 1
        Assert.Equal(1f, cube.Transform.Position.Z, 4);
        Assert.Equal(0f, cube.Transform.Position.X, 4);
    }

    [Fact]
    public void Typing_without_an_axis_moves_along_X()
    {
        var (view, _, cube) = Setup();
        view.PointerMove(ScreenOf(view, CubeCentre), InputModifiers.None);
        Keys(view, ViewportKey.G, ViewportKey.Numpad2, ViewportKey.Enter);
        Assert.Equal(new Vector3(2, 0, 0), cube.Transform.Position);
    }

    [Fact]
    public void Shift_Z_moves_on_the_floor_plane_only()
    {
        var (view, _, cube) = Setup();
        var start = ScreenOf(view, CubeCentre);
        view.PointerMove(start, InputModifiers.None);
        view.KeyDown(ViewportKey.G, InputModifiers.None);
        view.KeyDown(ViewportKey.Z, InputModifiers.Shift);
        Assert.Equal(MoveConstraint.Plane, view.Move!.Constraint);

        view.PointerMove(start + new Vector2(120, 60), InputModifiers.None);
        Assert.Equal(0f, cube.Transform.Position.Z, 4);
        Assert.NotEqual(0f, cube.Transform.Position.X);
        view.KeyDown(ViewportKey.Enter, InputModifiers.None);
    }

    [Fact]
    public void Holding_the_middle_button_picks_the_axis_you_move_towards()
    {
        var (view, _, _) = Setup();
        var start = ScreenOf(view, CubeCentre);
        view.PointerMove(start, InputModifiers.None);
        view.KeyDown(ViewportKey.G, InputModifiers.None);

        // Middle-drag straight up the screen: towards +Z, which points up on screen.
        view.PointerDown(start, PointerButton.Middle, InputModifiers.None);
        view.PointerMove(start + new Vector2(0, -40), InputModifiers.None);
        Assert.Equal(2, view.Move!.Axis);
        view.PointerUp(start + new Vector2(0, -40), PointerButton.Middle);
        Assert.Equal(2, view.Move.Axis); // stays picked after letting go

        // A middle click (no movement) frees it again.
        var here = start + new Vector2(0, -40);
        view.PointerDown(here, PointerButton.Middle, InputModifiers.None);
        view.PointerUp(here, PointerButton.Middle);
        Assert.Equal(MoveConstraint.Free, view.Move.Constraint);
        view.KeyDown(ViewportKey.Escape, InputModifiers.None);
    }

    [Fact]
    public void Ctrl_moves_in_steps_of_10_cm()
    {
        var (view, _, cube) = Setup();
        var start = ScreenOf(view, CubeCentre);
        view.PointerMove(start, InputModifiers.None);
        view.KeyDown(ViewportKey.G, InputModifiers.None);
        view.KeyDown(ViewportKey.X, InputModifiers.None);
        view.PointerMove(ScreenOf(view, GrabPoint(view, start, Vector3.Zero) + new Vector3(2.34f, 0, 0)), InputModifiers.Ctrl);
        Assert.Equal(2.3f, cube.Transform.Position.X, 3);
    }

    [Fact]
    public void Locking_an_axis_mid_grab_keeps_following_the_cursor()
    {
        var (view, _, cube) = Setup();
        var start = ScreenOf(view, CubeCentre);
        view.PointerMove(start, InputModifiers.None);
        view.KeyDown(ViewportKey.G, InputModifiers.None);

        var wander = start + new Vector2(60, -25);
        view.PointerMove(wander, InputModifiers.None);
        var before = cube.Transform.Position;
        view.KeyDown(ViewportKey.Y, InputModifiers.None);
        var afterLock = cube.Transform.Position;
        Assert.Equal(before.Y, afterLock.Y, 3);
        Assert.Equal(0f, afterLock.X, 3);

        var here = GrabPoint(view, wander, before);
        view.PointerMove(ScreenOf(view, here + new Vector3(0, 1.5f, 0)), InputModifiers.None);
        Assert.Equal(afterLock.Y + 1.5f, cube.Transform.Position.Y, 2);
    }

    [Fact]
    public void Escape_and_right_click_cancel_a_grab()
    {
        var (view, editor, cube) = Setup();
        view.PointerMove(ScreenOf(view, CubeCentre), InputModifiers.None);

        view.KeyDown(ViewportKey.G, InputModifiers.None);
        view.PointerMove(ScreenOf(view, CubeCentre) + new Vector2(150, 40), InputModifiers.None);
        Assert.NotEqual(Vector3.Zero, cube.Transform.Position);
        view.KeyDown(ViewportKey.Escape, InputModifiers.None);
        Assert.Equal(Vector3.Zero, cube.Transform.Position);

        view.KeyDown(ViewportKey.G, InputModifiers.None);
        view.PointerMove(ScreenOf(view, CubeCentre) + new Vector2(-120, 10), InputModifiers.None);
        view.PointerDown(Vector2.Zero, PointerButton.Right, InputModifiers.None);
        Assert.Equal(Vector3.Zero, cube.Transform.Position);
        Assert.False(editor.Undo.CanUndo);
    }

    // ----- Gizmo -------------------------------------------------------------------------

    [Fact]
    public void Dragging_the_Z_gizmo_arrow_lifts_the_object()
    {
        var (view, _, cube) = Setup();
        view.Tool = ViewportTool.Move;
        var gizmo = view.Gizmo!.Value;

        var tip = ScreenOf(view, gizmo.Pivot + Vector3.UnitZ * gizmo.Size * 0.9f);
        view.PointerMove(tip, InputModifiers.None);
        Assert.Equal(GizmoHandle.AxisZ, view.HotHandle);

        view.PointerDown(tip, PointerButton.Left, InputModifiers.None);
        Assert.True(view.IsBusy);
        var lifted = ScreenOf(view, gizmo.Pivot + Vector3.UnitZ * (gizmo.Size * 0.9f + 1.5f));
        view.PointerMove(lifted, InputModifiers.None);
        view.PointerUp(lifted, PointerButton.Left);

        Assert.False(view.IsBusy);
        Assert.Equal(1.5f, cube.Transform.Position.Z, 2);
        Assert.Equal(0f, cube.Transform.Position.X, 4);
        Assert.Equal(0f, cube.Transform.Position.Y, 4);
    }

    [Fact]
    public void Gizmo_is_only_shown_for_move_tool_with_a_selection()
    {
        var (view, editor, _) = Setup();
        Assert.Null(view.Gizmo);
        view.Tool = ViewportTool.Move;
        Assert.NotNull(view.Gizmo);
        editor.Scene.ClearSelection();
        Assert.Null(view.Gizmo);
    }

    // ----- Object keys -------------------------------------------------------------------

    [Fact]
    public void Shift_D_duplicates_and_starts_moving_the_copy()
    {
        var (view, editor, cube) = Setup();
        var start = ScreenOf(view, CubeCentre);
        view.PointerMove(start, InputModifiers.None);
        view.KeyDown(ViewportKey.D, InputModifiers.Shift);

        Assert.Equal(2, editor.Scene.Objects.Count);
        Assert.True(view.IsBusy);
        var copy = editor.Scene.Active!;
        Assert.NotSame(cube, copy);

        view.KeyDown(ViewportKey.Y, InputModifiers.None);
        view.PointerMove(ScreenOf(view, GrabPoint(view, start, Vector3.Zero) + new Vector3(0, 2, 0)), InputModifiers.None);
        view.KeyDown(ViewportKey.Enter, InputModifiers.None);

        Assert.Equal(Vector3.Zero, cube.Transform.Position);
        Assert.Equal(2f, copy.Transform.Position.Y, 2);
    }

    [Fact]
    public void X_deletes_A_selects_all_Ctrl_I_inverts()
    {
        var (view, editor, cube) = Setup();
        var plane = editor.AddPrimitive(PrimitiveKind.Plane, new Vector3(5, 0, 0));
        view.KeyDown(ViewportKey.I, InputModifiers.Ctrl);
        Assert.Equal([cube], editor.Scene.Selected);
        view.KeyDown(ViewportKey.A, InputModifiers.None);
        Assert.Equal(2, editor.Scene.Selected.Count);
        view.KeyDown(ViewportKey.X, InputModifiers.None);
        Assert.Empty(editor.Scene.Objects);
        Assert.NotNull(plane);
    }

    [Fact]
    public void H_hides_Alt_H_shows_and_reselects_Shift_H_hides_others()
    {
        var (view, editor, cube) = Setup();
        var plane = editor.AddPrimitive(PrimitiveKind.Plane, new Vector3(5, 0, 0)); // selected

        view.KeyDown(ViewportKey.H, InputModifiers.Shift);
        Assert.False(cube.Visible);
        Assert.True(plane.Visible);

        view.KeyDown(ViewportKey.H, InputModifiers.None);
        Assert.False(plane.Visible);
        Assert.Empty(editor.Scene.Selected);

        view.KeyDown(ViewportKey.H, InputModifiers.Alt);
        Assert.True(cube.Visible && plane.Visible);
        Assert.Equal(2, editor.Scene.Selected.Count);
    }

    [Fact]
    public void Alt_G_puts_the_selection_back_at_the_origin()
    {
        var (view, editor, cube) = Setup();
        editor.SetTransform(cube, cube.Transform with { Position = new Vector3(3, 4, 5) });
        view.KeyDown(ViewportKey.G, InputModifiers.Alt);
        Assert.Equal(Vector3.Zero, cube.Transform.Position);
        editor.Undo.Undo();
        Assert.Equal(new Vector3(3, 4, 5), cube.Transform.Position);
    }

    [Fact]
    public void Shift_A_F2_and_F1_ask_the_UI()
    {
        var (view, _, _) = Setup();
        Vector2? addAt = null;
        bool rename = false, help = false;
        view.AddMenuRequested += p => addAt = p;
        view.RenameRequested += () => rename = true;
        view.HelpRequested += () => help = true;

        view.PointerMove(new Vector2(300, 200), InputModifiers.None);
        view.KeyDown(ViewportKey.A, InputModifiers.Shift);
        view.KeyDown(ViewportKey.F2, InputModifiers.None);
        view.KeyDown(ViewportKey.F1, InputModifiers.None);

        Assert.Equal(new Vector2(300, 200), addAt);
        Assert.True(rename);
        Assert.True(help);
    }

    // ----- View --------------------------------------------------------------------------

    [Fact]
    public void Numpad_views_go_orthographic_and_orbiting_returns_to_perspective()
    {
        var (view, _, _) = Setup();
        view.KeyDown(ViewportKey.Numpad1, InputModifiers.None);
        Assert.True(view.Camera.Orthographic);
        Assert.Equal("Front Orthographic", view.ViewName);

        view.KeyDown(ViewportKey.Numpad7, InputModifiers.Ctrl);
        Assert.Equal("Bottom Orthographic", view.ViewName);

        view.PointerDown(new Vector2(500, 350), PointerButton.Middle, InputModifiers.None);
        view.PointerMove(new Vector2(540, 350), InputModifiers.None);
        view.PointerUp(new Vector2(540, 350), PointerButton.Middle);
        Assert.False(view.Camera.Orthographic);
        Assert.Equal("User Perspective", view.ViewName);

        view.KeyDown(ViewportKey.Numpad5, InputModifiers.None);
        Assert.True(view.Camera.Orthographic);
        Assert.Equal("User Orthographic", view.ViewName);
    }

    [Fact]
    public void Numpad_period_frames_the_selection_and_Home_frames_everything()
    {
        var (view, editor, cube) = Setup();
        editor.AddPrimitive(PrimitiveKind.Cube, new Vector3(20, 0, 0)); // selected, far away
        view.KeyDown(ViewportKey.NumpadDecimal, InputModifiers.None);
        Assert.Equal(20f, view.Camera.Target.X, 3);

        view.KeyDown(ViewportKey.Home, InputModifiers.None);
        Assert.Equal(10f, view.Camera.Target.X, 3); // middle of both cubes
        Assert.NotNull(cube);
    }
}
