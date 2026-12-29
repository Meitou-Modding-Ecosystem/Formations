using Meitou.Simulation;
using Meitou.Simulation.Movement;

namespace CloseRanks;

/// <summary>
/// Holds each group leader to its slowest guard's top speed (or the walk or jog a guard is set to, or another mod's speed cap on it), and below
/// it while a guard is far behind (docs/close-ranks.md "Pace"), through the engine's speed caps under the mod's key. The caps are not saved: they are worked out again every step, and a new world starts with none.
/// </summary>
public sealed class LeaderPace(Action<CharacterCold, string, float?>? caps, Func<CharacterCold, string, float?>? otherCaps = null)
{
    /// <summary>
    /// The key of the mod's cap.
    /// </summary>
    public const string Key = CloseRanksMod.Id + ".pace";

    /// <summary>
    /// How far a member may be from its leader and still count as with it (30 m): past this the leader starts to slow so the member catches up.
    /// Further than the members of a group walking together keep (5 to 20 m in a 17-strong group).
    /// </summary>
    public const float Near = 300;

    /// <summary>
    /// The distance from the leader (100 m) at which a member slows its leader the most (<see cref="CatchUp"/>).
    /// </summary>
    public const float Far = 1000;

    /// <summary>
    /// The share of a far member's top speed its leader walks at, so the member gains on it.
    /// </summary>
    public const float CatchUp = 0.75f;

    /// <summary>
    /// The leaders capped now, by slot.
    /// </summary>
    readonly HashSet<int> _capped = [];

    /// <summary>
    /// The guard whose walk or jog, or another mod's cap on it, sets each capped leader's pace now, by leader slot; a leader paced by top speeds
    /// alone is not listed.
    /// </summary>
    readonly SortedDictionary<int, int> _pacers = [];

    /// <summary>
    /// The guard whose walk or jog sets each leader's pace at the last <see cref="Apply"/>, by leader slot.
    /// </summary>
    public IReadOnlyDictionary<int, int> Pacers => _pacers;

    /// <summary>
    /// Caps each leader of <paramref name="travelling"/> at the slowest top speed of its group's other members standing; lifts the cap of every
    /// leader no longer in it. Serial phases.
    /// </summary>
    public void Apply(World world, IReadOnlyList<(int Leader, BodyguardGroup Group)> travelling)
    {
        if (caps is null) return;

        var now = new HashSet<int>();
        _pacers.Clear();
        foreach (var (leader, group) in travelling)
        {
            var (speed, pacer) = Slowest(world, leader, group);
            if (speed is not { } cap) continue;

            caps(world.Characters.Cold(leader)!, Key, cap);
            now.Add(leader);
            if (pacer >= 0) _pacers[leader] = pacer;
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
    /// The leader's cap: over the group's members other than <paramref name="leader"/> that are up and not carried, the lowest of each one's
    /// <see cref="Pace"/>, lowered for one far from the leader (<see cref="Behind"/>); null with none. With it, the member whose walk or jog set
    /// it, or -1 when a top speed did.
    /// </summary>
    (float? Speed, int Pacer) Slowest(World world, int leader, BodyguardGroup group)
    {
        var table = world.Characters;
        var at = table.Previous[leader].Position;
        float? slowest = null;
        int pacer = -1;
        foreach (int slot in group.Members)
        {
            if (slot == leader || table.Cold(slot) is not { } cold || cold.Medical is { Incapacitated: true } || !cold.CarriedBy.IsNone) continue;

            var member = table.Previous[slot];
            var (pace, slowed) = Pace(member, cold, otherCaps?.Invoke(cold, Key));
            float speed = pace * Behind(Flat(member.Position - at));
            if (slowest is { } s && speed >= s) continue;

            slowest = speed;
            pacer = slowed ? slot : -1;
        }

        return (slowest, pacer);
    }

    /// <summary>
    /// A member's pace: the lowest of its top speed, the cap of the walk or jog the player set it to (<see cref="SpeedMode.Cap"/>) and
    /// <paramref name="otherCap"/> (another mod's speed cap on it, which the engine holds its walk to while its top speed stays), and whether the
    /// mode or the cap set it. Run and group speed leave the top speed. Only a player character's mode is the player's choice: an NPC's (a hired
    /// guard's) is written by its AI at each move start, often walk, so an NPC's mode is not counted.
    /// </summary>
    public static (float Pace, bool Slowed) Pace(in CharacterHot member, CharacterCold cold, float? otherCap = null)
    {
        float pace = member.MaxSpeed;
        if (cold.IsPlayer && cold.RunSpeed is SpeedMode.Walk or SpeedMode.Run) pace = MathF.Min(pace, SpeedMode.Cap(cold.RunSpeed, member.WalkSpeed));
        if (otherCap is { } cap) pace = MathF.Min(pace, cap);

        return (pace, pace < member.MaxSpeed);
    }

    /// <summary>
    /// The share of a member's top speed its leader walks at for a member <paramref name="away"/> from it: all of it within <see cref="Near"/>,
    /// falling evenly to <see cref="CatchUp"/> at <see cref="Far"/> and beyond.
    /// </summary>
    public static float Behind(float away)
    {
        float t = Math.Clamp((away - Near) / (Far - Near), 0, 1);
        return 1 - t * (1 - CatchUp);
    }

    /// <summary>
    /// The length of <paramref name="v"/> on the ground (heights ignored).
    /// </summary>
    static float Flat(System.Numerics.Vector3 v) => MathF.Sqrt(v.X * v.X + v.Z * v.Z);
}
