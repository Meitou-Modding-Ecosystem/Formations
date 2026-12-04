using Meitou.Data.Fcs;

namespace Formations.Tests;

/// <summary>
/// The shipped data mod (Formations/Formations.mod): no records, and a description that tells the player how to drag a formation, which the
/// game's Mods page shows for the selected mod.
/// </summary>
public sealed class DataModTests
{
    /// <summary>
    /// The data mod as the build copies it beside the tests.
    /// </summary>
    static FcsFile Read() => FcsReader.ReadFile(Path.Combine(AppContext.BaseDirectory, "Formations.mod"));

    [Fact]
    public void The_data_mod_has_no_records()
    {
        Assert.Empty(Read().Records);
    }

    [Fact]
    public void The_description_says_how_to_drag_a_formation()
    {
        var description = Read().Description;

        Assert.Contains("hold the right mouse button", description);
        Assert.Contains("Shift", description);
    }
}
