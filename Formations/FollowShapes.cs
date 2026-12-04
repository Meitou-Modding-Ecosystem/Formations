using System.Numerics;
using System.Reflection;
using Meitou.Simulation;
using Meitou.Simulation.Factions;

namespace Formations;

/// <summary>
/// Keeps each squad's followers at its shape's places while they follow its leader (docs/formations.md "Following"): for a squad whose shape is
/// not a line or whose leader walks ahead it sends the engine's <c>SquadFormationSlots</c> (MeitouClientSandbox fork, found by reflection) whenever
/// its shape, leader, members or their sizes change, and clears it when it is a plain line again. Without the command the squads follow as the game's formation has them.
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
    public void Apply(World world, IReadOnlyDictionary<int, FormationShape> shapes) => Apply(world, shapes, new HashSet<int>());

    /// <summary>
    /// One step: as <see cref="Apply(World, IReadOnlyDictionary{int, FormationShape})"/>, the squads of <paramref name="ahead"/> (any shape, a line
    /// too) with their leader walking alone in front of the shape.
    /// </summary>
    public void Apply(World world, IReadOnlyDictionary<int, FormationShape> shapes, IReadOnlySet<int> ahead)
    {
        if (_make is null) return;

        var listed = shapes.Keys.Concat(ahead).ToHashSet();
        foreach (int gone in _sent.Keys.Where(id => !listed.Contains(id)).ToArray())
        {
            _sent.Remove(gone);
            Send(world, gone, null);
        }

        foreach (int id in listed)
        {
            if (world.Squads.Find(id) is not { } squad) continue;
            if (Members(world, squad) is not { } members) continue;

            var shape = shapes.GetValueOrDefault(id);
            bool front = ahead.Contains(id);
            ulong key = Key(shape, front, members);
            if (_sent.TryGetValue(id, out ulong sent) && sent == key) continue;

            _sent[id] = key;
            Send(world, id, Slots(shape, members, front));
        }
    }

    /// <summary>
    /// Forgets what was sent (a new world: its squads have no slots).
    /// </summary>
    public void Reset() => _sent.Clear();

    /// <summary>
    /// The squad's living members with their body radii, the one the others follow first (<see cref="Head"/>); null without a living leader.
    /// </summary>
    static List<(CharacterId Id, float Radius)>? Members(World world, Squad squad)
    {
        var table = world.Characters;
        if (squad.Leader.IsNone || !table.IsAlive(squad.Leader)) return null;

        var living = squad.Members.Where(table.IsAlive).ToList();
        if (!living.Contains(squad.Leader)) living.Insert(0, squad.Leader);
        var head = Head(squad.Leader, [.. living.Select(m => (m, Follows(world, m)))]);

        var members = new List<(CharacterId, float)> { (head, RadiusOf(world, head)) };
        foreach (var m in living)
            if (m != head) members.Add((m, RadiusOf(world, m)));
        return members;
    }

    /// <summary>
    /// The squad mate the members' places are laid around: the one most of them are told to follow (the leader's choice, then squad order, on a
    /// tie), else the leader. The engine aims each follower at the character it follows plus its place, so the places must be measured from that
    /// character; the engine's own formation head (the leader, or the mate the leader follows) is the same whenever the leader follows too. A
    /// layout measured from the leader while everyone follows another mate left that mate's place empty and the leader outside the shape.
    /// <paramref name="members"/> are the living members in squad order with the mate each follows (none: not following a mate).
    /// </summary>
    public static CharacterId Head(CharacterId leader, IReadOnlyList<(CharacterId Id, CharacterId Follows)> members)
    {
        var inSquad = members.Select(m => m.Id).ToHashSet();
        var followed = members
            .Where(m => !m.Follows.IsNone && m.Follows != m.Id && inSquad.Contains(m.Follows))
            .GroupBy(m => m.Follows)
            .Select(g => (Id: g.Key, Count: g.Count()))
            .ToList();
        if (followed.Count == 0) return leader;

        int most = followed.Max(f => f.Count);
        var leaderFollows = members.FirstOrDefault(m => m.Id == leader).Follows;
        var tied = followed.Where(f => f.Count == most).Select(f => f.Id).ToList();
        if (tied.Contains(leaderFollows)) return leaderFollows;
        return members.Select(m => m.Id).First(tied.Contains);
    }

    /// <summary>
    /// The mate a character is following now (its task is Follow), else none.
    /// </summary>
    static CharacterId Follows(World world, CharacterId id) =>
        world.Characters.TryResolveNext(id, out int slot) && world.Characters.Next[slot].Task == (byte)Meitou.Simulation.Movement.CharacterTask.Follow
            ? world.Characters.Cold(slot)!.FollowOrder
            : CharacterId.None;

    /// <summary>
    /// A character's body radius: its race's footprint times its size (<see cref="CharacterSize.Radius"/>).
    /// </summary>
    static float RadiusOf(World world, CharacterId id) =>
        world.Characters.Cold(id.Slot) is { } cold ? CharacterSize.Radius(cold.FootprintRadius, cold.Medical?.ScaleK ?? 1) : FormationLayout.HumanRadius;

    /// <summary>
    /// The slots of the members (leader first) in <paramref name="shape"/>.
    /// </summary>
    public static Dictionary<CharacterId, Vector2> Slots(FormationShape shape, IReadOnlyList<(CharacterId Id, float Radius)> members) =>
        Slots(shape, members, false);

    /// <summary>
    /// The slots of the members (leader first) in <paramref name="shape"/>, with <paramref name="ahead"/> the leader alone in front of it.
    /// </summary>
    public static Dictionary<CharacterId, Vector2> Slots(FormationShape shape, IReadOnlyList<(CharacterId Id, float Radius)> members, bool ahead)
    {
        var slots = FollowSlots.Of(shape, [.. members.Select(m => m.Radius)], 0, ahead);
        var result = new Dictionary<CharacterId, Vector2>();
        for (int i = 1; i < members.Count; i++) result[members[i].Id] = slots[i];
        return result;
    }

    /// <summary>
    /// A key of the shape, whether the leader walks ahead, the members in order and their radii (to 0.1).
    /// </summary>
    static ulong Key(FormationShape shape, bool ahead, List<(CharacterId Id, float Radius)> members)
    {
        var hash = new HashCode();
        hash.Add(shape);
        hash.Add(ahead);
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
