using System.Globalization;
using Meitou.Game.Ui;
using Meitou.Simulation;

namespace Formations;

/// <summary>
/// The button on each squad's box in the overview's Squads tab (docs/formations.md "Shapes"): it shows the squad's formation shape and a click
/// moves it to the next (<see cref="FormationShapes.Next"/>). It sits in the box's top strip, between the name box and the size count, drawn in
/// the game's button skin.
/// </summary>
public sealed class SquadShapeButton(SquadShapes shapes, Func<long> tick, Action<SimCommand> enqueue) : IUiExtension
{
    /// <summary>
    /// The overview's screen id.
    /// </summary>
    public const string Overview = "overview";
    /// <summary>
    /// The game's button skin (the box's own DELETE button's).
    /// </summary>
    public const string ButtonSkin = "Kenshi_Button1";

    /// <summary>
    /// Where the button sits in a squad box: the share of the box's width and height (left, top, width, height) free between the name box
    /// (to 37%) and the size count (from 70%), level with DELETE (<c>Kenshi_SquadBox.layout</c>).
    /// </summary>
    public static readonly UiPlacement Placement = new(UiLength.Percent(29), UiLength.Percent(19.5f), UiLength.Percent(39.5f), UiLength.Percent(4.9f));

    public string Id => FormationsMod.Id;

    public void Register(UiRegistration registration)
    {
        string style = registration.RegisterStyle("squad-shape", new UiStyle { Skin = ButtonSkin, TextAlign = "Center" });
        string action = registration.RegisterAction("cycle-shape", context => Cycle(context.Argument));
        registration.AddScreenControls(Overview, UiScreens.SquadCells, UiAnchorPlacement.Inside,
            context => context.Squad is { } squad ? Button(squad, style, action) : null);
    }

    /// <summary>
    /// The button of <paramref name="squad"/>'s box.
    /// </summary>
    UiNode Button(int squad, string style, string action) => new("squad-shape", UiNodeKind.Button)
    {
        Placement = Placement,
        Style = style,
        Text = Caption(shapes.Of(squad)),
        Action = action,
        Argument = squad.ToString(CultureInfo.InvariantCulture),
        Tooltip = "Formation for a right-drag of this squad. Click for the next shape.",
    };

    /// <summary>
    /// The button's text for <paramref name="shape"/>.
    /// </summary>
    public static string Caption(FormationShape shape) => $"Formation: {FormationShapes.Name(shape)}";

    /// <summary>
    /// A click on the button of the squad named by <paramref name="argument"/>: asks the world for the next shape.
    /// </summary>
    void Cycle(string argument)
    {
        if (!int.TryParse(argument, NumberStyles.Integer, CultureInfo.InvariantCulture, out int squad)) return;

        var next = FormationShapes.Next(shapes.Of(squad));
        shapes.Ask(squad, next);
        enqueue(new SetSquadShape(squad, next) { Tick = tick() });
    }
}
