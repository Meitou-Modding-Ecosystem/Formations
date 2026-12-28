using Meitou.Simulation.Movement;

namespace CloseRanks.Tests;

/// <summary>
/// The leader's pace (docs/close-ranks.md "Pace"): a travelling leader is capped at its slowest standing guard's top speed or the walk or jog a
/// guard is set to, and the cap is lifted when it stops travelling.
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

    [Theory]
    [InlineData(SpeedMode.Walk, 15f)]
    [InlineData(SpeedMode.Run, SpeedMode.RunCap)]
    public void A_guard_set_to_walk_or_jog_sets_the_pace_and_is_named_its_pacer(byte mode, float expected)
    {
        using var rig = new Rig();
        var leader = rig.Put();
        var fast = rig.Put(maxSpeed: 80);
        var walker = rig.Put(maxSpeed: 80, speedMode: mode);
        var caps = new Dictionary<int, float?>();
        var pace = new LeaderPace((_, _, speed) => caps[leader.Slot] = speed);

        pace.Apply(rig.World, [(leader.Slot, new BodyguardGroup([leader.Slot, fast.Slot, walker.Slot], [leader.Slot]))]);

        Assert.Equal(expected, caps[leader.Slot]);
        Assert.Equal(walker.Slot, pace.Pacers[leader.Slot]);
    }

    [Theory]
    [InlineData(SpeedMode.Free)]
    [InlineData(SpeedMode.Group)]
    public void A_guard_set_to_run_or_group_speed_counts_at_its_top_speed(byte mode)
    {
        using var rig = new Rig();
        var leader = rig.Put();
        var guard = rig.Put(maxSpeed: 80, speedMode: mode);
        var caps = new Dictionary<int, float?>();
        var pace = new LeaderPace((_, _, speed) => caps[leader.Slot] = speed);

        pace.Apply(rig.World, [(leader.Slot, new BodyguardGroup([leader.Slot, guard.Slot], [leader.Slot]))]);

        Assert.Equal(80f, caps[leader.Slot]);
        Assert.Empty(pace.Pacers);
    }

    [Theory]
    [InlineData(SpeedMode.Walk)]
    [InlineData(SpeedMode.Run)]
    public void A_hired_guard_whose_ai_walks_or_jogs_counts_at_its_top_speed(byte mode)
    {
        using var rig = new Rig();
        var leader = rig.Put();
        var hired = rig.Put(player: false, maxSpeed: 80, speedMode: mode);
        var caps = new Dictionary<int, float?>();
        var pace = new LeaderPace((_, _, speed) => caps[leader.Slot] = speed);

        pace.Apply(rig.World, [(leader.Slot, new BodyguardGroup([leader.Slot, hired.Slot], [leader.Slot]))]);

        Assert.Equal(80f, caps[leader.Slot]);
        Assert.Empty(pace.Pacers);
    }

    [Fact]
    public void A_jogging_guard_slower_than_a_jog_is_paced_by_its_top_speed_and_no_one_is_its_pacer()
    {
        using var rig = new Rig();
        var leader = rig.Put();
        var jogger = rig.Put(maxSpeed: 40, speedMode: SpeedMode.Run);
        var caps = new Dictionary<int, float?>();
        var pace = new LeaderPace((_, _, speed) => caps[leader.Slot] = speed);

        pace.Apply(rig.World, [(leader.Slot, new BodyguardGroup([leader.Slot, jogger.Slot], [leader.Slot]))]);

        Assert.Equal(40f, caps[leader.Slot]);
        Assert.Empty(pace.Pacers);
    }

    [Fact]
    public void Lifting_the_caps_forgets_the_pacers()
    {
        using var rig = new Rig();
        var leader = rig.Put();
        var walker = rig.Put(speedMode: SpeedMode.Walk);
        var pace = new LeaderPace((_, _, _) => { });

        pace.Apply(rig.World, [(leader.Slot, new BodyguardGroup([leader.Slot, walker.Slot], [leader.Slot]))]);
        pace.Clear(rig.World);

        Assert.Empty(pace.Pacers);
    }
}
