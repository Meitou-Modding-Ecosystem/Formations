using System.Numerics;
using Meitou.Simulation;

namespace Formations.Tests;

/// <summary>
/// Followers' stations in the squad's shape (docs/formations.md "Following"): the engine's slot frame, X behind the leader and Y across, the leader
/// at the origin at the front's middle.
/// </summary>
public sealed class FollowSlotsTests
{
    /// <summary>
    /// Body radii of <paramref name="count"/> people.
    /// </summary>
    static float[] People(int count) => [.. Enumerable.Repeat(FormationLayout.HumanRadius, count)];

    [Theory]
    [InlineData(FormationShape.Line)]
    [InlineData(FormationShape.Box)]
    [InlineData(FormationShape.Circle)]
    [InlineData(FormationShape.Wedge)]
    [InlineData(FormationShape.Column)]
    public void The_leader_is_the_origin_and_no_two_bodies_overlap(FormationShape shape)
    {
        float[] radii = [4, 4, 7, 4, 10, 4, 4, 4, 4];
        var slots = FollowSlots.Of(shape, radii, 0);

        Assert.Equal(Vector2.Zero, slots[0]);
        for (int a = 0; a < slots.Length; a++)
            for (int b = a + 1; b < slots.Length; b++)
                Assert.True(Vector2.Distance(slots[a], slots[b]) >= radii[a] + radii[b] - 1e-3f, $"{shape}: {a} and {b}");
    }

    [Fact]
    public void A_line_marches_abreast_with_the_leader_in_the_middle()
    {
        var slots = FollowSlots.Of(FormationShape.Line, People(5), 0);

        Assert.All(slots, s => Assert.Equal(0, s.X, 3));
        Assert.Equal(2, slots.Count(s => s.Y < 0));
        Assert.Equal(2, slots.Count(s => s.Y > 0));
        Assert.Equal(2 * FormationLayout.HumanRadius + FollowSlots.Gap, slots.Where(s => s.Y > 0).Min(s => s.Y), 3);
    }

    [Theory]
    [InlineData(FormationShape.Box)]
    [InlineData(FormationShape.Wedge)]
    [InlineData(FormationShape.Column)]
    public void The_rest_of_a_squad_falls_in_behind_its_leader(FormationShape shape)
    {
        var slots = FollowSlots.Of(shape, People(9), 0);

        Assert.All(slots, s => Assert.True(s.X >= -1e-3f, $"{shape}: {s} is ahead of the leader"));
        Assert.Contains(slots, s => s.X > 1);
    }

    [Fact]
    public void A_wedge_fans_back_to_both_sides()
    {
        var slots = FollowSlots.Of(FormationShape.Wedge, People(7), 0);

        Assert.Equal(3, slots.Count(s => s.Y < 0));
        Assert.Equal(3, slots.Count(s => s.Y > 0));
    }

    [Fact]
    public void A_lone_leader_has_only_its_own_place()
    {
        Assert.Equal([Vector2.Zero], FollowSlots.Of(FormationShape.Box, People(1), 0));
    }

    [Fact]
    public void The_command_lists_every_follower_but_not_the_leader()
    {
        (CharacterId, float)[] members = [(new(1, 0), 4), (new(2, 0), 4), (new(3, 0), 10)];

        var slots = FollowShapes.Slots(FormationShape.Line, members);

        Assert.Equal(2, slots.Count);
        Assert.False(slots.ContainsKey(new(1, 0)));
        Assert.True(slots.ContainsKey(new(2, 0)) && slots.ContainsKey(new(3, 0)));
    }

    /// <summary>
    /// A command shaped as the engine's.
    /// </summary>
    sealed record Shaped(int Squad, IReadOnlyDictionary<CharacterId, Vector2>? Slots) : SimCommand;

    [Fact]
    public void The_engine_command_is_found_only_when_it_has_the_squad_and_slots_constructor()
    {
        Assert.NotNull(FollowShapes.ConstructorOf(typeof(Shaped)));
        Assert.Null(FollowShapes.ConstructorOf(null));
        Assert.Null(FollowShapes.ConstructorOf(typeof(string)));
        Assert.True(new FollowShapes(typeof(Shaped)).Available);
        Assert.False(new FollowShapes(null).Available);
    }

    [Fact]
    public void The_places_are_laid_around_the_mate_the_others_follow_not_the_leader()
    {
        CharacterId miu = new(1, 0), zule = new(2, 0), glass = new(3, 0), taban = new(4, 0);

        var head = FollowShapes.Head(miu, [(miu, zule), (zule, CharacterId.None), (glass, zule), (taban, zule)]);

        Assert.Equal(zule, head);
    }

