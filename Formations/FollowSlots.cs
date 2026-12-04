using System.Numerics;

namespace Formations;

/// <summary>
/// Where a squad's followers keep station around its leader in the squad's shape (docs/formations.md "Following"), in the engine's formation slot
/// frame: X behind the leader, Y across, the leader at the origin. The shape is laid compactly (bodies <see cref="Gap"/> apart) with the leader
/// at the front's middle, so the squad marches in the shape it forms on a drag.
/// </summary>
public static class FollowSlots
{
    /// <summary>
    /// The gap kept between two bodies on the march.
    /// </summary>
    public const float Gap = 4;

    /// <summary>
    /// The slot of each member of <paramref name="radii"/> (squad order), <paramref name="head"/> being the leader's index, for
    /// <paramref name="shape"/>.
    /// </summary>
    public static Vector2[] Of(FormationShape shape, IReadOnlyList<float> radii, int head)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(head);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(head, radii.Count);
        if (radii.Count == 1) return [Vector2.Zero];

        // The frame is (behind, across): the drag runs across, the ranks fall behind (+X).
        float half = Length(shape, radii) / 2;
        var layout = FormationShapes.Arrange(shape, new(0, -half), new(0, half), Standing(radii.Count, head), radii, new(100, 0));
        var origin = layout.Places[head];
        return [.. layout.Places.Select(p => p - origin)];
    }

    /// <summary>
    /// The room between the leader walking out in front and the nearest body of the formation behind it (<see cref="Behind"/>).
    /// </summary>
    public const float LeadGap = 12;

    /// <summary>
    /// The slots with the leader (<paramref name="head"/>) walking alone in front: the others in <paramref name="shape"/> behind it, centred on
    /// its track, their nearest body <see cref="LeadGap"/> behind the leader's (a circle's ring wholly behind it). The leader's slot is the origin.
    /// </summary>
    public static Vector2[] Behind(FormationShape shape, IReadOnlyList<float> radii, int head)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(head);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(head, radii.Count);
        var result = new Vector2[radii.Count];
        if (radii.Count == 1) return result;

        int[] others = [.. Enumerable.Range(0, radii.Count).Where(i => i != head)];
        float[] theirs = [.. others.Select(i => radii[i])];
        var placed = theirs.Length == 1 ? [Vector2.Zero] : Of(shape, theirs, 0);

        float front = placed.Select((p, k) => p.X - theirs[k]).Min();
        float left = placed.Select((p, k) => p.Y - theirs[k]).Min(), right = placed.Select((p, k) => p.Y + theirs[k]).Max();
        var shift = new Vector2(radii[head] + LeadGap - front, -(left + right) / 2);
        for (int k = 0; k < others.Length; k++) result[others[k]] = placed[k] + shift;
        return result;
    }

    /// <summary>
    /// The drag's length that lays <paramref name="shape"/> compactly: the bodies of its front side by side, <see cref="Gap"/> apart.
    /// </summary>
    public static float Length(FormationShape shape, IReadOnlyList<float> radii)
    {
        int n = radii.Count;
        float pitch = 2 * radii.Average() + Gap;
        return shape switch
        {
            FormationShape.Box => (MathF.Ceiling(MathF.Sqrt(n)) - 1) * pitch,
            FormationShape.Circle => n * pitch / MathF.PI,
            FormationShape.Wedge => MathF.Sqrt(2) * MathF.Ceiling((n - 1) / 2f) * pitch,
            FormationShape.Column => pitch,
            _ => (n - 1) * pitch,
        };
    }

    /// <summary>
    /// Where the members are taken to stand for the places' assignment: the leader in front at the middle, the rest in a row behind it in squad
    /// order, so the leader takes the front's middle and the others keep their order across.
    /// </summary>
    static Vector2[] Standing(int count, int head)
    {
        var standing = new Vector2[count];
        int k = 0;
        for (int i = 0; i < count; i++)
        {
            if (i == head) continue;
            standing[i] = new Vector2(0, k++ - (count - 2) / 2f);
        }

        standing[head] = new Vector2(-1, 0);
        return standing;
    }
}
