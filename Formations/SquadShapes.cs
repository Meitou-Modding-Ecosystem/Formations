using Meitou.Modding;
using Meitou.Simulation;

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
    /// The world's shapes now (world thread).
    /// </summary>
    internal void Publish(IReadOnlyDictionary<int, FormationShape> held) => _held = held;
}

/// <summary>
/// Sets a player squad's formation shape (the Squads tab's button). Applied at once while the game is paused.
/// </summary>
public sealed record SetSquadShape(int Squad, FormationShape Shape) : SimCommand, IPausedCommand;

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
    /// The save format's version.
    /// </summary>
    const byte Version = 1;

    /// <summary>
    /// The shapes other than a line, by squad id.
    /// </summary>
    readonly Dictionary<int, FormationShape> _shapes = [];
    /// <summary>
    /// The saved squads not yet found in the world: their shape and members' lasting ids.
    /// </summary>
    List<(FormationShape Shape, ulong[] Members)> _loaded = [];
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
        foreach (var command in commands)
        {
            if (command is not SetSquadShape set || world.Squads.Find(set.Squad) is not { } squad) continue;

            if (set.Shape == FormationShape.Line) _shapes.Remove(set.Squad);
            else
            {
                _shapes[set.Squad] = set.Shape;
                foreach (var member in squad.Members) world.LastingIds.GetOrGive(member);   // named by them in the save
            }
            changed = true;
        }

        if (changed) Publish();
        _follow.Apply(world, _shapes);
    }

    public void Write(Stream stream)
    {
        var saved = new List<(FormationShape Shape, ulong[] Members)>(_loaded);
        if (_world is { } world)
        {
            foreach (var (id, shape) in _shapes.OrderBy(p => p.Key))
            {
                if (world.Squads.Find(id) is not { } squad) continue;

                ulong[] members = [.. squad.Members.Select(m => LastingOf(world, m)).Where(v => v != 0)];
                if (members.Length > 0) saved.Add((shape, members));
            }
        }

        using var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        writer.Write(Version);
        writer.Write(saved.Count);
        foreach (var (shape, members) in saved)
        {
            writer.Write((byte)shape);
            writer.Write(members.Length);
            foreach (ulong m in members) writer.Write(m);
        }
    }

    public void Read(Stream stream)
    {
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        if (reader.ReadByte() != Version) return;

        int count = reader.ReadInt32();
        var loaded = new List<(FormationShape, ulong[])>(count);
        for (int i = 0; i < count; i++)
        {
            var shape = (FormationShape)reader.ReadByte();
            var members = new ulong[reader.ReadInt32()];
            for (int k = 0; k < members.Length; k++) members[k] = reader.ReadUInt64();
            if (Enum.IsDefined(shape)) loaded.Add((shape, members));
        }

        _loaded = loaded;
        _shapes.Clear();
    }

    /// <summary>
    /// Gives each saved squad's shape to the squad most of its members are in now; one no member of which is in the world is kept for a later
    /// try (a squad stored off screen comes back) and saved again as it was.
    /// </summary>
    void Resolve(World world)
    {
        var waiting = new List<(FormationShape, ulong[])>();
        foreach (var (shape, members) in _loaded)
        {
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
            if (squad is { } id) _shapes.TryAdd(id, shape);
            else waiting.Add((shape, members));
        }

        _loaded = waiting;
    }

    /// <summary>
    /// Hands the interface a copy of the shapes.
    /// </summary>
    void Publish() => store.Publish(new Dictionary<int, FormationShape>(_shapes));

    /// <summary>
    /// A character's lasting id, 0 when it has none (or is gone).
    /// </summary>
    static ulong LastingOf(World world, CharacterId id) =>
        world.Characters.TryResolveNext(id, out int slot) && world.Characters.Cold(slot) is { } cold ? cold.LastingId.Value : 0;
}