    [Fact]
    public void With_nobody_following_a_mate_the_places_are_laid_around_the_leader()
    {
        CharacterId miu = new(1, 0), zule = new(2, 0), outsider = new(9, 0);

        Assert.Equal(miu, FollowShapes.Head(miu, [(miu, CharacterId.None), (zule, CharacterId.None)]));
        Assert.Equal(miu, FollowShapes.Head(miu, [(miu, CharacterId.None), (zule, outsider)]));   // following someone outside the squad
    }

    [Fact]
    public void On_a_tie_the_mate_the_leader_follows_is_the_head()
    {
        CharacterId miu = new(1, 0), zule = new(2, 0), glass = new(3, 0), taban = new(4, 0);

        var head = FollowShapes.Head(miu, [(miu, taban), (zule, glass), (glass, CharacterId.None), (taban, CharacterId.None)]);

        Assert.Equal(taban, head);
    }

    [Theory]
    [InlineData(FormationShape.Line)]
    [InlineData(FormationShape.Box)]
    [InlineData(FormationShape.Circle)]
    [InlineData(FormationShape.Wedge)]
    [InlineData(FormationShape.Column)]
    public void A_leader_ahead_walks_alone_in_front_with_the_whole_shape_behind(FormationShape shape)
    {
        float[] radii = [4, 4, 7, 4, 10, 4, 4, 4, 4];

        var slots = FollowSlots.Of(shape, radii, 0, ahead: true);

        Assert.Equal(Vector2.Zero, slots[0]);
        for (int i = 1; i < slots.Length; i++)
            Assert.True(slots[i].X - radii[i] >= radii[0] + FollowSlots.Gap - 1e-3f, $"{shape}: {i} at {slots[i]} is not behind the leader");
        Assert.Equal(radii[0] + FollowSlots.Gap, Enumerable.Range(1, 8).Min(i => slots[i].X - radii[i]), 3);   // the shape's front a gap behind
        for (int a = 1; a < slots.Length; a++)
            for (int b = a + 1; b < slots.Length; b++)
                Assert.True(Vector2.Distance(slots[a], slots[b]) >= radii[a] + radii[b] - 1e-3f, $"{shape}: {a} and {b}");
    }

    [Fact]
    public void A_circle_behind_its_leader_keeps_every_other_member_on_the_ring()
    {
        var slots = FollowSlots.Of(FormationShape.Circle, People(9), 0, ahead: true);
        var ring = slots[1..];
        var centre = new Vector2(ring.Average(s => s.X), ring.Average(s => s.Y));

        float radius = Vector2.Distance(ring[0], centre);
        Assert.All(ring, s => Assert.Equal(radius, Vector2.Distance(s, centre), 2));
        Assert.True(centre.X > radius, "the ring is behind the leader");
        Assert.Equal(0, centre.Y, 2);
    }

    [Theory]
    [InlineData(FormationShape.Line)]
    [InlineData(FormationShape.Box)]
    [InlineData(FormationShape.Circle)]
    [InlineData(FormationShape.Column)]
    public void A_drags_spacing_spreads_the_followers_that_far_apart(FormationShape shape)
    {
        var tight = FollowSlots.Of(shape, People(9), 0, ahead: false, gap: FollowSlots.Gap);
        var wide = FollowSlots.Of(shape, People(9), 0, ahead: false, gap: 20);

        Assert.Equal(20, SquadSpacing.Of(wide, People(9))!.Value, 1);
        Assert.Equal(FollowSlots.Gap, SquadSpacing.Of(tight, People(9))!.Value, 1);
    }

    [Fact]
    public void The_spacing_of_a_line_is_the_gap_between_neighbours()
    {
        Vector2[] places = [new(0, 0), new(20, 0), new(40, 0), new(60, 0)];

        Assert.Equal(12, SquadSpacing.Of(places, People(4))!.Value, 3);
        Assert.Null(SquadSpacing.Of([Vector2.Zero], People(1)));
        Assert.Equal(SquadSpacing.MaxGap, SquadSpacing.Of([new(0, 0), new(500, 0)], People(2))!.Value);
    }

    [Fact]
    public void A_formations_spacing_is_taken_per_squad_and_not_for_a_lone_member()
    {
        CharacterId a = new(1, 0), b = new(2, 0), c = new(3, 0), d = new(4, 0);
        var step = new FormationStep(FormationStepKind.Formation, default,
            [(a, new(0, 0, 0)), (b, new(18, 0, 0)), (c, new(100, 0, 0)), (d, new(200, 0, 0))], false);
        var squads = new Dictionary<CharacterId, int> { [a] = 5, [b] = 5, [c] = 6, [d] = -1 };

        var gaps = SquadSpacing.BySquad(step, id => squads[id]);

        Assert.Equal(10, Assert.Single(gaps, g => g.Key == 5).Value, 3);
        Assert.False(gaps.ContainsKey(6));
    }
}
