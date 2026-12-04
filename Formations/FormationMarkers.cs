using System.Numerics;
using Meitou.Modding;

namespace Formations;

/// <summary>
/// The markers in the world that show where each character will stand and the way the formation faces (docs/formations.md "Preview"): at each
/// place the game's movement marker (<see cref="PinMesh"/>, smaller) and an arrow lying on the ground from the place toward the front
/// (<see cref="ArrowMesh"/>), drawn while the drag is held and shrunk away over <see cref="FadeSeconds"/> once it is ordered. The frame callback
/// sets the places and draws them each frame (<see cref="ModMeshes"/>: a key not drawn in a frame is gone). Host thread.
/// </summary>
public sealed class FormationMarkers
{
    /// <summary>
    /// The game's movement marker (a pin 0.58 wide and 1.56 tall, its foot at the origin), which the game scales 8.
    /// </summary>
    public const string PinMesh = "position.mesh";
    /// <summary>
    /// The game's stealth arrow (10 long, its tail at the origin and its tip along -X, 2.4 thick).
    /// </summary>
    public const string ArrowMesh = "arrow.mesh";
    /// <summary>
    /// The pin's scale: about 4.7 tall, a third of the game's marker, so a rank at the least spacing (8) stays readable.
    /// </summary>
    public const float PinScale = 3;
    /// <summary>
    /// The arrow's scale along its length (5 long) and across it (flattened to lie on the ground).
    /// </summary>
    public const float ArrowLength = 0.5f, ArrowWidth = 0.4f, ArrowHeight = 0.15f;
    /// <summary>
    /// How far over the ground the arrow lies, so the ground does not cut it.
    /// </summary>
    public const float ArrowLift = 0.4f;
    /// <summary>
    /// The markers' colour (the game's marker blended toward it).
    /// </summary>
    public static readonly Vector3 Tint = new(1f, 0.82f, 0.3f);
    /// <summary>
    /// How long the markers take to shrink away after the order (real seconds).
    /// </summary>
    public const double FadeSeconds = 1;
    /// <summary>
    /// The key the markers are drawn under.
    /// </summary>
    const string Key = "markers";

    /// <summary>
    /// The places on the ground, front rank first (empty: nothing shown).
    /// </summary>
    Vector3[] _places = [];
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
    /// Shows a marker at each of <paramref name="places"/> (on the ground) facing <paramref name="facing"/>, at full size (the drag is held).
    /// </summary>
    public void Show(IReadOnlyList<Vector3> places, Vector2 facing) => (_places, _facing, _strength, _fading) = ([.. places], facing, 1, false);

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
        meshes.Draw(Key, Meshes(_places, _facing, _strength), Tint);
    }

    /// <summary>
    /// The pin and the arrow of every place in <paramref name="places"/>, facing <paramref name="facing"/>, at <paramref name="size"/> of full.
    /// </summary>
    public static IReadOnlyList<ModMesh> Meshes(IReadOnlyList<Vector3> places, Vector2 facing, float size)
    {
        var turn = Turn(facing);
        var pin = Matrix4x4.CreateScale(PinScale * size);
        var arrow = Matrix4x4.CreateScale(ArrowLength * size, ArrowHeight * size, ArrowWidth * size) * turn;
        var list = new ModMesh[places.Count * 2];
        for (int i = 0; i < places.Count; i++)
        {
            list[2 * i] = new ModMesh(PinMesh, pin * Matrix4x4.CreateTranslation(places[i]));
            list[2 * i + 1] = new ModMesh(ArrowMesh, arrow * Matrix4x4.CreateTranslation(places[i] + new Vector3(0, ArrowLift, 0)));
        }

        return list;
    }

    /// <summary>
    /// The turn about Y that takes the arrow's tip (-X) onto <paramref name="facing"/> (X, Z); none for a zero direction.
    /// </summary>
    public static Matrix4x4 Turn(Vector2 facing) =>
        facing.LengthSquared() > 1e-8f ? Matrix4x4.CreateRotationY(MathF.Atan2(facing.Y, -facing.X)) : Matrix4x4.Identity;
}
