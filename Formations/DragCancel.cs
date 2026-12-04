using Meitou.Game.Ui;

namespace Formations;

/// <summary>
/// The left click that cancels a right drag (docs/formations.md "Cancelling a drag"): while a drag is held, an invisible node covers the screen
/// over the windows, so the left press is the mod's and not the game's (the selection stays as it was) and drops the drag: no order is given and
/// no spacing kept, so the squads go on as they were.
/// </summary>
public sealed class DragCancel(Func<bool> dragging, Action cancel) : IUiExtension
{
    /// <summary>
    /// The covering node's id.
    /// </summary>
    public const string Cover = "formation-drag-cancel";

    /// <summary>
    /// The registered action's name (set in <see cref="Register"/>; a plain one before, as in the tests).
    /// </summary>
    string _cancel = "cancel-drag";

    public string Id => FormationsMod.Id;

    public void Register(UiRegistration registration)
    {
        _cancel = registration.RegisterAction("cancel-drag", _ => cancel());
        registration.Contribute(UiSlots.Overlay, _ => Node());
    }

    /// <summary>
    /// The overlay now: the covering node while a drag is held, else an empty one the pointer passes through.
    /// </summary>
    public UiNode Node() => dragging()
        ? new UiNode(Cover) { Placement = UiPlacement.Fill, Action = _cancel, Layer = UiOverlayLayer.Popup }
        : new UiNode(Cover + "-off") { Placement = UiPlacement.Fill, Pickable = false };
}
