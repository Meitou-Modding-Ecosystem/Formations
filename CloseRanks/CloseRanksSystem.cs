using System.Numerics;
using Meitou.Data.Gameplay.Ai;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Player;

namespace CloseRanks;

/// <summary>
/// The world's side of the mod (docs/close-ranks.md): each step it finds the bodyguard groups, stops a group's leader when a fight starts around any
/// member, waits through the fight and the care after it, then gives the leader its move orders back. An order the player gives a stopped leader
/// ends the stop and is never stopped again until it is done or replaced. Runs in the serial world step; saves its stops and exempt orders.
/// </summary>
public sealed class CloseRanksSystem(CloseRanksSettings settings, EngineHooks hooks) : IWorldReady, IStateHashed, IModSaveData
{
    #region State

    /// <summary>
    /// The save format's version.
    /// </summary>
    const byte Version = 1;

    /// <summary>
    /// Ticks with no fight and no care in sight before a stopped leader walks on: one think of the AI (its default period), so a medic who has just
    /// seen a patient has started, and two without <see cref="EngineHooks.JobCheck"/>, when only care under way is seen.
    /// </summary>
    internal const int Grace = 15;

    /// <summary>
    /// The stopped leaders, by slot.
    /// </summary>
    readonly SortedDictionary<int, Hold> _holds = [];

    /// <summary>
    /// The orders of each leader the player gave during a stop, by leader slot: no stop interrupts them.
    /// </summary>
    readonly SortedDictionary<int, List<OrderEntry>> _exempt = [];

    /// <summary>
    /// The leaders whose group was fighting at the last step.
    /// </summary>
    readonly SortedSet<int> _fighting = [];

    /// <summary>
    /// The stops and exemptions read from a save and not yet matched to the world.
    /// </summary>
    List<SavedLeader> _loaded = [];

    /// <summary>
    /// Holds travelling leaders to their guards' pace.
    /// </summary>
    readonly LeaderPace _pace = new(hooks.SpeedCaps, hooks.OtherCaps);

    /// <summary>
    /// The group's call-outs during stops.
    /// </summary>
    readonly CallOuts _callOuts = new();

    /// <summary>
    /// The world, once seen.
    /// </summary>
    World? _world;

    /// <summary>
    /// The settings as the world copied them at its last step.
    /// </summary>
    bool _enabled;

    /// <summary>
    /// Whether leaders keep their guards' pace, as copied at the last step.
    /// </summary>
    bool _leaderPace;

    /// <summary>
    /// Whether hired NPCs count as guards, as copied at the last step.
    /// </summary>
    bool _hired;

    /// <summary>
    /// Whether the group calls out during stops, as copied at the last step.
    /// </summary>
    bool _calls;

    #endregion

    #region Steps

    public void Ready(World world, bool fromSave)
    {
        _world = world;
        _fighting.Clear();
        Resolve(world);
    }

    public void SlowWorld(World world)
    {
        _world = world;
        _enabled = settings.Enabled;
        _leaderPace = _enabled && settings.LeaderPace;
        _hired = _enabled && settings.HiredGuards;
        _calls = _enabled && settings.CallOuts;
        if (_loaded.Count > 0) Resolve(world);

        if (!_enabled)
        {
            ReleaseAll(world);
            return;
        }

        var groups = BodyguardGroups.Of(world, _hired);
        var leaders = Leaders(world, groups);
        DropLost(world, leaders);

        foreach (var (leader, group) in leaders) Step(world, leader, group, Fighting(world, group));
        _callOuts.Keep(_holds.Keys);

        _pace.Apply(world, _leaderPace ? [.. leaders.Where(l => !_holds.ContainsKey(l.Leader))] : []);
        _callOuts.Paced(world, _calls ? _pace.Pacers : new Dictionary<int, int>());
    }

