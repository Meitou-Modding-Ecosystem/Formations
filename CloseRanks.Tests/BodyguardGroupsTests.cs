namespace CloseRanks.Tests;

/// <summary>
/// The bodyguard groups (docs/close-ranks.md "Groups"): chains of guards make one group whatever the squads, the leaders are those who guard nobody,
/// and only living player characters count.
/// </summary>
public class BodyguardGroupsTests
{
    [Fact]
    public void A_guard_of_a_guard_joins_the_group_and_only_the_guarded_one_leads()
    {
        using var rig = new Rig();
        var leader = rig.Put();
        var guard = rig.Put();
        var guardsGuard = rig.Put();
        var second = rig.Put();
        rig.Guard(guard, leader);
        rig.Guard(guardsGuard, guard);
        rig.Guard(second, leader);

        var group = Assert.Single(BodyguardGroups.Of(rig.World));

        Assert.Equal([leader.Slot, guard.Slot, guardsGuard.Slot, second.Slot], group.Members);
        Assert.Equal([leader.Slot], group.Leaders);
    }

    [Fact]
    public void Separate_chains_are_separate_groups_and_guards_of_each_other_lead_nothing()
    {
        using var rig = new Rig();
        var a = rig.Put();
        var b = rig.Put();
        var c = rig.Put();
        var d = rig.Put();
        rig.Put();
        rig.Guard(b, a);
        rig.Guard(c, d);
        rig.Guard(d, c);

        var groups = BodyguardGroups.Of(rig.World);

        Assert.Equal(2, groups.Count);
        Assert.Equal([a.Slot], groups[0].Leaders);
        Assert.Empty(groups[1].Leaders);
    }

    [Fact]
    public void An_npc_guard_makes_no_group()
    {
        using var rig = new Rig();
        var leader = rig.Put();
        var npc = rig.Put(player: false);
        rig.Guard(npc, leader);

        Assert.Empty(BodyguardGroups.Of(rig.World));
    }
}
