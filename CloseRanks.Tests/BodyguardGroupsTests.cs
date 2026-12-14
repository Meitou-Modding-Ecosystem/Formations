using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Ai;
using Meitou.Data.Save;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Production;
using Meitou.Simulation.Saving;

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

    [Fact]
    public void A_loaded_job_names_its_charge_by_the_saved_handle_until_the_job_pass_finds_it()
    {
        using var rig = new Rig();
        var leader = rig.Put();
        var guard = rig.Put();
        var handle = new Hand(1, 2, 3, 4, 5);
        var state = new FcsRecord();
        var saved = new SaveCharacter(new SavePlatoon(new FcsRecord(), null), new FcsInstance()) { GameState = state };
        saved.Handle = handle;
        rig.Cold(leader).Save = new SavedCharacterLink { Source = saved, PlatoonName = "p", Slot = 0 };
        rig.Cold(guard).Jobs.Add(new PermaJob(TaskType.Bodyguard, null, handle));

        var group = Assert.Single(BodyguardGroups.Of(rig.World));

        Assert.Equal([leader.Slot], group.Leaders);
        Assert.True(rig.Cold(guard).Jobs[0].Character.IsNone);
    }

    [Fact]
    public void An_npc_guarding_a_player_character_joins_its_group_only_when_hired_guards_count()
    {
        using var rig = new Rig();
        var leader = rig.Put();
        var mercenary = rig.Put(player: false);
        rig.Cold(mercenary).Running = new RunningTask(default, TaskType.Bodyguard, TaskSource.Goal, 0, leader, null, 0);

        Assert.Empty(BodyguardGroups.Of(rig.World));

        var group = Assert.Single(BodyguardGroups.Of(rig.World, hired: true));
        Assert.Equal([leader.Slot, mercenary.Slot], group.Members);
        Assert.Equal([leader.Slot], group.Leaders);
    }

    [Fact]
    public void A_player_character_guarding_an_npc_makes_the_npc_no_leader()
    {
        using var rig = new Rig();
        var npc = rig.Put(player: false);
        var guard = rig.Put();
        rig.Guard(guard, npc);

        Assert.Empty(Assert.Single(BodyguardGroups.Of(rig.World)).Leaders);
    }
}
