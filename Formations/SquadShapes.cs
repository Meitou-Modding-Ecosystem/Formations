using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Factions;

namespace Formations;

/// <summary>
/// Each player squad's formation shape (docs/formations.md "Shapes"), as the interface reads it: published by the world's
/// <see cref="SquadShapesSystem"/>, which holds and saves the choices, with the shapes the Squads tab's button asked for and the world has not
/// applied yet on top. Read on the host thread.
/// </summary>
public sealed class SquadShapes
{
    /// <summary>
    /// The shapes the world holds, by squad id (a squad not listed takes a line).
    /// </summary>
    volatile IReadOnlyDictionary<int, FormationShape> _held = new Dictionary<int, FormationShape>();
    /// <summary>
    /// The shapes asked for and not yet seen held, by squad id (host thread only).
    /// </summary>
    readonly Dictionary<int, FormationShape> _asked = [];
    /// <summary>
    /// The squads whose leader walks ahead of the shape, as the world holds them.
    /// </summary>
    volatile IReadOnlySet<int> _heldAhead = new HashSet<int>();
    /// <summary>
    /// The leader-ahead choices asked for and not yet seen held, by squad id (host thread only).
    /// </summary>
    readonly Dictionary<int, bool> _askedAhead = [];

    /// <summary>
    /// A squad's shape: the one last asked for until the world holds it, else the world's, else a line.
    /// </summary>
    public FormationShape Of(int squad)
    {
        var held = _held.GetValueOrDefault(squad);
        if (_asked.TryGetValue(squad, out var asked))
        {
            if (asked != held) return asked;
            _asked.Remove(squad);
        }

        return held;
    }

    /// <summary>
    /// Whether a squad's leader walks alone ahead of its shape when it follows: the choice last asked for until the world holds it, else the
    /// world's (off by default).
    /// </summary>
    public bool LeaderAhead(int squad)
    {
        bool held = _heldAhead.Contains(squad);
        if (_askedAhead.TryGetValue(squad, out bool asked))
        {
            if (asked != held) return asked;
            _askedAhead.Remove(squad);
        }

        return held;
    }

    /// <summary>
    /// <paramref name="selected"/> split by squad, each with its shape, in the order the selection names them: the characters not shown in a
    /// squad together as a line.
    /// </summary>
    public IReadOnlyList<(IReadOnlyList<CharacterId> Who, FormationShape Shape)> Squads(IReadOnlyList<CharacterId> selected, WorldSnapshot snapshot)
    {
        var squadOf = snapshot.Characters.Where(c => c.SquadId >= 0).ToDictionary(c => c.Id, c => c.SquadId);
        return [.. selected
            .GroupBy(id => squadOf.TryGetValue(id, out int squad) ? squad : -1)
            .Select(g => ((IReadOnlyList<CharacterId>)[.. g], g.Key >= 0 ? Of(g.Key) : FormationShape.Line))];
    }

    /// <summary>
    /// Remembers that <paramref name="shape"/> was asked for <paramref name="squad"/> (the command is on its way to the world).
    /// </summary>
    public void Ask(int squad, FormationShape shape) => _asked[squad] = shape;

    /// <summary>
    /// Remembers that the leader-ahead choice <paramref name="ahead"/> was asked for <paramref name="squad"/>.
    /// </summary>
    public void AskLeaderAhead(int squad, bool ahead) => _askedAhead[squad] = ahead;

    /// <summary>
    /// The world's shapes and leader-ahead squads now (world thread).
    /// </summary>
    internal void Publish(IReadOnlyDictionary<int, FormationShape> held, IReadOnlySet<int> ahead)
    {
        _held = held;
        _heldAhead = ahead;
    }
}

/// <summary>
/// Sets a player squad's formation shape (the Squads tab's button). Applied at once while the game is paused.
/// </summary>
public sealed record SetSquadShape(int Squad, FormationShape Shape) : SimCommand, IPausedCommand;

/// <summary>
/// Sets whether a player squad's leader walks alone ahead of its shape when the squad follows (the Squads tab's tick box). Applied at once while
/// the game is paused.
/// </summary>
public sealed record SetSquadLeaderAhead(int Squad, bool Ahead) : SimCommand, IPausedCommand;

