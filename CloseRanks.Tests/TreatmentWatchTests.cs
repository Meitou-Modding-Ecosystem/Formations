using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Production;

namespace CloseRanks.Tests;

/// <summary>
/// The care a group waits for (docs/close-ranks.md "Waiting for care"): the job the job pass would pick decides, so a medic job listed below a job
/// that runs holds no one, and robotics repair never holds the group.
/// </summary>
public class TreatmentWatchTests
{
    /// <summary>
    /// A job check that runs every job of the listed types.
    /// </summary>
    static Func<World, int, int, DecisionCheck> Runs(params TaskType[] types) =>
        (world, slot, k) => types.Contains(world.Characters.Cold(slot)!.Jobs[k].Type) ? DecisionCheck.Run : DecisionCheck.No("idle");

    [Fact]
    public void A_medic_with_a_patient_holds_the_group_unless_a_job_above_it_runs_first()
    {
        using var rig = new Rig();
        var leader = rig.Put();
        var medic = rig.Put();
        rig.Cold(medic).Jobs.Add(PermaJob.Untargeted(TaskType.JobMedic));
        rig.Guard(medic, leader);
        int[] members = [leader.Slot, medic.Slot];

        Assert.True(TreatmentWatch.Pending(rig.World, members, Runs(TaskType.JobMedic, TaskType.Bodyguard)));
        Assert.False(TreatmentWatch.Pending(rig.World, members, Runs(TaskType.Bodyguard)));

        rig.Cold(medic).Jobs.Reverse();
        Assert.False(TreatmentWatch.Pending(rig.World, members, Runs(TaskType.JobMedic, TaskType.Bodyguard)));
    }

    [Fact]
    public void Robotics_repair_and_no_job_check_hold_no_one()
    {
        using var rig = new Rig();
        var robotics = rig.Put();
        rig.Cold(robotics).Jobs.Add(PermaJob.Untargeted(TaskType.JobRepairRobot));
        rig.Cold(robotics).Jobs.Add(PermaJob.Untargeted(TaskType.SplintJob));

        Assert.False(TreatmentWatch.Pending(rig.World, [robotics.Slot], Runs(TaskType.JobRepairRobot, TaskType.SplintJob)));
        Assert.False(TreatmentWatch.Pending(rig.World, [robotics.Slot], null));
        Assert.True(TreatmentWatch.Pending(rig.World, [robotics.Slot], Runs(TaskType.SplintJob)));
    }
}
