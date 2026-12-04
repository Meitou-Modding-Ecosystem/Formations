using System.Numerics;
using Meitou.Simulation;

namespace Formations;

/// <summary>
/// What a frame of a right drag asks for (<see cref="FormationDrag.Update"/>).
/// </summary>
public enum FormationStepKind
{
    /// <summary>
    /// Nothing: no drag, or one not yet past the threshold.
    /// </summary>
    None,
    /// <summary>
    /// Show where each character will stand (<see cref="FormationStep.Places"/>).
    /// </summary>
    Preview,
    /// <summary>
    /// A plain right click: the game's move of the selection to <see cref="FormationStep.Target"/>.
    /// </summary>
    Move,
    /// <summary>
    /// The drag ended: each character walks to its place.
    /// </summary>
    Formation,
}

/// <summary>
/// One frame's answer of <see cref="FormationDrag.Update"/>: what to do, the press point (a move's target, a formation's centre), each character's
/// place, whether Shift queued the order and the unit direction (X, Z) the formation's front faces (<see cref="FormationDrag.FacingOf"/>), away from the ranks behind it (zero for a
/// plain move).
/// </summary>
public sealed record FormationStep(FormationStepKind Kind, Vector3 Target, IReadOnlyList<(CharacterId Who, Vector3 Place)> Places, bool Queued,
    Vector2 Facing = default)
{
    /// <summary>
    /// Nothing this frame.
    /// </summary>
    public static FormationStep None { get; } = new(FormationStepKind.None, default, [], false);
}

/// <summary>
/// A right press on the ground with a group selected, followed to its release (docs/formations.md "Dragging"): released within
/// <see cref="DragPixels"/> of the press it is the game's plain move; dragged further, the line from the press to the pointer is the formation's
/// front (<see cref="FormationLayout"/>), previewed while held and ordered on the release. Host thread; the inputs are given, so it is pure.
/// </summary>
public sealed class FormationDrag
{
    /// <summary>
    /// How far (screen pixels) the pointer moves from the press before a click becomes a drag.
    /// </summary>
    public const float DragPixels = 12;
    /// <summary>
    /// The fewest selected characters a drag lays out; with fewer the press stays the game's.
    /// </summary>
    public const int MinCharacters = 2;
    /// <summary>
    /// How far (world units) along the line's normal the facing test projects a point to see which way the normal runs on screen.
    /// </summary>
    const float NormalProbe = 10;

    /// <summary>
    /// Whether a press is being followed.
    /// </summary>
    bool _pressed;
    /// <summary>
    /// The press's pixel.
    /// </summary>
    Vector2 _pressPixel;
    /// <summary>
    /// The pointer's pixel when <see cref="_to"/> was last read: with the press pixel, the drag's way across the screen.
    /// </summary>
    Vector2 _toPixel;
    /// <summary>
    /// This frame's pixel of a world point (<see cref="Update"/>'s).
    /// </summary>
    Func<Vector3, Vector2?> _project = _ => null;
    /// <summary>
    /// The ground under the press, once read.
    /// </summary>
    Vector3? _from;
    /// <summary>
    /// The ground under the pointer last seen, the line's end.
    /// </summary>
    Vector3? _to;
    /// <summary>
    /// Whether Shift was held at the press.
    /// </summary>
    bool _queued;
    /// <summary>
    /// Whether the pointer has gone past <see cref="DragPixels"/>.
    /// </summary>
    bool _dragging;
    /// <summary>
    /// The characters selected at the press.
    /// </summary>
    CharacterId[] _who = [];

    /// <summary>
    /// Whether a press is being followed.
    /// </summary>
    public bool Active => _pressed;

    /// <summary>
    /// A right press on the ground at <paramref name="pixel"/>: true when the drag takes it (at least <see cref="MinCharacters"/> selected).
    /// </summary>
    public bool Press(Vector2 pixel, bool queued, IReadOnlyList<CharacterId> selected)
    {
        if (selected.Count < MinCharacters) return false;

        (_pressed, _pressPixel, _from, _to, _queued, _dragging, _who) = (true, pixel, null, null, queued, false, [.. selected]);
        return true;
    }