/// <summary>
/// Sets the gap between bodies a player squad keeps while it follows: the spacing of its last formation drag (<see cref="SquadSpacing"/>).
/// </summary>
public sealed record SetSquadSpacing(int Squad, float Gap) : SimCommand, IPausedCommand;

/// <summary>
/// The world's side of <see cref="SquadShapes"/>: applies <see cref="SetSquadShape"/>, publishes the shapes, and keeps them in the save
/// (<see cref="IModSaveData"/>). A squad's id is new for every world, so the save names each squad by its members' lasting ids and a load gives the
/// shape to the squad most of them are in now: it follows a squad across a rename, a reorder and members joining or leaving.
/// </summary>
public sealed class SquadShapesSystem(SquadShapes store) : IPausedCommandHandler, IWorldReady, IModSaveData
{
    /// <summary>
    /// Keeps the shaped squads' followers at their places (<see cref="FollowShapes"/>).
    /// </summary>
    readonly FollowShapes _follow = new();

    /// <summary>
    /// The save format's version (1: no leader-ahead byte; 2: no spacing).
    /// </summary>
    const byte Version = 3;
    /// <summary>
    /// The saved spacing of a squad no drag spaced.
    /// </summary>
    const float NoGap = -1;

    /// <summary>
    /// The shapes other than a line, by squad id.
    /// </summary>
    readonly Dictionary<int, FormationShape> _shapes = [];
    /// <summary>
    /// The squads whose leader walks ahead of the shape.
    /// </summary>
    readonly HashSet<int> _ahead = [];
    /// <summary>
    /// The gap between bodies each squad's last formation drag gave it, by squad id.
    /// </summary>
    readonly Dictionary<int, float> _gaps = [];
    /// <summary>
    /// The saved squads not yet found in the world: their shape, leader-ahead choice and members' lasting ids.
    /// </summary>
    List<Saved> _loaded = [];
    /// <summary>
    /// The world, once seen.
    /// </summary>
    World? _world;

    public void Ready(World world, bool fromSave)
    {
        _world = world;
        _follow.Reset();
        Resolve(world);
        Publish();
    }

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        _world = world;
        if (_loaded.Count > 0) Resolve(world);

        bool changed = false;
        foreach (var command in commands) changed |= Take(world, command);

