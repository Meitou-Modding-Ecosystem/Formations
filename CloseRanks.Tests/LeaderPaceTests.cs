namespace CloseRanks.Tests;

/// <summary>
/// The leader's pace (docs/close-ranks.md "Pace"): a travelling leader is capped at its slowest standing guard's top speed, and the cap is lifted
/// when it stops travelling.
/// </summary>
public class LeaderPaceTests
{
    [Fact]
    public void A_travelling_leader_is_capped_at_its_slowest_guard_and_freed_after()
    {
        using var rig = new Rig();
        var leader = rig.Put();
        var fast = rig.Put();
        var slow = rig.Put(maxSpeed: 12);
        var caps = new Dictionary<int, float?>();
        var pace = new LeaderPace((_, _, speed) => caps[leader.Slot] = speed);
        var group = new BodyguardGroup([leader.Slot, fast.Slot, slow.Slot], [leader.Slot]);

        pace.Apply(rig.World, [(leader.Slot, group)]);
        Assert.Equal(12f, caps[leader.Slot]);

        pace.Apply(rig.World, []);
        Assert.Null(caps[leader.Slot]);
    }

    [Fact]
    public void A_guard_far_behind_slows_its_leader_below_the_guards_own_speed_until_it_is_near()
    {
        using var rig = new Rig();
        var leader = rig.Put(1000);
        var far = rig.Put(1000 - LeaderPace.Far - 50, maxSpeed: 40);
        var near = rig.Put(1000 - LeaderPace.Near + 10, maxSpeed: 50);
        var caps = new Dictionary<int, float?>();
        var pace = new LeaderPace((_, _, speed) => caps[leader.Slot] = speed);

        pace.Apply(rig.World, [(leader.Slot, new BodyguardGroup([leader.Slot, far.Slot, near.Slot], [leader.Slot]))]);
        Assert.Equal(40 * LeaderPace.CatchUp, caps[leader.Slot]!.Value, 3);

        pace.Apply(rig.World, [(leader.Slot, new BodyguardGroup([leader.Slot, near.Slot], [leader.Slot]))]);
        Assert.Equal(50f, caps[leader.Slot]);
    }

    [Fact]
    public void The_slowdown_falls_evenly_between_near_and_far()
    {
        Assert.Equal(1f, LeaderPace.Behind(0));
        Assert.Equal(1f, LeaderPace.Behind(LeaderPace.Near));
        Assert.Equal((1 + LeaderPace.CatchUp) / 2, LeaderPace.Behind((LeaderPace.Near + LeaderPace.Far) / 2), 4);
        Assert.Equal(LeaderPace.CatchUp, LeaderPace.Behind(LeaderPace.Far * 3));
    }
}
