using System.Numerics;

namespace Formations.Tests;

/// <summary>
/// The formation's places (docs/formations.md "Layout"): one rank along the drag, spacing growing with its length within the limits, extra ranks
/// behind on the squad's side when the line is short, and characters taking places without crossing.
/// </summary>
public sealed class FormationLayoutTests
{
    [Fact]
    public void A_long_enough_drag_puts_everyone_in_one_rank_spread_evenly_along_it()
    {
        var layout = FormationLayout.Of(new(0, 0), new(60, 0), 4, rear: new(30, -50));

        Assert.Equal([4], layout.Ranks);
        Assert.Equal(20, layout.Spacing, 3);
        Assert.Equal([new(0, 0), new(20, 0), new(40, 0), new(60, 0)], layout.Places);
    }

    [Fact]
    public void A_longer_drag_spaces_the_characters_further_apart()
    {
        var shorter = FormationLayout.Of(new(0, 0), new(30, 0), 4, new(15, -50));
        var longer = FormationLayout.Of(new(0, 0), new(90, 0), 4, new(45, -50));

        Assert.True(longer.Spacing > shorter.Spacing);
    }

    [Fact]
    public void The_spacing_stops_at_its_widest_and_the_line_stays_centred_on_the_drag()
    {
        var layout = FormationLayout.Of(new(0, 0), new(1000, 0), 3, new(500, -50));

        Assert.Equal(FormationLayout.MaxSpacing, layout.Spacing, 3);
        Assert.Equal(new Vector2(500, 0), layout.Places[1]);
    }

    [Fact]
    public void A_short_drag_adds_ranks_behind_the_front_on_the_side_the_squad_comes_from()
    {
        var layout = FormationLayout.Of(new(0, 0), new(FormationLayout.MinSpacing * 2, 0), 5, rear: new(0, -100));

        Assert.Equal([3, 2], layout.Ranks);
        Assert.Equal(new Vector2(0, -1), layout.Back);
        Assert.All(layout.Places.Skip(3), p => Assert.True(p.Y < 0));
    }

    [Fact]
    public void No_two_places_are_closer_than_the_least_spacing()
    {
        var layout = FormationLayout.Of(new(0, 0), new(3, 4), 9, new(-20, 0));

        foreach (var a in layout.Places)
            foreach (var b in layout.Places)
                if (a != b) Assert.True(Vector2.Distance(a, b) >= FormationLayout.MinSpacing - 1e-3f);
    }

    [Fact]
    public void Characters_keep_their_order_along_the_front_so_their_paths_do_not_cross()
    {
        var layout = FormationLayout.Of(new(0, 0), new(60, 0), 3, new(30, -50));
        Vector2[] standing = [new(55, -40), new(5, -40), new(30, -40)];

        Assert.Equal([2, 0, 1], layout.Assign(standing));
    }

    [Fact]
    public void The_characters_nearest_the_front_fill_the_front_rank()
    {
        var layout = FormationLayout.Of(new(0, 0), new(FormationLayout.MinSpacing, 0), 4, new(0, -100));
        Vector2[] standing = [new(0, -90), new(0, -10), new(8, -95), new(8, -12)];

        var slots = layout.Assign(standing);

        Assert.True(slots[1] < 2 && slots[3] < 2);
        Assert.True(slots[0] >= 2 && slots[2] >= 2);
    }
}
