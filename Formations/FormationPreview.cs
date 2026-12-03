using System.Numerics;
using Meitou.Game.Ui;

namespace Formations;

/// <summary>
/// The dots that show where each character will stand (docs/formations.md "Preview"): drawn under the HUD at the places' screen pixels while the
/// drag is held, then faded out over <see cref="FadeSeconds"/> once it is ordered. The frame callback sets the pixels; the overlay draws them.
/// Host thread.
/// </summary>
public sealed class FormationPreview : IUiExtension
{
    /// <summary>
    /// A dot's side (screen pixels at UI scale 1).
    /// </summary>
    public const float DotSize = 9;
    /// <summary>
    /// How long the dots take to fade after the order (real seconds).
    /// </summary>
    public const double FadeSeconds = 1;

    /// <summary>
    /// The places' screen pixels, front rank first (empty: nothing shown).
    /// </summary>
    Vector2[] _dots = [];
    /// <summary>
    /// The dots' strength, 1 while held, falling to 0 after the order.
    /// </summary>
    float _strength;
    /// <summary>
    /// Whether the dots are fading (the drag ended).
    /// </summary>
    bool _fading;
    /// <summary>
    /// The screen's width in pixels as the frame last saw it, against which the overlay's width scales the pixels.
    /// </summary>
    float _screenWidth = 1;
    /// <summary>
    /// The overlay root's key.
    /// </summary>
    string _root = "";
    /// <summary>
    /// The dots' style key.
    /// </summary>
    string _dotStyle = "";

    public string Id => FormationsMod.Id;

    public void Register(UiRegistration registration)
    {
        _root = registration.Key("preview");
        _dotStyle = registration.RegisterStyle("dot", new UiStyle { Background = new Vector4(0.95f, 0.85f, 0.35f, 0.9f) });
        registration.Contribute(UiSlots.Overlay, Build);
    }

    /// <summary>
    /// Shows the dots at <paramref name="pixels"/> at full strength (the drag is held); <paramref name="screenWidth"/> is the frame's.
    /// </summary>
    public void Show(IReadOnlyList<Vector2> pixels, float screenWidth)
    {
        (_dots, _strength, _fading, _screenWidth) = ([.. pixels], 1, false, MathF.Max(1, screenWidth));
    }

    /// <summary>
    /// Starts the fade (the formation was ordered).
    /// </summary>
    public void Fade() => _fading = true;

    /// <summary>
    /// Hides the dots at once (a plain click, a cancelled drag).
    /// </summary>
    public void Clear() => (_dots, _strength) = ([], 0);

    /// <summary>
    /// A frame of <paramref name="seconds"/>: lowers the strength while fading.
    /// </summary>
    public void Advance(double seconds)
    {
        if (!_fading) return;

        _strength = MathF.Max(0, _strength - (float)(seconds / FadeSeconds));
        if (_strength <= 0) Clear();
    }

    /// <summary>
    /// The overlay: a dot per place, the front rank's drawn as the rest (the order of the list), on the Back layer so windows stay over them.
    /// </summary>
    UiNode Build(UiFrameContext frame)
    {
        var root = new UiNode(_root) { Layer = UiOverlayLayer.Back, Pickable = false, Animated = _dots.Length > 0, Visible = _dots.Length > 0 };
        if (_dots.Length == 0) return root;

        float scale = frame.Viewport.Width / _screenWidth;
        float size = DotSize * scale;
        for (int i = 0; i < _dots.Length; i++)
        {
            var at = _dots[i] * scale;
            var placement = new UiPlacement(new UiLength(size), new UiLength(size), new UiLength(at.X - size / 2), new UiLength(at.Y - size / 2));
            root.Children.Add(new UiNode($"{_root}-{i}") { Placement = placement, Style = _dotStyle, Pickable = false, Opacity = _strength });
        }

        return root;
    }
}
