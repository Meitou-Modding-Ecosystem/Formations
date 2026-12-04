namespace Formations.Tests;

/// <summary>
/// A character's size in the formation (docs/formations.md "Sizes"): its race's footprint at its body's scale, and its marker's scale from that.
/// </summary>
public sealed class FormationSizeTests
{
    [Fact]
    public void The_radius_is_the_race_footprint_at_the_body_scale()
    {
        Assert.Equal(30, FormationSize.Radius(20, 1.5f), 3);
    }

    [Fact]
    public void A_race_without_a_footprint_counts_as_a_person()
    {
        Assert.Equal(FormationDrag.PersonRadius, FormationSize.Radius(null, 1), 3);
        Assert.Equal(FormationDrag.PersonRadius, FormationSize.Radius(float.NaN, float.NaN), 3);
    }

    [Fact]
    public void A_person_marker_is_unscaled_and_a_big_creature_marker_grows_with_its_body()
    {
        Assert.Equal(1, FormationSize.Scale(FormationDrag.PersonRadius), 3);
        Assert.Equal(5, FormationSize.Scale(5 * FormationDrag.PersonRadius), 3);
        Assert.Equal(FormationSize.MaxScale, FormationSize.Scale(1e6f), 3);
    }
}