        if (changed) Publish();
        _follow.Apply(world, Follows());
    }

    /// <summary>
    /// How each squad with a shape, a leader ahead or a drag's spacing follows.
    /// </summary>
    Dictionary<int, SquadFollow> Follows() =>
        Squads().ToDictionary(id => id, id => new SquadFollow(_shapes.GetValueOrDefault(id), _ahead.Contains(id), _gaps.GetValueOrDefault(id, FollowSlots.Gap)));

    /// <summary>
    /// The squads with any choice kept, in id order.
    /// </summary>
    IEnumerable<int> Squads() => _shapes.Keys.Union(_ahead).Union(_gaps.Keys).Order();

    /// <summary>
    /// Applies a shape or leader-ahead command; whether it was one for a squad in the world.
    /// </summary>
    bool Take(World world, SimCommand command)
    {
        switch (command)
        {
            case SetSquadShape set when world.Squads.Find(set.Squad) is { } squad:
                if (set.Shape == FormationShape.Line) _shapes.Remove(set.Squad);
                else _shapes[set.Squad] = set.Shape;
                Name(world, squad);
                return true;

            case SetSquadLeaderAhead set when world.Squads.Find(set.Squad) is { } squad:
                if (set.Ahead) _ahead.Add(set.Squad);
                else _ahead.Remove(set.Squad);
                Name(world, squad);
                return true;

            case SetSquadSpacing set when world.Squads.Find(set.Squad) is { } squad && float.IsFinite(set.Gap):
                _gaps[set.Squad] = Math.Clamp(set.Gap, 0, SquadSpacing.MaxGap);
                Name(world, squad);
                return false;                                                  // nothing the interface shows

            default:
                return false;
        }
    }

    /// <summary>
    /// Gives the squad's members lasting ids: the save names the squad by them.
    /// </summary>
    static void Name(World world, Squad squad)
    {
        foreach (var member in squad.Members) world.LastingIds.GetOrGive(member);
    }

    public void Write(Stream stream)
    {
        var saved = new List<Saved>(_loaded);
        if (_world is { } world)
        {
            foreach (int id in Squads())
            {
                if (world.Squads.Find(id) is not { } squad) continue;

                ulong[] members = [.. squad.Members.Select(m => LastingOf(world, m)).Where(v => v != 0)];
                if (members.Length > 0) saved.Add(new(_shapes.GetValueOrDefault(id), _ahead.Contains(id), _gaps.GetValueOrDefault(id, NoGap), members));
            }
        }

        using var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        writer.Write(Version);
        writer.Write(saved.Count);
        foreach (var (shape, ahead, gap, members) in saved)
        {
            writer.Write((byte)shape);
            writer.Write(ahead);
            writer.Write(gap);
            writer.Write(members.Length);
            foreach (ulong m in members) writer.Write(m);
        }
    }

    public void Read(Stream stream)
    {
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        byte version = reader.ReadByte();
        if (version is < 1 or > Version) return;

        int count = reader.ReadInt32();
        var loaded = new List<Saved>(count);
        for (int i = 0; i < count; i++)
        {
            var shape = (FormationShape)reader.ReadByte();
            bool ahead = version >= 2 && reader.ReadBoolean();
            float gap = version >= 3 ? reader.ReadSingle() : NoGap;
            var members = new ulong[reader.ReadInt32()];
            for (int k = 0; k < members.Length; k++) members[k] = reader.ReadUInt64();
            if (Enum.IsDefined(shape)) loaded.Add(new(shape, ahead, gap, members));
        }

        _loaded = loaded;
        _shapes.Clear();
        _ahead.Clear();
        _gaps.Clear();
    }

    /// <summary>
    /// Gives each saved squad's shape to the squad most of its members are in now; one no member of which is in the world is kept for a later
    /// try (a squad stored off screen comes back) and saved again as it was.
    /// </summary>
    void Resolve(World world)
    {
        var waiting = new List<Saved>();
        foreach (var saved in _loaded)
        {
            var (shape, ahead, gap, members) = saved;
            var squad = members
                .Select(m => world.LastingIds.Find(new LastingId(m)))
                .Where(c => !c.IsNone && world.Characters.TryResolveNext(c, out _))
                .Select(c => world.Characters.TryResolveNext(c, out int slot) ? world.Characters.Cold(slot)?.SquadId ?? -1 : -1)
                .Where(s => s >= 0)
                .GroupBy(s => s)
                .OrderByDescending(g => g.Count())
                .ThenBy(g => g.Key)
                .Select(g => (int?)g.Key)
                .FirstOrDefault();
            if (squad is not { } id)
            {
                waiting.Add(saved);
                continue;
            }

            if (shape != FormationShape.Line) _shapes.TryAdd(id, shape);
            if (ahead) _ahead.Add(id);
            if (gap >= 0 && float.IsFinite(gap)) _gaps.TryAdd(id, Math.Min(gap, SquadSpacing.MaxGap));
        }

        _loaded = waiting;
    }

    /// <summary>
    /// Hands the interface a copy of the shapes.
    /// </summary>
    void Publish() => store.Publish(new Dictionary<int, FormationShape>(_shapes), new HashSet<int>(_ahead));

    /// <summary>
    /// A saved squad: its shape, whether its leader walks ahead, its drag's spacing (<see cref="NoGap"/>: none) and its members' lasting ids.
    /// </summary>
    readonly record struct Saved(FormationShape Shape, bool Ahead, float Gap, ulong[] Members);

    /// <summary>
    /// A character's lasting id, 0 when it has none (or is gone).
    /// </summary>
    static ulong LastingOf(World world, CharacterId id) =>
        world.Characters.TryResolveNext(id, out int slot) && world.Characters.Cold(slot) is { } cold ? cold.LastingId.Value : 0;
}
