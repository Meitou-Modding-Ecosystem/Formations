using System.Numerics;
using System.Reflection;
using Meitou.Simulation;
using Meitou.Simulation.Factions;

namespace Formations;

/// <summary>
/// Keeps each squad's followers at its shape's places while they follow its leader (docs/formations.md "Following"): for a squad whose shape is
/// not a line it sends the engine's <c>SquadFormationSlots</c> (MeitouClientSandbox fork, found by reflection) whenever its shape, leader, members
/// the member they follow, or their sizes change, and clears it when the shape goes back to a line. Without the command the squads follow as the game's formation has them.
/// World thread (the shapes system's step).
/// </summary>
public sealed class FollowShapes
{
    /// <summary>
    /// The engine's command's full name.
    /// </summary>
    public const string CommandName = "Meitou.Simulation.SquadFormationSlots";

    /// <summary>
    /// The command's constructor (squad, slots), or null on a game without it.
    /// </summary>
    readonly ConstructorInfo? _make;
    /// <summary>
    /// The key of what each squad's slots were last sent for.
    /// </summary>
    readonly Dictionary<int, ulong> _sent = [];

    /// <summary>
    /// A follower of the command in the engine's assembly.
    /// </summary>
    public FollowShapes() : this(typeof(SimCommand).Assembly.GetType(CommandName)) { }

    /// <summary>
    /// A follower of the command <paramref name="command"/> (null: none, the mod does nothing).
    /// </summary>
    public FollowShapes(Type? command) => _make = ConstructorOf(command);

    /// <summary>
    /// Whether the game has the command.
    /// </summary>
    public bool Available => _make is not null;

    /// <summary>
    /// The command type's (int, IReadOnlyDictionary&lt;CharacterId, Vector2&gt;) constructor when it is a <see cref="SimCommand"/>.
    /// </summary>
    public static ConstructorInfo? ConstructorOf(Type? command) =>
        command is not null && typeof(SimCommand).IsAssignableFrom(command)
            ? command.GetConstructor([typeof(int), typeof(IReadOnlyDictionary<CharacterId, Vector2>)])
            : null;

    /// <summary>
    /// One step: sends the slots of each squad of <paramref name="shapes"/> whose layout changed, and clears those of squads no longer listed.
    /// </summary>
    public void Apply(World world, IReadOnlyDictionary<int, FormationShape> shapes)
    {
        if (_make is null) return;

        foreach (int gone in _sent.Keys.Where(id => !shapes.ContainsKey(id)).ToArray())
        {
            _sent.Remove(gone);
            Send(world, gone, null);
        }

        foreach (var (id, shape) in shapes)
        {
            if (world.Squads.Find(id) is not { } squad) continue;
            if (Members(world, squad) is not { } members) continue;

            ulong key = Key(shape, members);
            if (_sent.TryGetValue(id, out ulong sent) && sent == key) continue;

            _sent[id] = key;
            Send(world, id, Slots(shape, members));
        }
    }

    /// <summary>
    /// Forgets what was sent (a new world: its squads have no slots).
    /// </summary>
    public void Reset() => _sent.Clear();

    /// <summary>
    /// The squad's living members with their body radii, the one they follow first (<see cref="Followed"/>); null without one.
    /// </summary>
    static List<(CharacterId Id, float Radius)>? Members(World world, Squad squad)
    {
        var table = world.Characters;
        var living = squad.Members.Where(table.IsAlive).ToList();
        if (Followed(world, squad, living) is not { } head) return null;

        var members = new List<(CharacterId, float)> { (head, RadiusOf(world, head)) };
        foreach (var m in living)
            if (m != head) members.Add((m, RadiusOf(world, m)));
        return members;
    }

    /// <summary>
    /// The member the shape is laid around: the squad mate most of its living members follow (a follower aims at the one it follows plus its
    /// slot, so the shape must have that one at its origin), else the leader; null when neither is alive.
    /// </summary>
    static CharacterId? Followed(World world, Squad squad, List<CharacterId> living)
    {
        var table = world.Characters;
        var chosen = Most(living.Select(m => FollowsOf(world, m, squad.Leader)).Where(f => !f.IsNone && living.Contains(f)));
        if (chosen is { } followed) return followed;

        return !squad.Leader.IsNone && table.IsAlive(squad.Leader) ? squad.Leader : null;
    }

    /// <summary>
    /// The squad mate a character is following now (its follow order while its task is a follow; no order: the squad's
    /// <paramref name="leader"/>), or none.
    /// </summary>
    static CharacterId FollowsOf(World world, CharacterId id, CharacterId leader)
    {
        var table = world.Characters;
        if (table.Cold(id.Slot) is not { } cold || table.Next[id.Slot].Task != (byte)Meitou.Simulation.Movement.CharacterTask.Follow)
            return CharacterId.None;

        return cold.FollowOrder.IsNone ? leader : cold.FollowOrder;
    }

    /// <summary>
    /// The most frequent of some characters (the first seen on a tie); null when there are none.
    /// </summary>
    public static CharacterId? Most(IEnumerable<CharacterId> ids) =>
        ids.GroupBy(id => id)
            .Select((g, order) => (g.Key, Count: g.Count(), order))
            .OrderByDescending(g => g.Count)
            .ThenBy(g => g.order)
            .Select(g => (CharacterId?)g.Key)
            .FirstOrDefault();

    /// <summary>
    /// A character's body radius: its race's footprint times its size (<see cref="CharacterSize.Radius"/>).
    /// </summary>
    static float RadiusOf(World world, CharacterId id) =>
        world.Characters.Cold(id.Slot) is { } cold ? CharacterSize.Radius(cold.FootprintRadius, cold.Medical?.ScaleK ?? 1) : FormationLayout.HumanRadius;

    /// <summary>
    /// The slots of the members (leader first) in <paramref name="shape"/>.
    /// </summary>
    public static Dictionary<CharacterId, Vector2> Slots(FormationShape shape, IReadOnlyList<(CharacterId Id, float Radius)> members)
    {
        var slots = FollowSlots.Of(shape, [.. members.Select(m => m.Radius)], 0);
        var result = new Dictionary<CharacterId, Vector2>();
        for (int i = 1; i < members.Count; i++) result[members[i].Id] = slots[i];
        return result;
    }

    /// <summary>
    /// A key of the shape, the members in order and their radii (to 0.1).
    /// </summary>
    static ulong Key(FormationShape shape, List<(CharacterId Id, float Radius)> members)
    {
        var hash = new HashCode();
        hash.Add(shape);
        foreach (var (id, radius) in members)
        {
            hash.Add(id);
            hash.Add((int)MathF.Round(radius * 10));
        }

        return (ulong)(uint)hash.ToHashCode() | (ulong)members.Count << 32;
    }

    /// <summary>
    /// Queues the command for the squad (null slots: the game's formation back).
    /// </summary>
    void Send(World world, int squad, IReadOnlyDictionary<CharacterId, Vector2>? slots)
    {
        var command = (SimCommand)_make!.Invoke([squad, slots]);
        world.Commands.Enqueue(command with { Tick = world.Tick });
    }
}