    /// <summary>
    /// One leader's step: prune its exemptions, then follow its stop if it has one, else stop it when a fight has just started.
    /// </summary>
    void Step(World world, int leader, BodyguardGroup group, bool fighting)
    {
        var cold = world.Characters.Cold(leader)!;
        Prune(leader, cold);

        if (_holds.TryGetValue(leader, out var hold)) Follow(world, leader, cold, hold, group, fighting);
        else if (fighting && !_fighting.Contains(leader) && Stoppable(leader, cold)) Stop(world, leader, cold, group);

        if (fighting) _fighting.Add(leader);
        else _fighting.Remove(leader);
    }

    /// <summary>
    /// A stopped leader's step: an order from the player ends the stop and is exempt; else the stop lasts through the fight and the care after it,
    /// and the leader walks on once both have been over for <see cref="Grace"/> ticks.
    /// </summary>
    void Follow(World world, int leader, CharacterCold cold, Hold hold, BodyguardGroup group, bool fighting)
    {
        if (cold.OrderQueue.Count > 0)
        {
            _holds.Remove(leader);
            _exempt[leader] = [.. cold.OrderQueue];
            Name(world, leader);
            return;
        }

        if (fighting)
        {
            hold.QuietSince = -1;
            return;
        }

        if (TreatmentWatch.Pending(world, group.Members, hooks.JobCheck))
        {
            hold.QuietSince = -1;
            if (_calls) _callOuts.Care(world, leader, group);
            return;
        }

        if (hold.QuietSince < 0) hold.QuietSince = world.Tick;
        if (world.Tick - hold.QuietSince >= QuietNeeded) Resume(world, leader);
    }

    /// <summary>
    /// The quiet ticks a stop needs before the leader walks on.
    /// </summary>
    int QuietNeeded => hooks.JobCheck is null ? 2 * Grace : Grace;

    #endregion

    #region Stops

    /// <summary>
    /// Whether a fight may stop the leader: it is up, has move orders and no other orders, and none of them is exempt.
    /// </summary>
    bool Stoppable(int leader, CharacterCold cold)
    {
        if (cold.Medical is { Incapacitated: true }) return false;

        var orders = Orders(cold);
        if (orders.Count == 0 || orders.Any(o => !o.IsMove)) return false;

        return !_exempt.ContainsKey(leader);
    }

    /// <summary>
    /// The orders the leader travels on: its order queue, else, while it walks on a move of its second list, that list's entries not done yet. A
    /// load puts a saved queue in the second list (<c>CharacterCold.SecondList</c>), so a leader walking on a move order from a save has an empty
    /// queue; the stop clears that list too.
    /// </summary>
    static List<OrderEntry> Orders(CharacterCold cold)
    {
        if (cold.OrderQueue.Count > 0) return [.. cold.OrderQueue];
        if (!cold.SecondList.Any(o => o.IsMove && o.Started && !o.Spent)) return [];

        return [.. cold.SecondList.Where(o => !o.Spent)];
    }

    /// <summary>
    /// Keeps the leader's move points and stops it as the stop key does: its orders and goal go, its jobs stay, so it fights by its own choice. The
    /// leader calls out the member under attack.
    /// </summary>
    void Stop(World world, int leader, CharacterCold cold, BodyguardGroup group)
    {
        _holds[leader] = new Hold([.. Orders(cold).Select(o => o.Point)]);
        Name(world, leader);
        PlayerOrders.Stop(world, leader, cold);
        if (_calls) _callOuts.Stopped(world, leader, group);
    }

    /// <summary>
    /// Gives the leader a lasting id now, in the world's step: the save names it by that id and may not hand out ids itself.
    /// </summary>
    static void Name(World world, int leader) => world.LastingIds.GetOrGive(world.Characters.IdOf(leader));

    /// <summary>
    /// Gives the stopped leader its move orders back, in their order, and ends the stop.
    /// </summary>
    void Resume(World world, int leader)
    {
        if (!_holds.Remove(leader, out var hold)) return;

        var id = world.Characters.IdOf(leader);
        for (int i = 0; i < hold.Points.Count; i++) world.GiveOrder(id, TaskType.MoveCusOrdered, point: hold.Points[i], queued: i > 0);
    }

