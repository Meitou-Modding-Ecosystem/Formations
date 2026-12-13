using Meitou.Simulation;

namespace CloseRanks;

/// <summary>
/// Holds each travelling group leader to its slowest guard's top speed (docs/close-ranks.md "Pace"), through the engine's speed caps under the mod's
/// key. The caps are not saved: they are worked out again every step, and a new world starts with none.
/// </summary>
public sealed class LeaderPace(Action<CharacterCold, string, float?>? caps)
{
    /// <summary>
    /// The key of the mod's cap.
    /// </summary>
    public const string Key = CloseRanksMod.Id + ".pace";

    /// <summary>
    /// The leaders capped now, by slot.
    /// </summary>
    readonly HashSet<int> _capped = [];

    /// <summary>
    /// Caps each leader of <paramref name="travelling"/> at the slowest top speed of its group's other members standing; lifts the cap of every
    /// leader no longer in it. Serial phases.
    /// </summary>
    public void Apply(World world, IReadOnlyList<(int Leader, BodyguardGroup Group)> travelling)
    {
        if (caps is null) return;

        var now = new HashSet<int>();
        foreach (var (leader, group) in travelling)
        {
            if (Slowest(world, leader, group) is not { } speed) continue;

            caps(world.Characters.Cold(leader)!, Key, speed);
            now.Add(leader);
        }

        foreach (int slot in _capped.Except(now))
            if (world.Characters.Cold(slot) is { } cold) caps(cold, Key, null);

        _capped.Clear();
        _capped.UnionWith(now);
    }

    /// <summary>
    /// Lifts every cap the mod set (the setting turned off).
    /// </summary>
    public void Clear(World world) => Apply(world, []);

    /// <summary>
    /// The lowest top speed of the group's members other than <paramref name="leader"/> that are up and not carried; null with none.
    /// </summary>
    static float? Slowest(World world, int leader, BodyguardGroup group)
    {
        var table = world.Characters;
        float? slowest = null;
        foreach (int slot in group.Members)
        {
            if (slot == leader || table.Cold(slot) is not { } cold || cold.Medical is { Incapacitated: true } || !cold.CarriedBy.IsNone) continue;

            float speed = table.Previous[slot].MaxSpeed;
            slowest = slowest is { } s ? MathF.Min(s, speed) : speed;
        }

        return slowest;
    }
}
