using System.Globalization;
using System.Numerics;
using Meitou.Game.Ui;
using Meitou.Simulation;

namespace Formations;

/// <summary>
/// The drop-down on each squad's box in the overview's Squads tab (docs/formations.md "Shapes"): a button in the game's button skin, as the box's
/// DELETE, showing the squad's formation shape; a click opens the list of shapes below it, and a click on one sets it and closes the list. It sits
/// in the box's top strip, between the name box and the size count.
/// </summary>
public sealed class SquadShapeButton(SquadShapes shapes, Func<long> tick, Action<SimCommand> enqueue) : IUiExtension
{
    #region Look

    /// <summary>
    /// The overview's screen id.
    /// </summary>
    public const string Overview = "overview";
    /// <summary>
    /// The game's framed button skin (its context menu's and the jobs panel's, drawn as the box's DELETE).
    /// </summary>
    public const string ButtonSkin = "Kenshi_Button1Skin";
    /// <summary>
    /// The game's painted button font (its context menu's).
    /// </summary>
    public const string ButtonFont = "Kenshi_PaintedTextFont_Medium";
    /// <summary>
    /// The button look: the skin, the painted font and the skin's own text colours for normal, hover, pressed and disabled (as DELETE).
    /// </summary>
    public static readonly UiStyle Look = new()
    {
        Skin = ButtonSkin,
        FontName = ButtonFont,
        TextAlign = "Center",
        Text = new(0.4f, 0.380392f, 0.356863f, 1),
        Hover = new(0.505882f, 0.4f, 0.207843f, 1),
        Active = new(0.247059f, 0.211765f, 0.176471f, 1),
        Disabled = new(0, 0, 0, 1),
    };
    /// <summary>
    /// The text colour of the shape the squad has, in the open list.
    /// </summary>
    public static readonly Vector4 ChosenColour = new(1f, 0.85f, 0.45f, 1);

    /// <summary>
    /// The button's share of the box (width, height, left, top): the strip free between the name box and the size count, level with DELETE
    /// (<c>Kenshi_SquadBox.layout</c>).
    /// </summary>
    public static readonly UiPlacement Placement = new(UiLength.Percent(29), UiLength.Percent(19.5f), UiLength.Percent(39.5f), UiLength.Percent(4.9f));
    /// <summary>
    /// The height of one row of the open list, as a share of the box: the five rows fill the box below the button.
    /// </summary>
    public const float RowPercent = 14.5f;
    /// <summary>
    /// Where the open list starts, as a share of the box: just under the button.
    /// </summary>
    public const float ListTopPercent = 24.6f;

    #endregion

    #region Registration

    /// <summary>
    /// The squads whose list is open (host thread only).
    /// </summary>
    readonly HashSet<int> _open = [];

    public string Id => FormationsMod.Id;

    public void Register(UiRegistration registration)
    {
        string style = registration.RegisterStyle("squad-shape", Look);
        string toggle = registration.RegisterAction("toggle-shapes", context => Toggle(context.Argument));
        string pick = registration.RegisterAction("pick-shape", context => Pick(context.Argument));
        registration.AddScreenControls(Overview, UiScreens.SquadCells, UiAnchorPlacement.Inside,
            context => context.Squad is { } squad ? DropDown(squad, style, toggle, pick) : null);
    }

    #endregion

    #region Nodes

    /// <summary>
    /// The drop-down of <paramref name="squad"/>'s box: the button, and the list of shapes under it while open. The holder lets clicks through to
    /// the box.
    /// </summary>
    UiNode DropDown(int squad, string style, string toggle, string pick)
    {
        var holder = new UiNode("squad-shape-holder", UiNodeKind.Panel) { Pickable = false };
        holder.Children.Add(Head(squad, style, toggle));
        if (!_open.Contains(squad)) return holder;

        var chosen = shapes.Of(squad);
        for (int i = 0; i < FormationShapes.All.Count; i++) holder.Children.Add(Row(squad, FormationShapes.All[i], i, chosen, style, pick));
        return holder;
    }

    /// <summary>
    /// The button: the squad's shape; a click opens or closes the list.
    /// </summary>
    UiNode Head(int squad, string style, string toggle) => new("squad-shape", UiNodeKind.Button)
    {
        Placement = Placement,
        Style = style,
        Text = Caption(shapes.Of(squad)),
        Action = toggle,
        Argument = Key(squad),
        Tooltip = "Formation for a right-drag of this squad. Click to choose a shape.",
    };

    /// <summary>
    /// Row <paramref name="index"/> of the open list: <paramref name="shape"/>, in <see cref="ChosenColour"/> when it is the squad's.
    /// </summary>
    static UiNode Row(int squad, FormationShape shape, int index, FormationShape chosen, string style, string pick) =>
        new("squad-shape-" + FormationShapes.Name(shape), UiNodeKind.Button)
        {
            Placement = RowPlacement(index),
            Style = style,
            Text = FormationShapes.Name(shape).ToUpperInvariant(),
            Action = pick,
            Argument = Key(squad) + ":" + FormationShapes.Name(shape),
            TextColour = shape == chosen ? ChosenColour : null,
        };

    /// <summary>
    /// Where row <paramref name="index"/> of the open list sits: under the button, as wide.
    /// </summary>
    public static UiPlacement RowPlacement(int index) =>
        Placement with { Height = UiLength.Percent(RowPercent), Top = UiLength.Percent(ListTopPercent + index * RowPercent) };

    /// <summary>
    /// The button's text for <paramref name="shape"/>, in capitals as the game's own button captions.
    /// </summary>
    public static string Caption(FormationShape shape) => $"FORMATION: {FormationShapes.Name(shape).ToUpperInvariant()}";

    /// <summary>
    /// A squad id as an action argument.
    /// </summary>
    static string Key(int squad) => squad.ToString(CultureInfo.InvariantCulture);

    #endregion

    #region Actions

    /// <summary>
    /// Whether the list of <paramref name="squad"/> is open.
    /// </summary>
    public bool IsOpen(int squad) => _open.Contains(squad);

    /// <summary>
    /// A click on the button of the squad named by <paramref name="argument"/>: opens its list (closing any other) or closes it.
    /// </summary>
    public void Toggle(string argument)
    {
        if (!int.TryParse(argument, NumberStyles.Integer, CultureInfo.InvariantCulture, out int squad)) return;

        bool wasOpen = _open.Contains(squad);
        _open.Clear();
        if (!wasOpen) _open.Add(squad);
    }

    /// <summary>
    /// A click on a row (<paramref name="argument"/> "squad:Shape"): asks the world for that shape and closes the list.
    /// </summary>
    public void Pick(string argument)
    {
        if (Parse(argument) is not var (squad, shape)) return;

        _open.Remove(squad);
        if (shape == shapes.Of(squad)) return;

        shapes.Ask(squad, shape);
        enqueue(new SetSquadShape(squad, shape) { Tick = tick() });
    }

    /// <summary>
    /// A row's argument as its squad and shape; null when it is not one.
    /// </summary>
    static (int Squad, FormationShape Shape)? Parse(string argument)
    {
        int colon = argument.IndexOf(':');
        if (colon < 0) return null;
        if (!int.TryParse(argument.AsSpan(0, colon), NumberStyles.Integer, CultureInfo.InvariantCulture, out int squad)) return null;
        if (!Enum.TryParse(argument[(colon + 1)..], out FormationShape shape) || !Enum.IsDefined(shape)) return null;

        return (squad, shape);
    }

    #endregion
}
