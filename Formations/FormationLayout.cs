using System.Numerics;

namespace Formations;

/// <summary>
/// Where each character of a dragged formation stands (docs/formations.md "Layout"): the drag is the front line, its length shared out between the
/// characters. A line too short for all of them at <see cref="MinSpacing"/> takes as many as fit and puts the rest in ranks behind it, on the side
/// of the given rear (away from the way the front faces); a line longer than <see cref="MaxSpacing"/> per gap is shortened about its middle. Pure maths on the ground plane (X, Z).
/// </summary>
public sealed class FormationLayout
{
    /// <summary>
    /// The closest two characters stand, side by side or rank behind rank (world units).
    /// </summary>
    public const float MinSpacing = 8;
    /// <summary>
    /// The widest gap between two characters of a rank.
    /// </summary>
    public const float MaxSpacing = 40;
    /// <summary>
    /// The widest gap between two ranks: past it the ranks no longer read as one formation.
    /// </summary>
    public const float MaxRankGap = 2 * MinSpacing;

    /// <summary>
    /// The places, front rank first, each rank from the drag's start to its end.
    /// </summary>
    public IReadOnlyList<Vector2> Places { get; }
    /// <summary>
    /// How many places each rank holds, front first.
    /// </summary>
    public IReadOnlyList<int> Ranks { get; }
    /// <summary>
    /// The unit direction along the front, from the drag's start to its end.
    /// </summary>
    public Vector2 Along { get; }
    /// <summary>
    /// The unit direction from the front rank to the ranks behind it (the formation faces the other way).
    /// </summary>
    public Vector2 Back { get; }
    /// <summary>
    /// The gap between two characters of a rank.
    /// </summary>
    public float Spacing { get; }

    /// <summary>
    /// A layout of its parts.
    /// </summary>
    FormationLayout(Vector2[] places, int[] ranks, Vector2 along, Vector2 back, float spacing) =>
        (Places, Ranks, Along, Back, Spacing) = (places, ranks, along, back, spacing);

    /// <summary>
    /// The layout of <paramref name="count"/> characters on the line dragged from <paramref name="from"/> to <paramref name="to"/>, the ranks
    /// behind it toward <paramref name="rear"/> (where the squad stands now).
    /// </summary>
    public static FormationLayout Of(Vector2 from, Vector2 to, int count, Vector2 rear)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);

        var (along, length) = Direction(from, to);
        var back = BackOf(along, (from + to) / 2, rear);
        int columns = Columns(length, count);
        float spacing = columns > 1 ? Math.Clamp(length / (columns - 1), MinSpacing, MaxSpacing) : MinSpacing;
        float rankGap = Math.Clamp(spacing, MinSpacing, MaxRankGap);
        int[] ranks = RankSizes(count, columns);

        var places = new Vector2[count];
        var centre = (from + to) / 2;
        int next = 0;
        for (int r = 0; r < ranks.Length; r++)
        {
            var start = centre - along * ((ranks[r] - 1) * spacing / 2) + back * (r * rankGap);
            for (int i = 0; i < ranks[r]; i++) places[next++] = start + along * (i * spacing);
        }

        return new FormationLayout(places, ranks, along, back, spacing);
    }

    /// <summary>
    /// Which place each character takes so that no paths cross needlessly: the characters nearest the front fill the front rank, and within a
    /// rank they keep their order along the front. <paramref name="positions"/> are where they stand now; the answer is a place index per character.
    /// </summary>
    public int[] Assign(IReadOnlyList<Vector2> positions)
    {
        if (positions.Count != Places.Count) throw new ArgumentException("One position per place.", nameof(positions));

        var byDepth = Enumerable.Range(0, positions.Count)
            .OrderBy(i => Vector2.Dot(positions[i], Back))
            .ThenBy(i => i)
            .ToArray();
        var result = new int[positions.Count];
        int first = 0;
        foreach (int size in Ranks)
        {
            var rank = byDepth.Skip(first).Take(size)
                .OrderBy(i => Vector2.Dot(positions[i], Along))
                .ThenBy(i => i)
                .ToArray();
            for (int k = 0; k < rank.Length; k++) result[rank[k]] = first + k;
            first += size;
        }

        return result;
    }

    /// <summary>
    /// The unit direction from <paramref name="from"/> to <paramref name="to"/> and their distance; +X for two points that are the same.
    /// </summary>
    static (Vector2 Along, float Length) Direction(Vector2 from, Vector2 to)
    {
        var axis = to - from;
        float length = axis.Length();
        return length > 1e-3f ? (axis / length, length) : (Vector2.UnitX, 0);
    }

    /// <summary>
    /// The normal of <paramref name="along"/> pointing from <paramref name="centre"/> toward <paramref name="rear"/>'s side (the right-hand
    /// normal when the rear is on the line).
    /// </summary>
    static Vector2 BackOf(Vector2 along, Vector2 centre, Vector2 rear)
    {
        var normal = new Vector2(-along.Y, along.X);
        return Vector2.Dot(rear - centre, normal) < 0 ? -normal : normal;
    }

    /// <summary>
    /// How many characters stand in the front rank: as many as fit on a line of <paramref name="length"/> at the least spacing, at least one.
    /// </summary>
    static int Columns(float length, int count) => Math.Clamp((int)MathF.Floor(length / MinSpacing) + 1, 1, count);

    /// <summary>
    /// The ranks' sizes: full ranks of <paramref name="columns"/>, the last one holding the rest.
    /// </summary>
    static int[] RankSizes(int count, int columns)
    {
        int ranks = (count + columns - 1) / columns;
        var sizes = new int[ranks];
        for (int r = 0; r < ranks; r++) sizes[r] = Math.Min(columns, count - r * columns);
        return sizes;
    }
}
