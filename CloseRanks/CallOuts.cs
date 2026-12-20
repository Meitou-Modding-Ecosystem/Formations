using Meitou.Simulation;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Dialogue;

namespace CloseRanks;

/// <summary>
/// The group's call-outs (docs/close-ranks.md "Call-outs"): the leader names the member under attack as it stops, after the fight each carer names
/// the member it bandages, splints or carries, once per patient per stop, and on the road the leader names a guard whose walk or jog starts to set
/// the pace. Speech is not hashed or saved; serial steps only.
/// </summary>
sealed class CallOuts
{
    /// <summary>
    /// The patients already called out in each stopped leader's group, by leader slot.
    /// </summary>
    readonly SortedDictionary<int, HashSet<int>> _called = [];

    /// <summary>
    /// The guard each leader last named as setting the pace, by leader slot; forgotten when no walk or jog sets its pace.
    /// </summary>
    readonly SortedDictionary<int, int> _pacersNamed = [];

    /// <summary>
    /// Says a line over a character, only when it is free if asked; returns whether it was said. The dialogue system's speech bubble by default.
    /// </summary>
    internal Func<World, CharacterId, string, bool, bool> Voice { get; set; } = Speak;

    /// <summary>
    /// The group has just stopped: the leader names the member under attack, or a guard names the leader when only the leader is.
    /// </summary>
    public void Stopped(World world, int leader, BodyguardGroup group)
    {
        _called[leader] = [];
        var attacked = group.Members.Where(s => UnderAttack(world, s)).ToList();
        int named = attacked.FirstOrDefault(s => s != leader, -1);
        int speaker = leader;
        if (named < 0 && attacked.Contains(leader))
        {
            named = leader;
            speaker = group.Members.FirstOrDefault(s => s != leader && Up(world, s), -1);
        }

        if (named >= 0 && speaker >= 0) Call(world, speaker, named, BarkKind.Stop, onlyWhenFree: false);
    }

    /// <summary>
    /// The stopped group waits for care: the first carer not yet heard names its patient.
    /// </summary>
    public void Care(World world, int leader, BodyguardGroup group)
    {
        if (!_called.TryGetValue(leader, out var called)) _called[leader] = called = [];

        foreach (int carer in group.Members)
        {
            if (world.Characters.Cold(carer)?.Running is not { } run || Barks.OfCare(run.Row) is not { } kind) continue;

            int patient = Patient(world, carer, run.Target);
            if (patient < 0 || patient == carer || called.Contains(patient)) continue;

            if (Call(world, carer, patient, kind, onlyWhenFree: true)) called.Add(patient);
            return;
        }
    }

    /// <summary>
    /// The leaders' pace on the road, by leader slot (<see cref="LeaderPace.Pacers"/>): a moving leader names a guard whose walk or jog has started to
    /// set its pace, once until another guard or nobody sets it.
    /// </summary>
    public void Paced(World world, IReadOnlyDictionary<int, int> pacers)
    {
        foreach (int slot in _pacersNamed.Keys.Where(s => !pacers.ContainsKey(s)).ToList()) _pacersNamed.Remove(slot);

        foreach (var (leader, pacer) in pacers)
        {
            if (_pacersNamed.TryGetValue(leader, out int named) && named == pacer) continue;
            if (!Moving(world, leader)) continue;

            if (Call(world, leader, pacer, BarkKind.Pace, onlyWhenFree: true)) _pacersNamed[leader] = pacer;
        }
    }

    /// <summary>
    /// Forgets the call-outs of leaders no longer stopped.
    /// </summary>
    public void Keep(IEnumerable<int> stopped)
    {
        var keep = stopped.ToHashSet();
        foreach (int slot in _called.Keys.Where(s => !keep.Contains(s)).ToList()) _called.Remove(slot);
    }

    /// <summary>
    /// Whether the member is in a fight or has a threat standing against it.
    /// </summary>
    internal static bool UnderAttack(World world, int slot) =>
        world.Characters.Cold(slot) is { InCombat: true } || world.SystemOf<CombatSystem>()?.Threatened(world, slot) == true;

    /// <summary>
    /// The carer's patient: the one it treats, else its task's target; -1 for none.
    /// </summary>
    static int Patient(World world, int carer, CharacterId target)
    {
        var treated = world.Characters.Cold(carer)!.TreatTarget;
        var id = treated.IsNone ? target : treated;
        return !id.IsNone && world.Characters.TryResolveNext(id, out int slot) ? slot : -1;
    }

    /// <summary>
    /// <paramref name="speaker"/> calls out <paramref name="named"/> with a line of <paramref name="kind"/> in its race's speech.
    /// </summary>
    bool Call(World world, int speaker, int named, BarkKind kind, bool onlyWhenFree)
    {
        var table = world.Characters;
        string name = table.Cold(named)?.Name ?? "";
        if (name.Length == 0 || !Up(world, speaker)) return false;

        bool hive = Barks.Hiver(table.Cold(speaker)!.Race?.Name);
        ulong seed = (ulong)world.Tick * 1_000_003UL + (ulong)speaker;
        return Voice(world, table.IdOf(speaker), Barks.Line(kind, hive, seed, name), onlyWhenFree);
    }

    /// <summary>
    /// Whether the character is on the move.
    /// </summary>
    static bool Moving(World world, int slot)
    {
        var v = world.Characters.Previous[slot].Velocity;
        return v.X * v.X + v.Z * v.Z > 1;
    }

    /// <summary>
    /// Whether the character can speak: in the world and not down.
    /// </summary>
    static bool Up(World world, int slot) => world.Characters.Cold(slot) is { } cold && cold.Medical is not { Incapacitated: true };

    /// <summary>
    /// The line in a speech bubble over the speaker, written to the dialogue log as the game's bubble lines are.
    /// </summary>
    static bool Speak(World world, CharacterId who, string text, bool onlyWhenFree) =>
        world.SystemOf<DialogueSystem>()?.Say(world, who, text, new SpeechOptions { Logged = true, OnlyWhenFree = onlyWhenFree }) == true;
}
