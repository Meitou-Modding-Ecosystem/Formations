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
}
