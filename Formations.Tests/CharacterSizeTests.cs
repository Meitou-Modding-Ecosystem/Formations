namespace Formations.Tests;

/// <summary>
/// A character's room in the formation (docs/formations.md "Sizes"): its race's footprint radius times the size it is drawn at.
/// </summary>
public sealed class CharacterSizeTests
{
    [Theory]
    [InlineData(4f, 1f, 4f)]
    [InlineData(12f, 1f, 12f)]
    [InlineData(12f, 0.5f, 6f)]
    public void The_radius_is_the_races_footprint_times_the_drawn_size(float footprint, float scale, float radius)
    {
        Assert.Equal(radius, CharacterSize.Radius(footprint, scale), 4);
    }

    [Fact]
    public void An_unknown_race_or_size_takes_a_persons_room()
    {
        Assert.Equal(FormationLayout.HumanRadius, CharacterSize.Radius(0, 1));
        Assert.Equal(FormationLayout.HumanRadius, CharacterSize.Radius(0, 0));
        Assert.Equal(FormationLayout.HumanRadius, CharacterSize.RadiusOf(null));
    }
}
