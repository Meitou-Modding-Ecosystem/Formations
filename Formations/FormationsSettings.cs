using Meitou.Modding;

namespace Formations;

/// <summary>
/// The mod's settings: only the hidden version of its What's new window (GutenStructure docs/whats-new.md), so the mod shows no settings.
/// </summary>
public sealed class FormationsSettings
{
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
