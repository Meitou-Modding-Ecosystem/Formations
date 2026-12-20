using Meitou.Data.Gameplay.Ai;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Movement;

namespace CloseRanks.Tests;

/// <summary>
/// The call-outs (docs/close-ranks.md "Call-outs"): the leader names the member under attack as it stops, a guard names the leader when only the
/// leader is attacked, and a carer names its patient once per stop; the setting silences them all.
/// </summary>
public class CallOutsTests
{
    /// <summary>
    /// What was said: speaker and line.
    /// </summary>
    readonly List<(CharacterId Who, string Text, bool OnlyWhenFree)> _said = [];

    /// <summary>
    /// A rig whose call-outs are heard, with a named leader and guard, the leader sent east then north.
    /// </summary>
    (Rig Rig, CharacterId Leader, CharacterId Guard) Travelling()
    {
        var rig = new Rig();
        rig.System.Voice = (_, who, text, free) =>
        {
            _said.Add((who, text, free));
            return true;
        };
        var leader = rig.Put();
        var guard = rig.Put(1010);
        rig.Cold(leader).Name = "Centri";
        rig.Cold(guard).Name = "Links";
        rig.Guard(guard, leader);
        rig.Send(leader);
        rig.Run(2);
        return (rig, leader, guard);
    }

    /// <summary>
    /// Whether <paramref name="line"/> is one of <paramref name="kind"/>'s lines naming <paramref name="name"/>.
    /// </summary>
    static bool IsLine(string line, BarkKind kind, bool hive, string name) =>
        Barks.Lines(kind, hive).Any(l => l.Replace(Barks.NameToken, name, StringComparison.Ordinal) == line);

    [Fact]
    public void The_leader_names_the_guard_under_attack_as_it_stops()
    {
        var (rig, leader, guard) = Travelling();
        using var _ = rig;

        rig.Fight(guard, true);
        rig.Run(2);

        var (who, text, free) = Assert.Single(_said);
        Assert.Equal(leader, who);
        Assert.True(IsLine(text, BarkKind.Stop, false, "Links"), text);
        Assert.False(free);
    }

    [Fact]
    public void A_guard_names_the_leader_when_only_the_leader_is_attacked()
    {
        var (rig, leader, guard) = Travelling();
        using var _ = rig;

        rig.Fight(leader, true);
        rig.Run(2);

        var (who, text, _) = Assert.Single(_said);
        Assert.Equal(guard, who);
        Assert.True(IsLine(text, BarkKind.Stop, false, "Centri"), text);
    }

    [Fact]
    public void A_hiver_leader_calls_out_in_the_hives_speech()
    {
        var (rig, leader, guard) = Travelling();
        using var _ = rig;
        rig.Cold(leader).Race = new RaceData { Name = "Hive Soldier Drone", WalkSpeed = 15 };

        rig.Fight(guard, true);
        rig.Run(2);

        Assert.True(IsLine(Assert.Single(_said).Text, BarkKind.Stop, true, "Links"));
    }

    [Fact]
    public void A_medic_names_its_patient_once_while_the_group_waits()
    {
        var (rig, leader, guard) = Travelling();
        using var _ = rig;
        rig.Fight(guard, true);
        rig.Run(2);
        rig.Fight(guard, false);
        _said.Clear();

        rig.Cold(guard).Running = new RunningTask(default, TaskType.JobMedic, TaskSource.Job, 0, leader, null, rig.World.Tick);
        rig.Run(10);

        var (who, text, free) = Assert.Single(_said);
        Assert.Equal(guard, who);
        Assert.True(IsLine(text, BarkKind.Bandage, false, "Centri"), text);
        Assert.True(free);
    }

    [Theory]
    [InlineData(TaskType.SplintJob, BarkKind.Splint)]
    [InlineData(TaskType.FindAndRescueIfTheresBeds, BarkKind.Rescue)]
    public void Splints_and_rescues_have_their_own_lines(TaskType row, BarkKind kind)
    {
        var (rig, leader, guard) = Travelling();
        using var _ = rig;
        rig.Fight(guard, true);
        rig.Run(2);
        rig.Fight(guard, false);
        _said.Clear();

        rig.Cold(guard).Running = new RunningTask(default, row, TaskSource.Job, 0, leader, null, rig.World.Tick);
        rig.Run(3);

        Assert.True(IsLine(Assert.Single(_said).Text, kind, false, "Centri"));
    }

