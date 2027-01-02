using System.Numerics;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Movement;

namespace CloseRanks.Tests;

/// <summary>
/// The stop, the wait and the walk on (docs/close-ranks.md): a fight around any member stops the leader, care under way keeps it stopped, its moves
/// come back in order, an order given during a stop is never stopped, and stops survive a save.
/// </summary>
public class CloseRanksSystemTests
{
    /// <summary>
    /// The quiet ticks a stop needs on a game without the job check, with one to spare.
    /// </summary>
    const int Quiet = 2 * CloseRanksSystem.Grace + 2;

    /// <summary>
    /// A rig with a leader and one guard, the leader sent east then north.
    /// </summary>
    static (Rig Rig, CharacterId Leader, CharacterId Guard) Travelling()
    {
        var rig = new Rig();
        var leader = rig.Put();
        var guard = rig.Put(1010);
        rig.Guard(guard, leader);
        rig.Send(leader);
        rig.Run(2);
        return (rig, leader, guard);
    }

    [Fact]
    public void A_guard_attacked_stops_the_leader_until_the_fight_is_over_then_it_walks_on_to_the_same_places()
    {
        var (rig, leader, guard) = Travelling();
        using var _ = rig;

        rig.Fight(guard, true);
        rig.Run(2);

        Assert.Contains(leader.Slot, rig.System.Stopped);
        Assert.Empty(rig.Cold(leader).OrderQueue);

        rig.Run(Quiet * 3);
        Assert.Contains(leader.Slot, rig.System.Stopped);

        rig.Fight(guard, false);
        rig.Run(Quiet);

        Assert.Empty(rig.System.Stopped);
        Assert.Equal([Rig.East, Rig.North], rig.Points(leader));
    }

    [Fact]
    public void A_leader_walking_on_a_move_order_loaded_from_a_save_is_stopped_and_walks_on_after()
    {
        using var rig = new Rig();
        var leader = rig.Put();
        var guard = rig.Put(1010);
        rig.Guard(guard, leader);
        rig.Load(leader, Rig.East, Rig.North);
        rig.Run(20);
        Assert.Empty(rig.Cold(leader).OrderQueue);
        Assert.Contains(rig.Cold(leader).SecondList, o => o.IsMove && o.Started);

        rig.Fight(guard, true);
        rig.Run(2);

        Assert.Contains(leader.Slot, rig.System.Stopped);
        Assert.Empty(rig.Cold(leader).SecondList);

        rig.Fight(guard, false);
        rig.Run(Quiet);

        Assert.Empty(rig.System.Stopped);
        Assert.Equal([Rig.East, Rig.North], rig.Points(leader));
    }

    [Fact]
    public void A_move_order_loaded_from_a_save_and_walked_to_its_end_stops_nothing()
    {
        using var rig = new Rig();
        var leader = rig.Put();
        var guard = rig.Put(1010);
        rig.Guard(guard, leader);
        rig.Load(leader, new Vector3(1100, 300, 2000));
        rig.Run(300);
        Assert.All(rig.Cold(leader).SecondList, o => Assert.False(o.Started));

        rig.Fight(guard, true);
        rig.Run(2);

        Assert.Empty(rig.System.Stopped);
    }

    [Fact]
    public void A_fight_without_move_orders_stops_nothing()
    {
        using var rig = new Rig();
        var leader = rig.Put();
        var guard = rig.Put(1010);
        rig.Guard(guard, leader);

        rig.Fight(guard, true);
        rig.Run(2);

        Assert.Empty(rig.System.Stopped);
    }

    [Fact]
    public void Care_under_way_keeps_the_leader_waiting()
    {
        var (rig, leader, guard) = Travelling();
        using var _ = rig;
        rig.Fight(guard, true);
        rig.Run(2);
        rig.Fight(guard, false);

        rig.Cold(guard).Running = new RunningTask(default, TaskType.JobMedic, TaskSource.Job, 0, leader, null, rig.World.Tick);
        rig.Run(Quiet * 2);
        Assert.Contains(leader.Slot, rig.System.Stopped);

        rig.Cold(guard).Running = null;
        rig.Run(Quiet);
        Assert.Empty(rig.System.Stopped);
    }

