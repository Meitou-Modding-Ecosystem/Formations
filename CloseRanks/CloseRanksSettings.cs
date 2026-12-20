using Meitou.Modding;

namespace CloseRanks;

/// <summary>
/// The mod's settings, shown under its row on the Settings screen's Mods page. The world copies them in its own serial step
/// (<see cref="CloseRanksSystem"/>), never mid-tick.
/// </summary>
public sealed class CloseRanksSettings
{
    /// <summary>
    /// Whether bodyguard groups stop together when attacked and wait for treatment before moving on.
    /// </summary>
    [Setting("Bodyguards close ranks", Hint = "When anyone in a bodyguard group is attacked, a guarded character set to group speed stops to fight "
        + "beside its guards, then waits for first aid, splints and rescues before walking on.")]
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Whether a guarded character on the move walks at the pace of its slowest guard.
    /// </summary>
    [Setting("Leaders keep their guards' pace", Hint = "A guarded character set to group speed walks no faster than its slowest guard or the walk or jog a guard is set to, "
        + "and slower while a guard is far behind.",
        VisibleWhen = nameof(Enabled))]
    public bool LeaderPace { get; set; } = true;

    /// <summary>
    /// Whether hired NPCs (mercenaries and others guarding or following a player character) count as guards: their fights stop the leader and
    /// their pace holds it. Off: they follow as in the base game and the group ignores them.
    /// </summary>
    [Setting("Hired guards close ranks", Hint = "Mercenaries and other NPCs guarding or following your characters count as guards: their fights stop "
        + "the leader and the leader keeps their pace.", VisibleWhen = nameof(Enabled))]
    public bool HiredGuards { get; set; }

    /// <summary>
    /// Whether the group calls out during a stop: the leader names the member under attack, and medics and rescuers name their patients.
    /// </summary>
    [Setting("Guards call out", Hint = "When the group stops, the leader shouts who is under attack, and while it waits medics and rescuers "
        + "call out who they are tending.", VisibleWhen = nameof(Enabled))]
    public bool CallOuts { get; set; } = true;

    /// <summary>
    /// The mod version whose What's new window the player closed ("" for none). Never shown in the menu.
    /// </summary>
    [Setting("What's new seen at", VisibleWhen = nameof(HideSeenVersion))]
    public string SeenVersion { get; set; } = "";

    /// <summary>
    /// Always false: hides <see cref="SeenVersion"/> from the settings page.
    /// </summary>
    public bool HideSeenVersion => false;
}