    [Fact]
    public void A_busy_carer_tries_again_until_it_is_heard()
    {
        var (rig, leader, guard) = Travelling();
        using var _ = rig;
        rig.Fight(guard, true);
        rig.Run(2);
        rig.Fight(guard, false);
        _said.Clear();
        bool busy = true;
        int tries = 0;
        rig.System.Voice = (_, who, text, _) =>
        {
            tries++;
            if (busy) return false;

            _said.Add((who, text, true));
            return true;
        };

        rig.Cold(guard).Running = new RunningTask(default, TaskType.JobMedic, TaskSource.Job, 0, leader, null, rig.World.Tick);
        rig.Run(3);
        busy = false;
        rig.Run(3);

        Assert.True(tries > 1);
        Assert.Single(_said);
    }

    [Fact]
    public void Self_treatment_calls_out_nothing()
    {
        var (rig, leader, guard) = Travelling();
        using var _ = rig;
        rig.Fight(guard, true);
        rig.Run(2);
        rig.Fight(guard, false);
        _said.Clear();

        rig.Cold(guard).Running = new RunningTask(default, TaskType.JobMedic, TaskSource.Job, 0, guard, null, rig.World.Tick);
        rig.Run(3);

        Assert.Empty(_said);
        Assert.Contains(leader.Slot, rig.System.Stopped);
    }

    [Fact]
    public void The_setting_off_silences_the_group_but_it_still_stops()
    {
        var (rig, leader, guard) = Travelling();
        using var _ = rig;
        rig.Settings.CallOuts = false;

        rig.Fight(guard, true);
        rig.Run(2);
        rig.Fight(guard, false);
        rig.Cold(guard).Running = new RunningTask(default, TaskType.JobMedic, TaskSource.Job, 0, leader, null, rig.World.Tick);
        rig.Run(3);

        Assert.Contains(leader.Slot, rig.System.Stopped);
        Assert.Empty(_said);
    }

    [Fact]
    public void Call_outs_change_no_world_state()
    {
        var (quiet, _, quietGuard) = Travelling();
        var (loud, _, loudGuard) = Travelling();
        using var a = quiet;
        using var b = loud;
        quiet.Settings.CallOuts = false;

        quiet.Fight(quietGuard, true);
        loud.Fight(loudGuard, true);
        quiet.Run(3);
        loud.Run(3);

        Assert.Equal(quiet.Hash(), loud.Hash());
    }

    /// <summary>
    /// A rig with speed caps, whose call-outs are heard, with a named leader sent east and a guard named Links set to <paramref name="mode"/>.
    /// </summary>
    (Rig Rig, CharacterId Leader, CharacterId Guard) Paced(byte mode)
    {
        var rig = new Rig(new EngineHooks { SpeedCaps = (_, _, _) => { } });
        rig.System.Voice = (_, who, text, free) =>
        {
            _said.Add((who, text, free));
            return true;
        };
        var leader = rig.Put();
        var guard = rig.Put(1010, maxSpeed: 80, speedMode: mode);
        rig.Cold(leader).Name = "Centri";
        rig.Cold(guard).Name = "Links";
        rig.Guard(guard, leader);
        rig.Send(leader);
        return (rig, leader, guard);
    }

    [Fact]
    public void A_moving_leader_names_the_walking_guard_who_sets_its_pace_once()
    {
        var (rig, leader, _) = Paced(SpeedMode.Walk);
        using var _ = rig;

        rig.Run(20);

        var (who, text, free) = Assert.Single(_said);
        Assert.Equal(leader, who);
        Assert.True(IsLine(text, BarkKind.Pace, false, "Links"), text);
        Assert.True(free);
    }

    [Fact]
    public void The_pace_is_named_again_after_the_guard_stops_walking_and_starts_again()
    {
        var (rig, _, guard) = Paced(SpeedMode.Walk);
        using var _ = rig;
        rig.Run(5);

        rig.Cold(guard).RunSpeed = SpeedMode.Group;
        rig.Run(5);
        rig.Cold(guard).RunSpeed = SpeedMode.Run;
        rig.Run(5);

        Assert.Equal(2, _said.Count);
    }

    [Fact]
    public void A_guard_at_group_speed_sets_no_pace_line()
    {
        var (rig, _, _) = Paced(SpeedMode.Group);
        using var _ = rig;

        rig.Run(20);

        Assert.Empty(_said);
    }

    [Fact]
    public void The_setting_off_names_no_pacer()
    {
        var (rig, _, _) = Paced(SpeedMode.Walk);
        using var _ = rig;
        rig.Settings.CallOuts = false;

        rig.Run(20);

        Assert.Empty(_said);
    }
}
