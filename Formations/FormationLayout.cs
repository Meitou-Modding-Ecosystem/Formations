using System.Numerics;

namespace Formations;

/// <summary>
/// One character a formation places (<see cref="FormationLayout.Of"/>): where it stands now (X, Z) and how wide a place it takes along a rank and
/// across ranks (world units; at least <see cref="FormationLayout.MinSpacing"/>, a big creature's wider).
/// </summary>
public readonly record struct FormationMember(Vector2 Position, float Width);

/// <summary>
/// Where each character of a dragged formation stands (docs/formations.md "Layout"): the drag is the front line, its length shared out between the
/// characters by the width each takes (<see cref="FormationMember.Width"/>: a person's <see cref="MinSpacing"/>, a bull's or a crab's its body's).
/// A line too short for all of them takes as many as fit and puts the rest in ranks behind it, on the side of the given rear; past
/// <see cref="MaxSpacing"/> - <see cref="MinSpacing"/> of space between two neighbours the line is shortened about its middle. The characters
/// nearest the front fill the front rank and each rank keeps their order along the front, so paths do not cross. Pure maths on the ground plane
/// (X, Z).
/// </summary>
public sealed class FormationLayout
{
    /// <summary>
    /// The width of a person's place, and the least any character takes (world units): two people stand at least this far apart.
    /// </summary>
    public const float MinSpacing = 8;
    /// <summary>
    /// The widest centre-to-centre gap between two people of a rank (wider characters add their extra width).
    /// </summary>
    public const float MaxSpacing = 40;
    /// <summary>
    /// The widest centre-to-centre gap between two ranks of people: past it the ranks no longer read as one formation.
    /// </summary>
    public const float MaxRankGap = 2 * MinSpacing;

    /// <summary>
    /// Each character's place, in the order of the members given.
    /// </summary>
    public IReadOnlyList<Vector2> Places { get; }
    /// <summary>
    /// How many characters each rank holds, front first.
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
    /// The centre-to-centre gap between two people side by side in a rank: <see cref="MinSpacing"/> plus the free space each gap gets.
    /// </summary>
    public float Spacing { get; }

    /// <summary>
    /// A layout of its parts.
    /// </summary>
    FormationLayout(Vector2[] places, int[] ranks, Vector2 along, Vector2 back, float spacing) =>
        (Places, Ranks, Along, Back, Spacing) = (places, ranks, along, back, spacing);

    /// <summary>
    /// The layout of <paramref name="members"/> on the line dragged from <paramref name="from"/> to <paramref name="to"/>, the ranks behind it toward
    /// <paramref name="rear"/>.
    /// </summary>
    public static FormationLayout Of(Vector2 from, Vector2 to, Vector2 rear, IReadOnlyList<FormationMember> members)
    {
        if (members.Count == 0) throw new ArgumentException("A formation needs a member.", nameof(members));

        var (along, length) = Direction(from, to);
        var back = BackOf(along, (from + to) / 2, rear);
        var ranks = Fill(members, back, along, length);
        float free = Free(members, ranks[0], length);
        var places = Place(members, ranks, (from + to) / 2, along, back, free);

        return new FormationLayout(places, [.. ranks.Select(r => r.Length)], along, back, MinSpacing + free);
    }

    /// <summary>
    /// The layout of <paramref name="count"/> people standing together at <paramref name="rear"/> (the tests' and a plain line's).
    /// </summary>
    public static FormationLayout Of(Vector2 from, Vector2 to, int count, Vector2 rear) =>
        Of(from, to, rear, [.. Enumerable.Repeat(new FormationMember(rear, MinSpacing), count)]);

    /// <summary>
    /// The ranks, front first, each the members' indices in order along the front: the members nearest the front first, as many to a rank as the
    /// line holds (the span between its end characters' centres with no free space within <paramref name="length"/>), at least one.
    /// </summary>
    static int[][] Fill(IReadOnlyList<FormationMember> members, Vector2 back, Vector2 along, float length)
    {
        var byDepth = Enumerable.Range(0, members.Count)
            .OrderBy(i => Vector2.Dot(members[i].Position, back))
            .ThenBy(i => i);
        var ranks = new List<List<int>>();
        var rank = new List<int>();
        foreach (int i in byDepth)
        {
            if (rank.Count > 0 && Least(members, AlongFront(members, [.. rank, i], along)) > length + 1e-3f)
            {
                ranks.Add(rank);
                rank = [];
            }
            rank.Add(i);
        }
        ranks.Add(rank);

        return [.. ranks.Select(r => AlongFront(members, r, along))];
    }

    /// <summary>
    /// A rank's members in order along the front (where they stand now), so their paths do not cross.
    /// </summary>
    static int[] AlongFront(IReadOnlyList<FormationMember> members, IEnumerable<int> rank, Vector2 along) =>
        [.. rank.OrderBy(i => Vector2.Dot(members[i].Position, along)).ThenBy(i => i)];

    /// <summary>
    /// The free space each gap of the front rank gets: the line's length beyond the centres' least span, shared between its gaps, at most
    /// <see cref="MaxSpacing"/> - <see cref="MinSpacing"/>; 0 for a single character.
    /// </summary>
    static float Free(IReadOnlyList<FormationMember> members, int[] front, float length)
    {
        if (front.Length < 2) return 0;
        return Math.Clamp((length - Least(members, front)) / (front.Length - 1), 0, MaxSpacing - MinSpacing);
    }

    /// <summary>
    /// The span between a rank's end centres with no free space: half of each pair of neighbours' widths.
    /// </summary>
    static float Least(IReadOnlyList<FormationMember> members, int[] rank)
    {
        float span = 0;
        for (int k = 1; k < rank.Length; k++) span += (Width(members[rank[k - 1]]) + Width(members[rank[k]])) / 2;
        return span;
    }

    /// <summary>
    /// Each member's place: its rank centred on <paramref name="centre"/> along the front, neighbours half their widths plus
    /// <paramref name="free"/> apart; each rank behind the last by half their widest members plus the free space up to
    /// <see cref="MaxRankGap"/> - <see cref="MinSpacing"/>.
    /// </summary>
    static Vector2[] Place(IReadOnlyList<FormationMember> members, int[][] ranks, Vector2 centre, Vector2 along, Vector2 back, float free)
    {
        var places = new Vector2[members.Count];
        float depth = 0;
        float rankFree = MathF.Min(free, MaxRankGap - MinSpacing);
        for (int r = 0; r < ranks.Length; r++)
        {
            if (r > 0) depth += (Widest(members, ranks[r - 1]) + Widest(members, ranks[r])) / 2 + rankFree;

            var rank = ranks[r];
            float x = -(Least(members, rank) + free * (rank.Length - 1)) / 2;
            for (int k = 0; k < rank.Length; k++)
            {
                if (k > 0) x += (Width(members[rank[k - 1]]) + Width(members[rank[k]])) / 2 + free;
                places[rank[k]] = centre + along * x + back * depth;
            }
        }

        return places;
    }

    /// <summary>
    /// The widest member of a rank.
    /// </summary>
    static float Widest(IReadOnlyList<FormationMember> members, int[] rank) => rank.Max(i => Width(members[i]));

    /// <summary>
    /// A member's width, at least <see cref="MinSpacing"/>.
    /// </summary>
    static float Width(FormationMember member) => MathF.Max(MinSpacing, member.Width);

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
}