    [Fact]
    public void An_order_given_during_a_stop_ends_it_and_is_never_stopped_until_it_is_replaced()
    {
        var (rig, leader, guard) = Travelling();
        using var _ = rig;
        rig.Fight(guard, true);
        rig.Run(2);

        rig.World.GiveOrder(leader, TaskType.MoveCusOrdered, point: Rig.North);
        rig.Run(2);
        Assert.Empty(rig.System.Stopped);
        Assert.True(rig.System.Exempt(leader.Slot));

        rig.Fight(guard, false);
        rig.Run(2);
        rig.Fight(guard, true);
        rig.Run(2);
        Assert.Empty(rig.System.Stopped);

        rig.Fight(guard, false);
        rig.World.GiveOrder(leader, TaskType.MoveCusOrdered, point: Rig.East);
        rig.Run(2);
        Assert.False(rig.System.Exempt(leader.Slot));

        rig.Fight(guard, true);
        rig.Run(2);
        Assert.Contains(leader.Slot, rig.System.Stopped);
    }

    [Fact]
    public void Turning_the_setting_off_sends_a_stopped_leader_on()
    {
        var (rig, leader, guard) = Travelling();
        using var _ = rig;
        rig.Fight(guard, true);
        rig.Run(2);

        rig.Settings.Enabled = false;
        rig.Run(1);

        Assert.Empty(rig.System.Stopped);
        Assert.Equal([Rig.East, Rig.North], rig.Points(leader));
    }

    [Fact]
    public void A_stop_survives_a_save_and_a_load()
    {
        var (rig, leader, guard) = Travelling();
        using var _ = rig;
        rig.Fight(guard, true);
        rig.Run(2);
        ulong before = rig.Hash();

        using var save = new MemoryStream();
        rig.System.Write(save);
        save.Position = 0;
        rig.System.Read(save);
        Assert.Empty(rig.System.Stopped);
        rig.System.Ready(rig.World, fromSave: true);

        Assert.Contains(leader.Slot, rig.System.Stopped);
        Assert.NotEqual(0UL, before);
        Assert.False(rig.Cold(leader).LastingId.IsNone);

        rig.Fight(guard, false);
        rig.Run(Quiet);
        Assert.Equal([Rig.East, Rig.North], rig.Points(leader));
    }

    [Fact]
    public void A_leader_gone_from_the_world_is_forgotten()
    {
        var (rig, leader, guard) = Travelling();
        using var _ = rig;
        rig.Fight(guard, true);
        rig.Run(2);

        rig.World.Characters.Remove(leader);
        rig.Run(2);

        Assert.Empty(rig.System.Stopped);
    }

    [Fact]
    public void A_leader_walking_for_a_job_is_capped_at_its_guards_pace_too()
    {
        var caps = new Dictionary<CharacterCold, float?>();
        using var rig = new Rig(new EngineHooks { SpeedCaps = (cold, _, speed) => caps[cold] = speed });
        var leader = rig.Put();
        var guard = rig.Put(1010, maxSpeed: 12);
        rig.Guard(guard, leader);

        rig.Run(2);

        Assert.Empty(rig.Cold(leader).OrderQueue);
        Assert.Equal(12f, caps[rig.Cold(leader)]);
    }

    [Fact]
    public void A_leader_set_to_run_keeps_its_own_way_and_switching_off_group_speed_sends_a_stopped_leader_on()
    {
        var caps = new Dictionary<CharacterCold, float?>();
        using var rig = new Rig(new EngineHooks { SpeedCaps = (cold, _, speed) => caps[cold] = speed });
        var runner = rig.Put(speedMode: SpeedMode.Run);
        var guard = rig.Put(1010, maxSpeed: 12);
        rig.Guard(guard, runner);
        rig.Send(runner);
        rig.Run(2);

        rig.Fight(guard, true);
        rig.Run(2);
        Assert.Empty(rig.System.Stopped);
        Assert.False(caps.ContainsKey(rig.Cold(runner)));

        rig.Fight(guard, false);
        rig.Run(2);
        rig.Cold(runner).RunSpeed = SpeedMode.Group;
        rig.Fight(guard, true);
        rig.Run(2);
        Assert.Contains(runner.Slot, rig.System.Stopped);

        rig.Cold(runner).RunSpeed = SpeedMode.Run;
        rig.Run(2);
        Assert.Empty(rig.System.Stopped);
        Assert.Equal([Rig.East, Rig.North], rig.Points(runner));
        Assert.True(caps.GetValueOrDefault(rig.Cold(runner)) is null);
    }
}