    /// <summary>
    /// Ends the stops and exemptions of characters no longer leading a group at group speed: a living one walks on, a dead one is forgotten.
    /// </summary>
    void DropLost(World world, IReadOnlyList<(int Leader, BodyguardGroup Group)> leaders)
    {
        var now = leaders.Select(l => l.Leader).ToHashSet();
        foreach (int slot in _holds.Keys.Where(s => !now.Contains(s)).ToList())
        {
            if (Alive(world, slot)) Resume(world, slot);
            else _holds.Remove(slot);
        }

        foreach (int slot in _exempt.Keys.Where(s => !now.Contains(s)).ToList()) _exempt.Remove(slot);
        _fighting.IntersectWith(now);
    }

    /// <summary>
    /// The setting turned off: every stopped leader walks on, and the mod forgets its exemptions and lifts its caps.
    /// </summary>
    void ReleaseAll(World world)
    {
        foreach (int slot in _holds.Keys.ToList())
        {
            if (Alive(world, slot)) Resume(world, slot);
            else _holds.Remove(slot);
        }

        _exempt.Clear();
        _fighting.Clear();
        _pace.Clear(world);
    }

    /// <summary>
    /// Forgets the leader's exempt orders that have left its queue (done or replaced).
    /// </summary>
    void Prune(int leader, CharacterCold cold)
    {
        if (!_exempt.TryGetValue(leader, out var orders)) return;

        orders.RemoveAll(o => !cold.OrderQueue.Contains(o));
        if (orders.Count == 0) _exempt.Remove(leader);
    }

    #endregion

    #region Reads

    /// <summary>
    /// Each group's leaders set to group speed, with their group, in slot order: a leader the player sets to walk, jog or run keeps its own way.
    /// </summary>
    static List<(int Leader, BodyguardGroup Group)> Leaders(World world, List<BodyguardGroup> groups) =>
        [.. groups
            .SelectMany(g => g.Leaders.Select(l => (l, g)))
            .Where(l => world.Characters.Cold(l.l)?.RunSpeed == SpeedMode.Group)
            .OrderBy(l => l.l)];

    /// <summary>
    /// Whether any member of the group is in a fight or has a threat standing against it.
    /// </summary>
    static bool Fighting(World world, BodyguardGroup group) => group.Members.Any(slot => CallOuts.UnderAttack(world, slot));

    /// <summary>
    /// Whether a living character is in the slot.
    /// </summary>
    static bool Alive(World world, int slot) =>
        (uint)slot < (uint)world.Characters.HighWater && world.Characters.Previous[slot].Alive && world.Characters.Cold(slot) is not null;

    /// <summary>
    /// The stopped leaders' slots, for tests and the debug view.
    /// </summary>
    public IReadOnlyCollection<int> Stopped => _holds.Keys;

    /// <summary>
    /// Whether the leader in <paramref name="slot"/> has exempt orders.
    /// </summary>
    public bool Exempt(int slot) => _exempt.ContainsKey(slot);

    /// <summary>
    /// Says the call-outs; tests swap it to hear them.
    /// </summary>
    internal Func<World, CharacterId, string, bool, bool> Voice
    {
        get => _callOuts.Voice;
        set => _callOuts.Voice = value;
    }

    public void Hash(ref StateHasher hasher)
    {
        hasher.Add(_holds.Count);
        foreach (var (slot, hold) in _holds)
        {
            hasher.Add(slot);
            hasher.Add(hold.QuietSince);
            foreach (var p in hold.Points) hasher.Add(p);
        }

        hasher.Add(_exempt.Count);
        foreach (var (slot, orders) in _exempt)
        {
            hasher.Add(slot);
            hasher.Add(orders.Count);
        }

        foreach (int slot in _fighting) hasher.Add(slot);
    }

    #endregion

    #region Save

    public void Write(Stream stream)
    {
        var saved = new List<SavedLeader>(_loaded);
        if (_world is { } world) saved.AddRange(Current(world));

        using var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        writer.Write(Version);
        writer.Write(saved.Count);
        foreach (var leader in saved) leader.Write(writer);
    }

