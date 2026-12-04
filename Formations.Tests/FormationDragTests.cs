using System.Numerics;
using Meitou.Simulation;

namespace Formations.Tests;

/// <summary>
/// Following a right press (docs/formations.md "Dragging"): a click stays the game's move, a drag previews and then orders the formation, and a
/// single character is left to the game.
/// </summary>
public sealed class FormationDragTests
{
    /// <summary>
    /// Two characters standing behind the line the tests drag.
    /// </summary>
    static readonly CharacterId[] Pair = [new(1, 0), new(2, 0)];

    /// <summary>
    /// The ground under a pixel: one world unit per pixel, at height 5.
    /// </summary>
    static Vector3? Ground(Vector2 p) => new Vector3(p.X, 5, p.Y);

    /// <summary>
    /// Where the pair stands: below the dragged line.
    /// </summary>
    static Vector3? Standing(CharacterId id) => new Vector3(id.Slot * 10, 5, 100);

    [Fact]
    public void A_single_character_is_left_to_the_game()
    {
        Assert.False(new FormationDrag().Press(new(0, 0), false, [new(1, 0)]));
    }

    [Fact]
    public void A_click_released_in_place_is_the_plain_move_to_the_press()
    {
        var drag = new FormationDrag();
        drag.Press(new(10, 20), queued: true, Pair);

        var step = drag.Update(held: false, new(12, 21), Ground, Standing);

        Assert.Equal(FormationStepKind.Move, step.Kind);
        Assert.Equal(new Vector3(10, 5, 20), step.Target);
        Assert.True(step.Queued);
        Assert.False(drag.Active);
    }

    [Fact]
    public void Holding_still_shows_nothing_until_the_pointer_moves_past_the_threshold()
    {
        var drag = new FormationDrag();
        drag.Press(new(0, 0), false, Pair);

        Assert.Equal(FormationStepKind.None, drag.Update(true, new(FormationDrag.DragPixels - 1, 0), Ground, Standing).Kind);
        Assert.Equal(FormationStepKind.Preview, drag.Update(true, new(40, 0), Ground, Standing).Kind);
    }

    [Fact]
    public void A_drag_previews_the_places_then_orders_them_on_the_release()
    {
        var drag = new FormationDrag();
        drag.Press(new(0, 0), false, Pair);

        var preview = drag.Update(true, new(40, 0), Ground, Standing);
        var order = drag.Update(false, new(40, 0), Ground, Standing);

        Assert.Equal(FormationStepKind.Formation, order.Kind);
        Assert.Equal(preview.Places, order.Places);
        Assert.Equal(new Vector3(20, 5, 0), order.Target);
        Assert.Contains((Pair[0], new Vector3(0, 5, 0)), order.Places);
        Assert.Contains((Pair[1], new Vector3(40, 5, 0)), order.Places);
    }

    [Fact]
    public void Releasing_off_the_ground_keeps_the_last_line_seen()
    {
        var drag = new FormationDrag();
        drag.Press(new(0, 0), false, Pair);
        drag.Update(true, new(40, 0), Ground, Standing);

        var order = drag.Update(false, new(900, 0), p => p.X > 100 ? null : Ground(p), Standing);

        Assert.Equal(FormationStepKind.Formation, order.Kind);
        Assert.Equal(new Vector3(20, 5, 0), order.Target);
    }

    [Fact]
    public void A_press_off_the_ground_does_nothing()
    {
        var drag = new FormationDrag();
        drag.Press(new(0, 0), false, Pair);

        Assert.Equal(FormationStepKind.None, drag.Update(false, new(0, 0), _ => null, Standing).Kind);
        Assert.False(drag.Active);
    }

    [Fact]
    public void The_formation_faces_away_from_the_side_the_squad_comes_from()
    {
        var drag = new FormationDrag();
        drag.Press(new(0, 0), false, Pair);

        var preview = drag.Update(true, new(40, 0), Ground, Standing);

        Assert.Equal(new Vector2(0, -1), preview.Facing);
    }
}
