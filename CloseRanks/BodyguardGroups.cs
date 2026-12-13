using Meitou.Data.Gameplay.Ai;
using Meitou.Data.Save;
using Meitou.Simulation;
using Meitou.Simulation.Production;

namespace CloseRanks;

/// <summary>
/// One bodyguard group (docs/close-ranks.md "Groups"): characters joined by Bodyguard jobs, link by link, so a guard of a guard belongs too. Its
/// leaders are the members who guard nobody: the characters the chain protects.
/// </summary>
/// <param name="Members">Every member's slot, in slot order.</param>
/// <param name="Leaders">The slots of the members who guard nobody, in slot order.</param>
public sealed record BodyguardGroup(IReadOnlyList<int> Members, IReadOnlyList<int> Leaders);

/// <summary>
/// Finds the bodyguard groups among the player's living characters: each Bodyguard job (45) links its character to the one it guards, and the
/// linked characters form one group, whatever their squads. A pure read of the world; serial phases.
/// </summary>
public static class BodyguardGroups
{
    /// <summary>
    /// The groups of the world, in order of their first member's slot; a character in no Bodyguard link is in none.
    /// </summary>
    public static List<BodyguardGroup> Of(World world)
    {
        var links = Links(world);
        var parent = new Dictionary<int, int>();
        foreach (var (guard, charge) in links) Join(parent, guard, charge);

        var guards = links.Select(l => l.Guard).ToHashSet();
        return [.. parent.Keys
            .GroupBy(slot => Root(parent, slot))
            .Select(g => g.Order().ToList())
            .OrderBy(members => members[0])
            .Select(members => new BodyguardGroup(members, [.. members.Where(m => !guards.Contains(m))]))];
    }

    /// <summary>
    /// Each living player character's Bodyguard links to another living character, as (guard, charge) slots. A job loaded from a save names its
    /// charge only by the saved handle until the guard's job pass looks at it, which may never happen while a job above it runs; such a charge is
    /// found by that handle, as the job pass would (without writing the job).
    /// </summary>
    static List<(int Guard, int Charge)> Links(World world)
    {
        var table = world.Characters;
        var links = new List<(int, int)>();
        Dictionary<Hand, int>? bySave = null;
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (!table.Previous[slot].Alive || table.Cold(slot) is not { IsPlayer: true } cold) continue;

            foreach (var job in cold.Jobs)
            {
                if (job.Type != TaskType.Bodyguard || Charge(world, job, ref bySave) is not { } charge || charge == slot) continue;
                if (table.Previous[charge].Alive) links.Add((slot, charge));
            }
        }

        return links;
    }

    /// <summary>
    /// The slot of the character a Bodyguard job guards: its live target, else the living character its saved handle names; null for none.
    /// </summary>
    static int? Charge(World world, PermaJob job, ref Dictionary<Hand, int>? bySave)
    {
        if (world.Characters.TryResolveNext(job.Character, out int slot)) return slot;
        if (!job.Character.IsNone || job.Saved.IsNull) return null;

        bySave ??= SavedHandles(world);
        return bySave.TryGetValue(job.Saved, out int saved) ? saved : null;
    }

    /// <summary>
    /// The living characters made from a save, by their saved handle.
    /// </summary>
    static Dictionary<Hand, int> SavedHandles(World world)
    {
        var table = world.Characters;
        var bySave = new Dictionary<Hand, int>();
        for (int slot = 0; slot < table.HighWater; slot++)
            if (table.Previous[slot].Alive && table.Cold(slot)?.Save?.Source.Handle is { IsNull: false } handle) bySave.TryAdd(handle, slot);

        return bySave;
    }

    /// <summary>
    /// Puts <paramref name="a"/> and <paramref name="b"/> in one set.
    /// </summary>
    static void Join(Dictionary<int, int> parent, int a, int b)
    {
        int ra = Root(parent, a);
        int rb = Root(parent, b);
        if (ra != rb) parent[Math.Max(ra, rb)] = Math.Min(ra, rb);
    }

    /// <summary>
    /// The set <paramref name="slot"/> is in, named by its lowest slot (a slot not seen yet starts a set of its own).
    /// </summary>
    static int Root(Dictionary<int, int> parent, int slot)
    {
        if (!parent.TryGetValue(slot, out int up))
        {
            parent[slot] = slot;
            return slot;
        }

        return up == slot ? slot : parent[slot] = Root(parent, up);
    }
}
