using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Ai;

namespace CloseRanks;

/// <summary>
/// Whether a bodyguard group still has care to give after a fight (docs/close-ranks.md "Waiting for care"): a member treating, splinting or
/// rescuing now, or a member whose job list would start a Medic, Splint Rigging or Find and rescue job now. Robotics repair does not hold the group.
/// Serial phases (it asks the jobs' contributors).
/// </summary>
public static class TreatmentWatch
{
    /// <summary>
    /// The rows a running treatment, splint or rescue has: the jobs' own and the one-shot orders'.
    /// </summary>
    static readonly HashSet<TaskType> CareRows =
    [
        TaskType.JobMedic, TaskType.SplintJob, TaskType.FindAndRescueIfTheresBeds, TaskType.FirstAidOrder, TaskType.SplintOrder,
    ];

    /// <summary>
    /// The jobs whose work holds the group.
    /// </summary>
    static readonly HashSet<TaskType> CareJobs = [TaskType.JobMedic, TaskType.SplintJob, TaskType.FindAndRescueIfTheresBeds];

    /// <summary>
    /// Whether any member of <paramref name="members"/> gives care now or would start to (<paramref name="jobCheck"/> null: only care under way).
    /// </summary>
    public static bool Pending(World world, IReadOnlyList<int> members, Func<World, int, int, DecisionCheck>? jobCheck) =>
        members.Any(slot => Caring(world, slot) || (jobCheck is not null && WouldCare(world, slot, jobCheck)));

    /// <summary>
    /// Whether the character's running task is a treatment, a splint or a rescue.
    /// </summary>
    static bool Caring(World world, int slot) => world.Characters.Cold(slot)?.Running is { } run && CareRows.Contains(run.Row);

    /// <summary>
    /// Whether the job the character's job pass would pick now is a care job: the first job of its list that can run, as the pass walks it. A care
    /// job listed below an always-running Staying close never runs, so it holds no one.
    /// </summary>
    static bool WouldCare(World world, int slot, Func<World, int, int, DecisionCheck> jobCheck)
    {
        var cold = world.Characters.Cold(slot);
        if (cold is null || cold.Medical is { Incapacitated: true }) return false;

        for (int k = 0; k < cold.Jobs.Count; k++)
        {
            if (jobCheck(world, slot, k).Can) return CareJobs.Contains(cold.Jobs[k].Type);
        }

        return false;
    }
}