    public void Read(Stream stream)
    {
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        if (reader.ReadByte() is not Version) return;

        int count = reader.ReadInt32();
        var loaded = new List<SavedLeader>(count);
        for (int i = 0; i < count; i++) loaded.Add(SavedLeader.Read(reader));

        _loaded = loaded;
        _holds.Clear();
        _exempt.Clear();
        _fighting.Clear();
    }

    /// <summary>
    /// The world's stops and exemptions, each leader named by the lasting id it was given when stopped or exempted. A pure read: the save may not
    /// hand out ids or resolve slots.
    /// </summary>
    IEnumerable<SavedLeader> Current(World world)
    {
        var slots = _holds.Keys.Union(_exempt.Keys).Order();
        foreach (int slot in slots)
        {
            if (world.Characters.Cold(slot) is not { LastingId: { IsNone: false } id }) continue;

            ulong lasting = id.Value;
            var hold = _holds.GetValueOrDefault(slot);
            Vector3[] exempt = [.. _exempt.GetValueOrDefault(slot)?.Select(o => o.Point) ?? []];
            yield return new SavedLeader(lasting, hold is not null, [.. hold?.Points ?? []], exempt);
        }
    }

    /// <summary>
    /// Gives each saved leader found in the world its stop and its exempt orders back (matched to its queue by move point); one not in the world
    /// is kept for a later try and saved again as it was.
    /// </summary>
    void Resolve(World world)
    {
        var waiting = new List<SavedLeader>();
        foreach (var saved in _loaded)
        {
            var id = world.LastingIds.Find(new LastingId(saved.Lasting));
            if (id.IsNone || !world.Characters.TryResolveNext(id, out int slot) || world.Characters.Cold(slot) is not { } cold)
            {
                waiting.Add(saved);
                continue;
            }

            if (saved.Held) _holds[slot] = new Hold([.. saved.Points]);
            var exempt = cold.OrderQueue.Where(o => o.IsMove && saved.Exempt.Contains(o.Point)).ToList();
            if (exempt.Count > 0) _exempt[slot] = exempt;
        }

        _loaded = waiting;
    }

    #endregion
}

/// <summary>
/// A stopped leader: the points of the move orders it had, in order, and the tick since which neither fight nor care has held it (-1: not quiet).
/// </summary>
sealed class Hold(List<Vector3> points)
{
    /// <summary>
    /// The move points to give back.
    /// </summary>
    public List<Vector3> Points { get; } = points;

    /// <summary>
    /// The tick the quiet began; -1 while a fight or care goes on.
    /// </summary>
    public long QuietSince { get; set; } = -1;
}

/// <summary>
/// A leader as the save keeps it: its lasting id, whether it was stopped and with which move points, and the points of its exempt orders.
/// </summary>
readonly record struct SavedLeader(ulong Lasting, bool Held, Vector3[] Points, Vector3[] Exempt)
{
    /// <summary>
    /// Writes the leader.
    /// </summary>
    public void Write(BinaryWriter writer)
    {
        writer.Write(Lasting);
        writer.Write(Held);
        WritePoints(writer, Points);
        WritePoints(writer, Exempt);
    }

    /// <summary>
    /// Reads a leader <see cref="Write"/> wrote.
    /// </summary>
    public static SavedLeader Read(BinaryReader reader)
    {
        ulong lasting = reader.ReadUInt64();
        bool held = reader.ReadBoolean();
        return new SavedLeader(lasting, held, ReadPoints(reader), ReadPoints(reader));
    }

    static void WritePoints(BinaryWriter writer, Vector3[] points)
    {
        writer.Write(points.Length);
        foreach (var p in points)
        {
            writer.Write(p.X);
            writer.Write(p.Y);
            writer.Write(p.Z);
        }
    }

    static Vector3[] ReadPoints(BinaryReader reader)
    {
        var points = new Vector3[reader.ReadInt32()];
        for (int i = 0; i < points.Length; i++) points[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        return points;
    }
}
