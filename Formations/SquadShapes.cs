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
    /// The squads whose leader walks out in front, the formation behind (world thread publishes; read on the host).
    /// </summary>
    volatile IReadOnlySet<int> _leading = new HashSet<int>();
    /// <summary>
    /// The lead-out choices asked for and not yet seen held, by squad id (host thread only).
    /// </summary>
    readonly Dictionary<int, bool> _askedLead = [];

    /// <summary>
    /// Whether a squad's leader walks out in front with the formation behind: the choice last asked for until the world holds it.
    /// </summary>
    public bool LeadsOut(int squad)
    {
        bool held = _leading.Contains(squad);
        if (_askedLead.TryGetValue(squad, out bool asked))
        {
            if (asked != held) return asked;
            _askedLead.Remove(squad);
        }

        return held;
    }

    /// <summary>
    /// Remembers that lead-out <paramref name="on"/> was asked for <paramref name="squad"/>.
    /// </summary>
    public void AskLead(int squad, bool on) => _askedLead[squad] = on;

    /// <summary>
    /// The world's lead-out squads now (world thread).
    /// </summary>
    internal void PublishLeading(IReadOnlySet<int> leading) => _leading = leading;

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
/// Sets whether a player squad's leader walks out in front with the formation following behind (the Squads tab's tick box). Applied at once
/// while the game is paused.
/// </summary>
public sealed record SetSquadLeadOut(int Squad, bool On) : SimCommand, IPausedCommand;

/// <summary>
/// The world's side of <see cref="SquadShapes"/>: applies <see cref="SetSquadShape"/> and <see cref="SetSquadLeadOut"/>, publishes them, and keeps them in the save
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
    /// The squads whose leader walks out in front.
    /// </summary>
    readonly HashSet<int> _leading = [];
    /// <summary>
    /// The saved squads not yet found in the world: their shape, lead-out and members' lasting ids.
    /// </summary>
    List<(FormationShape Shape, bool LeadOut, ulong[] Members)> _loaded = [];
    /// <summary>
    /// The bit of a saved shape byte marking a squad whose leader walks out in front.
    /// </summary>
    const byte LeadOutBit = 0x80;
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
            if (command is SetSquadShape set && world.Squads.Find(set.Squad) is { } squad)
            {
                if (set.Shape == FormationShape.Line) _shapes.Remove(set.Squad);
                else _shapes[set.Squad] = set.Shape;
                Name(world, squad);
                changed = true;
            }
            else if (command is SetSquadLeadOut lead && world.Squads.Find(lead.Squad) is { } led)
            {
                if (lead.On) _leading.Add(lead.Squad);
                else _leading.Remove(lead.Squad);
                Name(world, led);
                changed = true;
            }
        }

        if (changed) Publish();
        _follow.Apply(world, _shapes, _leading);
    }

    /// <summary>
    /// Gives a squad's members lasting ids: the save names the squad by them.
    /// </summary>
    static void Name(World world, Meitou.Simulation.Factions.Squad squad)
    {
        foreach (var member in squad.Members) world.LastingIds.GetOrGive(member);
    }

    public void Write(Stream stream)
    {
        var saved = new List<(FormationShape Shape, bool LeadOut, ulong[] Members)>(_loaded);
        if (_world is { } world)
        {
            foreach (int id in _shapes.Keys.Union(_leading).Order())
            {
                if (world.Squads.Find(id) is not { } squad) continue;

                ulong[] members = [.. squad.Members.Select(m => LastingOf(world, m)).Where(v => v != 0)];
                if (members.Length > 0) saved.Add((_shapes.GetValueOrDefault(id), _leading.Contains(id), members));
            }
        }

        using var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        writer.Write(Version);
        writer.Write(saved.Count);
        foreach (var (shape, leadOut, members) in saved)
        {
            writer.Write((byte)((byte)shape | (leadOut ? LeadOutBit : 0)));
            writer.Write(members.Length);
            foreach (ulong m in members) writer.Write(m);
        }
    }

    public void Read(Stream stream)
    {
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        if (reader.ReadByte() != Version) return;

        int count = reader.ReadInt32();
        var loaded = new List<(FormationShape, bool, ulong[])>(count);
        for (int i = 0; i < count; i++)
        {
            byte packed = reader.ReadByte();
            var shape = (FormationShape)(packed & ~LeadOutBit);
            var members = new ulong[reader.ReadInt32()];
            for (int k = 0; k < members.Length; k++) members[k] = reader.ReadUInt64();
            if (Enum.IsDefined(shape)) loaded.Add((shape, (packed & LeadOutBit) != 0, members));
        }

        _loaded = loaded;
        _shapes.Clear();
        _leading.Clear();
    }

    /// <summary>
    /// Gives each saved squad's shape to the squad most of its members are in now; one no member of which is in the world is kept for a later
    /// try (a squad stored off screen comes back) and saved again as it was.
    /// </summary>
    void Resolve(World world)
    {
        var waiting = new List<(FormationShape, bool, ulong[])>();
        foreach (var (shape, leadOut, members) in _loaded)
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
            if (squad is { } id)
            {
                if (shape != FormationShape.Line) _shapes.TryAdd(id, shape);
                if (leadOut) _leading.Add(id);
            }
            else waiting.Add((shape, leadOut, members));
        }

        _loaded = waiting;
    }

    /// <summary>
    /// Hands the interface a copy of the shapes.
    /// </summary>
    void Publish()
    {
        store.Publish(new Dictionary<int, FormationShape>(_shapes));
        store.PublishLeading(new HashSet<int>(_leading));
    }

    /// <summary>
    /// A character's lasting id, 0 when it has none (or is gone).
    /// </summary>
    static ulong LastingOf(World world, CharacterId id) =>
        world.Characters.TryResolveNext(id, out int slot) && world.Characters.Cold(slot) is { } cold ? cold.LastingId.Value : 0;
}
