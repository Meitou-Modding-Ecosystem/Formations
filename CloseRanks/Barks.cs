using GutenStructure.Localisation;
using Meitou.Data.Gameplay.Ai;

namespace CloseRanks;

/// <summary>
/// What a call-out is about: the leader stopping for a member under attack, or a carer naming the patient it treats, splints or carries.
/// </summary>
public enum BarkKind
{
    /// <summary>
    /// The group stops because a member is under attack.
    /// </summary>
    Stop,

    /// <summary>
    /// A medic bandaging a patient.
    /// </summary>
    Bandage,

    /// <summary>
    /// A medic splinting a patient's limb.
    /// </summary>
    Splint,

    /// <summary>
    /// A rescuer picking up a downed member.
    /// </summary>
    Rescue,

    /// <summary>
    /// The leader on the road naming the guard whose walk or jog sets the group's pace.
    /// </summary>
    Pace,
}

/// <summary>
/// The call-out lines (docs/close-ranks.md "Call-outs"), embedded from <c>Barks/*.txt</c>: one line per row, <c>{name}</c> standing for the member
/// called out. Hivers have their own lists, in the hive's "this one" speech. A line is picked from the tick and the speaker, so a replay says the same.
/// </summary>
public static class Barks
{
    /// <summary>
    /// What <c>{name}</c> stands for in a line.
    /// </summary>
    public const string NameToken = "{name}";

    /// <summary>
    /// The lines by kind, for everyone but hivers.
    /// </summary>
    static readonly Dictionary<BarkKind, string[]> CommonLines = Load(hive: false);

    /// <summary>
    /// The lines by kind, for hivers.
    /// </summary>
    static readonly Dictionary<BarkKind, string[]> HiveLines = Load(hive: true);

    /// <summary>
    /// The lines of <paramref name="kind"/> for a hiver or anyone else.
    /// </summary>
    public static IReadOnlyList<string> Lines(BarkKind kind, bool hive) => (hive ? HiveLines : CommonLines)[kind];

    /// <summary>
    /// A line of <paramref name="kind"/> naming <paramref name="name"/>, picked by <paramref name="seed"/>, in the game's language.
    /// </summary>
    public static string Line(BarkKind kind, bool hive, ulong seed, string name)
    {
        var lines = Lines(kind, hive);
        return ModText.Get(lines[(int)(Mix(seed) % (ulong)lines.Count)]).Replace(NameToken, name, StringComparison.Ordinal);
    }

    /// <summary>
    /// The kind of call-out a running care task makes, or null for a task that is not care.
    /// </summary>
    public static BarkKind? OfCare(TaskType row) => row switch
    {
        TaskType.JobMedic or TaskType.FirstAidOrder => BarkKind.Bandage,
        TaskType.SplintJob or TaskType.SplintOrder => BarkKind.Splint,
        TaskType.FindAndRescueIfTheresBeds => BarkKind.Rescue,
        _ => null,
    };

    /// <summary>
    /// Whether a race speaks as a hiver: any of the hive races (prince, workers, soldiers, the southern hive).
    /// </summary>
    public static bool Hiver(string? raceName) => raceName?.Contains("Hive", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>
    /// Spreads a seed over the bits (SplitMix64's finaliser), so neighbouring ticks pick far-apart lines.
    /// </summary>
    static ulong Mix(ulong x)
    {
        x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
        x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
        return x ^ (x >> 31);
    }

    /// <summary>
    /// Reads every kind's embedded list.
    /// </summary>
    static Dictionary<BarkKind, string[]> Load(bool hive) =>
        Enum.GetValues<BarkKind>().ToDictionary(k => k, k => Read($"CloseRanks.Barks.{k}{(hive ? "Hive" : "")}.txt"));

    /// <summary>
    /// The non-empty rows of one embedded list.
    /// </summary>
    static string[] Read(string resource)
    {
        using var stream = typeof(Barks).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"missing bark list {resource}");
        using var reader = new StreamReader(stream);
        return [.. reader.ReadToEnd().Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0)];
    }
}
