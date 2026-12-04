using System.Numerics;
using Meitou.Modding;

namespace Formations;

/// <summary>
/// The markers in the world that show where each character will stand and the way it will face (docs/formations.md "Preview"): at each place the
/// green standing figure Build mode shows at a building's usage nodes (<see cref="FigureMesh"/>), turned toward the formation's front, drawn while
/// the drag is held and shrunk away over <see cref="FadeSeconds"/> once it is ordered. The frame callback sets the places and draws them each
/// frame (<see cref="ModMeshes"/>: a key not drawn in a frame is gone). Host thread.
/// </summary>
public sealed class FormationMarkers
{
    /// <summary>
    /// The usage node's standing figure (base data BUILDING_PART <c>nodemarker</c>), its feet at the origin and drawn unscaled, as Build mode
    /// draws it. A character at a usage node faces the node's yaw - 90°, so the figure faces its own -X.
    /// </summary>
    public const string FigureMesh = "nodemarker.mesh";
    /// <summary>
    /// The figures' colour: the green of Build mode's placeable ghost.
    /// </summary>
    public static readonly Vector3 Tint = new(0.35f, 1f, 0.45f);
    /// <summary>
    /// How long the figures take to shrink away after the order (real seconds).
    /// </summary>
    public const double FadeSeconds = 1;
    /// <summary>
    /// The key the figures are drawn under.
    /// </summary>
    const string Key = "markers";

    /// <summary>
    /// The places on the ground, front rank first (empty: nothing shown).
    /// </summary>
    Vector3[] _places = [];
    /// <summary>
    /// Each place's figure scale (1: a person's; <see cref="FormationSize.Scale"/>).
    /// </summary>
    float[] _scales = [];
    /// <summary>
    /// The unit direction (X, Z) the formation faces.
    /// </summary>
    Vector2 _facing;
    /// <summary>
    /// The markers' size, 1 while held, falling to 0 after the order.
    /// </summary>
    float _strength;
    /// <summary>
    /// Whether the markers are shrinking (the drag ended).
    /// </summary>
    bool _fading;

    /// <summary>
    /// Whether anything is shown.
    /// </summary>
    public bool Shown => _places.Length > 0;

    /// <summary>
    /// Shows a marker at each of <paramref name="places"/> (on the ground) facing <paramref name="facing"/>, each at its scale in
    /// <paramref name="scales"/> (null: a person's), at full strength (the drag is held).
    /// </summary>
    public void Show(IReadOnlyList<Vector3> places, Vector2 facing, IReadOnlyList<float>? scales = null) =>
        (_places, _scales, _facing, _strength, _fading) = ([.. places], [.. scales ?? places.Select(_ => 1f)], facing, 1, false);

    /// <summary>
    /// Starts the shrink (the formation was ordered).
    /// </summary>
    public void Fade() => _fading = true;

    /// <summary>
    /// Hides the markers at once (a plain click, a cancelled drag).
    /// </summary>
    public void Clear() => (_places, _strength) = ([], 0);

    /// <summary>
    /// A frame of <paramref name="seconds"/>: shrinks the markers while fading.
    /// </summary>
    public void Advance(double seconds)
    {
        if (!_fading) return;

        _strength = MathF.Max(0, _strength - (float)(seconds / FadeSeconds));
        if (_strength <= 0) Clear();
    }

    /// <summary>
    /// Draws this frame's markers (nothing drawn: they are gone).
    /// </summary>
    public void Draw(ModMeshes meshes)
    {
        if (!Shown) return;
        meshes.Draw(Key, Meshes(_places, _facing, _strength, _scales), Tint);
    }

    /// <summary>
    /// The figure of every place in <paramref name="places"/>, facing <paramref name="facing"/>, at <paramref name="size"/> of full times its scale
    /// in <paramref name="scales"/> (null: 1 each), so a bull's or a crab's figure is its body's size.
    /// </summary>
    public static IReadOnlyList<ModMesh> Meshes(IReadOnlyList<Vector3> places, Vector2 facing, float size, IReadOnlyList<float>? scales = null)
    {
        var turn = Turn(facing);
        var list = new ModMesh[places.Count];
        for (int i = 0; i < places.Count; i++)
        {
            float scale = size * (scales is not null && i < scales.Count ? scales[i] : 1);
            list[i] = new ModMesh(FigureMesh, Matrix4x4.CreateScale(scale) * turn * Matrix4x4.CreateTranslation(places[i]));
        }

        return list;
    }

    /// <summary>
    /// The turn about Y that takes the figure's front (-X) onto <paramref name="facing"/> (X, Z); none for a zero direction.
    /// </summary>
    public static Matrix4x4 Turn(Vector2 facing) =>
        facing.LengthSquared() > 1e-8f ? Matrix4x4.CreateRotationY(MathF.Atan2(facing.Y, -facing.X)) : Matrix4x4.Identity;
}
