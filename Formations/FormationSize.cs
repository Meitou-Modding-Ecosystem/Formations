namespace Formations;

/// <summary>
/// How big a character is in a formation (docs/formations.md "Sizes"): its body radius is its race's <c>pathfind footprint radius</c> (the
/// radius the game's own paths and bodies keep apart by) times the size its body is drawn at (an animal's age scale), as the game's
/// <c>getRadius</c> takes it. Its place is twice that wide and its marker that many times a person's.
/// </summary>
public static class FormationSize
{
    /// <summary>
    /// The RACE field holding the footprint radius.
    /// </summary>
    public const string FootprintKey = "pathfind footprint radius";

    /// <summary>
    /// The smallest and largest marker scales, so a tiny animal's marker stays visible and a broken record does not cover the screen.
    /// </summary>
    public const float MinScale = 0.5f, MaxScale = 16;

    /// <summary>
    /// The body radius of a character whose race has <paramref name="footprint"/> (null: none, a person's) and whose body is drawn at
    /// <paramref name="scale"/>.
    /// </summary>
    public static float Radius(float? footprint, float scale)
    {
        float r = footprint is { } f && float.IsFinite(f) && f > 0 ? f : FormationDrag.PersonRadius;
        float k = float.IsFinite(scale) && scale > 0 ? scale : 1;
        return r * k;
    }

    /// <summary>
    /// A marker's scale for a body of <paramref name="radius"/>: 1 for a person, within <see cref="MinScale"/> and <see cref="MaxScale"/>.
    /// </summary>
    public static float Scale(float radius) => Math.Clamp(radius / FormationDrag.PersonRadius, MinScale, MaxScale);
}