    /// <summary>
    /// A frame: <paramref name="held"/> whether the right button is still down, <paramref name="pointer"/> its pixel, <paramref name="ground"/>
    /// the ground point under a pixel, <paramref name="positionOf"/> where a character stands now (null: not shown) and <paramref name="project"/>
    /// a world point's pixel (null: off screen), which turns the drag's way across the screen into the formation's facing (<see cref="FacingOf"/>).
    /// </summary>
    public FormationStep Update(bool held, Vector2 pointer, Func<Vector2, Vector3?> ground, Func<CharacterId, Vector3?> positionOf,
        Func<Vector3, Vector2?> project)
    {
        _project = project;
        if (!_pressed) return FormationStep.None;

        _from ??= ground(_pressPixel);
        if (_from is not { } from)
        {
            if (!held) _pressed = false;
            return FormationStep.None;
        }

        _dragging |= Vector2.Distance(pointer, _pressPixel) >= DragPixels;
        if (_dragging && ground(pointer) is { } under) (_to, _toPixel) = (under, pointer);
        if (held) return _dragging && _to is { } end ? Lay(FormationStepKind.Preview, from, end, positionOf) : FormationStep.None;

        _pressed = false;
        return _dragging && _to is { } last
            ? Lay(FormationStepKind.Formation, from, last, positionOf)
            : new FormationStep(FormationStepKind.Move, from, [], _queued);
    }

    /// <summary>
    /// Forgets the press (a new world, the mod's frame stopping).
    /// </summary>
    public void Cancel() => _pressed = false;

    /// <summary>
    /// The places of the line from <paramref name="from"/> to <paramref name="to"/>: each character's ground place, its height between the ends',
    /// the ranks behind the front on the side away from its facing.
    /// </summary>
    FormationStep Lay(FormationStepKind kind, Vector3 from, Vector3 to, Func<CharacterId, Vector3?> positionOf)
    {
        var flat = _who.Select(id => Flat(positionOf(id) ?? from)).ToArray();
        var facing = FacingOf(from, to, _toPixel - _pressPixel, _project);
        var layout = FormationLayout.Of(Flat(from), Flat(to), _who.Length, Flat(from + to) / 2 - facing);
        var slots = layout.Assign(flat);

        var places = new (CharacterId, Vector3)[_who.Length];
        for (int i = 0; i < _who.Length; i++) places[i] = (_who[i], Lift(layout.Places[slots[i]], from, to));

        return new FormationStep(kind, (from + to) / 2, places, _queued, -layout.Back);
    }

    /// <summary>
    /// The way (X, Z) a front dragged from <paramref name="from"/> to <paramref name="to"/> faces, by the drag's way across the screen
    /// (<paramref name="drag"/>, pixels): dragged left to right it faces away from the camera, right to left toward it, whatever side the squad is
    /// on. It is the line's normal lying a quarter turn from the drag toward the top of the screen for a rightward drag (screen Y down: the
    /// cross product of the drag and the normal's pixels is negative); <paramref name="project"/> shows which normal that is. Off screen, the normal a right-handed world (the game's, Y up) puts there.
    /// </summary>
    public static Vector2 FacingOf(Vector3 from, Vector3 to, Vector2 drag, Func<Vector3, Vector2?> project)
    {
        var axis = Flat(to) - Flat(from);
        if (axis.LengthSquared() < 1e-6f) return -Vector2.UnitY;

        var normal = Vector2.Normalize(new Vector2(-axis.Y, axis.X));
        var middle = (from + to) / 2;
        if (project(middle) is not { } a || project(middle + new Vector3(normal.X, 0, normal.Y) * NormalProbe) is not { } b) return -normal;

        var onScreen = b - a;
        float turn = drag.X * onScreen.Y - drag.Y * onScreen.X;
        return turn < 0 ? normal : -normal;
    }

    /// <summary>
    /// A ground point's place on the plane (X, Z).
    /// </summary>
    static Vector2 Flat(Vector3 p) => new(p.X, p.Z);

    /// <summary>
    /// A plane place at the height of the line from <paramref name="from"/> to <paramref name="to"/> where it is nearest (the order's height is
    /// taken from the ground; this is the preview's).
    /// </summary>
    static Vector3 Lift(Vector2 place, Vector3 from, Vector3 to)
    {
        var axis = Flat(to) - Flat(from);
        float share = axis.LengthSquared() > 1e-6f ? Math.Clamp(Vector2.Dot(place - Flat(from), axis) / axis.LengthSquared(), 0, 1) : 0;
        return new Vector3(place.X, from.Y + (to.Y - from.Y) * share, place.Y);
    }
}
