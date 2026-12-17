using GutenStructure.Localisation;
using GutenStructure.WhatsNew;
using Meitou.Modding;
using Meitou.Simulation;

namespace CloseRanks;

/// <summary>
/// The mod's entry, named by "entry" in meitou.json (docs/close-ranks.md): characters who bodyguard each other keep together on the road. When one of
/// them is attacked, the character they guard stops and fights with them; after the fight it waits while the group's medics, splinters and rescuers
/// still have work, then walks on to where it was ordered.
/// </summary>
public sealed class CloseRanksMod : IMod
{
    /// <summary>
    /// The mod's manifest id.
    /// </summary>
    public const string Id = "close.ranks";

    public void Initialize(ModContext context)
    {
        ModText.Register(context);
        var settings = new CloseRanksSettings();
        WhatsNewWindow.Add(context, context.AddSettings(settings));

        var hooks = EngineHooks.Find();
        if (hooks.JobCheck is null) context.Log("this Meitou build has no DecisionSystem.JobCheck: after a fight the group waits only for treatments under way");
        if (hooks.SpeedCaps is null) context.Log("this Meitou build has no CharacterCold.SpeedCaps: leaders keep their own pace");

        context.AddSystem("close-ranks", _ => new CloseRanksSystem(settings, hooks), SystemAnchor.End);
    }
}
