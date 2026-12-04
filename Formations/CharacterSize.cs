using Meitou.Simulation;

namespace Formations;

/// <summary>
/// How much room a character's body takes in a formation: its race's <c>pathfind footprint radius</c> (what the engine's paths and bodies keep
/// clear, a Greenlander's 4) times the size it is drawn at (an animal grows with age), as the engine's own body radius is.
/// </summary>
public static class CharacterSize
{
    /// <summary>
    /// The RACE field holding the body's radius.
    /// </summary>
    public const string FootprintField = "pathfind footprint radius";

    /// <summary>
    /// The body radius of a shown character; a person's (<see cref="FormationLayout.HumanRadius"/>) when its race is not known.
    /// </summary>
    public static float RadiusOf(CharacterSnapshot? character)
    {
        if (character is null) return FormationLayout.HumanRadius;

        float footprint = character.Appearance?.Race.GetFloat(FootprintField) ?? 0;
        return Radius(footprint, character.Scale);
    }

    /// <summary>
    /// A body radius from a race's footprint (0 or less: not known, a person's) and the size the body is drawn at.
    /// </summary>
    public static float Radius(float footprint, float scale)
    {
        float radius = footprint > 0 ? footprint : FormationLayout.HumanRadius;
        return radius * (scale > 0 ? scale : 1);
    }
}
