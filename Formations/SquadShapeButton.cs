using System.Globalization;
using Meitou.Game.Ui;
using Meitou.Simulation;

namespace Formations;

/// <summary>
/// The formation drop-down on each squad's box in the overview's Squads tab (docs/formations.md "Shapes"): a button in the box's top strip,
/// between the name box and the size count, drawn as the box's DELETE button, shows the squad's shape; a click opens the list of shapes under it
/// (over the portraits), and a click on one sets it and closes the list, as does a second click on the button. One list is open at a time. A tick
/// box beside it sets whether the squad's leader walks alone ahead of the formation when the squad follows.
/// </summary>
public sealed class SquadShapeButton(SquadShapes shapes, Func<long> tick, Action<SimCommand> enqueue, string? atlas = null) : IUiExtension
{
    /// <summary>
    /// The overview's screen id.
    /// </summary>
    public const string Overview = "overview";
    /// <summary>
    /// The game's button skin: the one under the <c>Kenshi_Button1</c> template the box's DELETE button names (a mod node takes a skin, not a
    /// template, and drew no frame with the template's name).
    /// </summary>
    public const string ButtonSkin = "Kenshi_Button1Skin";

    /// <summary>
    /// Where the button sits in a squad box: the share of the box's width and height (left, top, width, height) free between the name box
    /// (to 37%) and the size count (from 70%), level with DELETE (<c>Kenshi_SquadBox.layout</c>).
    /// </summary>
    public static readonly UiPlacement Placement = new(UiLength.Percent(24.5f), UiLength.Percent(19.5f), UiLength.Percent(39.5f), UiLength.Percent(4.9f));

    /// <summary>
    /// Where the leader-ahead tick box sits: right of the button, before the size count, level with it.
    /// </summary>
    public static readonly UiPlacement TickPlacement =
        new(UiLength.Percent(3.5f), UiLength.Percent(15), UiLength.Percent(65), UiLength.Percent(7.2f));
    /// <summary>
    /// The game's tick box skin, drawn empty. A mod node can't set the skin's checked state and the skin has no text part (a button's text on it
    /// is never drawn), so a ticked box gets the game's tick drawn over it (<see cref="TickedCrop"/>), or an X when the atlas wasn't found.
    /// </summary>
    public const string TickSkin = "Kenshi_TickBoxSkin";
    /// <summary>
    /// The text drawn over a ticked box when the game's atlas wasn't found.
    /// </summary>
    public const string Ticked = "X";
    /// <summary>
    /// The name of the node drawn over a ticked box.
    /// </summary>
    public const string TickedNode = "squad-lead-ticked";
    /// <summary>
    /// The game's ticked box in its interface atlas (<c>data/gui/gfx/Kenshi_UI.png</c>, the <c>Kenshi_TickBoxSkin</c> checked state).
    /// </summary>
    public static readonly UiImageCrop TickedCrop = UiImageCrop.Pixels(639, 456, 35, 33);

    /// <summary>
    /// The DELETE button's look: the <c>Kenshi_Button1</c> template's skin, painted font and centred text, and the skin's text colours (normal,
    /// highlighted, pushed, disabled), which a mod node must name since it always sets its text's colour.
    /// </summary>
    public static readonly UiStyle Look = new()
    {
        Skin = ButtonSkin,
        FontName = "Kenshi_PaintedTextFont_Medium",
        TextAlign = "Center",
        Text = new(0.4f, 0.380392f, 0.356863f, 1),
        Hover = new(0.505882f, 0.4f, 0.207843f, 1),
        Active = new(0.247059f, 0.211765f, 0.176471f, 1),
        Disabled = new(0, 0, 0, 1),
    };

    /// <summary>
    /// Where the open list sits in a squad box: under the button, as wide, over the portraits (a row a fifth of its height).
    /// </summary>
    public static readonly UiPlacement ListPlacement =
        new(UiLength.Percent(29), UiLength.Percent(72), UiLength.Percent(39.5f), UiLength.Percent(25));
    /// <summary>
    /// The list's backing: the box's own text-box skin, behind the rows.
    /// </summary>
    public const string ListSkin = "Kenshi_GenericTextBoxSkin";
    /// <summary>
    /// The text colour of the row of the shape the squad has: the button skin's checked colour.
    /// </summary>
    public static readonly System.Numerics.Vector4 ChosenText = new(0.690196f, 0.678431f, 0.596078f, 1);
    /// <summary>
    /// How long (milliseconds) the list stays open while no squad box is drawn: past it the Squads tab was left and the list closes.
    /// </summary>
    const long ForgetMilliseconds = 500;

    /// <summary>
    /// The registered names (set in <see cref="Register"/>; plain ones before, as in the tests).
    /// </summary>
    string _style = "squad-shape", _listStyle = "squad-shape-list", _tickStyle = "squad-lead-tick", _toggle = "toggle-shape",
        _choose = "choose-shape", _tick = "toggle-lead";
    /// <summary>
    /// The squad whose list is open, null for none.
    /// </summary>
    int? _open;
    /// <summary>
    /// When a squad box was last drawn (<see cref="Environment.TickCount64"/>).
    /// </summary>
    long _drawn;

    public string Id => FormationsMod.Id;

    public void Register(UiRegistration registration)
    {
        _style = registration.RegisterStyle("squad-shape", Look);
        _listStyle = registration.RegisterStyle("squad-shape-list", new UiStyle { Skin = ListSkin });
        _tickStyle = registration.RegisterStyle("squad-lead-tick", Look with { Skin = TickSkin });
        _tick = registration.RegisterAction("toggle-lead", context => ToggleLead(context.Argument));
        _toggle = registration.RegisterAction("toggle-shape", context => Toggle(context.Argument));
        _choose = registration.RegisterAction("choose-shape", context => Choose(context.Argument));
        registration.AddScreenControls(Overview, UiScreens.SquadCells, UiAnchorPlacement.Inside,
            context => context.Squad is { } squad ? Node(squad, Environment.TickCount64) : null);
    }

    /// <summary>
    /// The controls of <paramref name="squad"/>'s box at <paramref name="now"/> (milliseconds): the button, and the list when it is open.
    /// </summary>
    public UiNode Node(int squad, long now)
    {
        if (_open is not null && now - _drawn > ForgetMilliseconds) _open = null;
        _drawn = now;

        var shape = shapes.Of(squad);
        var root = new UiNode("squad-shape-box") { Pickable = false };
        root.Children.Add(new UiNode("squad-shape", UiNodeKind.Button)
        {
            Placement = Placement,
            Style = _style,
            Text = Caption(shape),
            Action = _toggle,
            Argument = Text(squad),
            Tooltip = "Formation for a right-drag of this squad. Click to choose.",
        });
        root.Children.Add(new UiNode("squad-lead-tick", UiNodeKind.Button)
        {
            Placement = TickPlacement,
            Style = _tickStyle,
            Action = _tick,
            Argument = Text(squad),
            Tooltip = "Leader in front: when the squad follows its leader, the leader walks alone ahead and the formation follows behind.",
        });
        if (shapes.LeaderAhead(squad))
        {
            root.Children.Add(atlas is null
                ? new UiNode(TickedNode, UiNodeKind.Label) { Placement = TickPlacement, Style = _style, Text = Ticked, Pickable = false }
                : new UiNode(TickedNode, UiNodeKind.Image) { Placement = TickPlacement, Image = atlas, ImageCrop = TickedCrop, Pickable = false });
        }
        if (_open != squad) return root;

        var list = new UiNode("squad-shape-list") { Placement = ListPlacement, Style = _listStyle, Flow = UiFlow.Column, Padding = 2 };
        foreach (var option in FormationShapes.All)
        {
            list.Children.Add(new UiNode($"squad-shape-{option}", UiNodeKind.Button)
            {
                Placement = new(UiLength.Fill, UiLength.Percent(100f / FormationShapes.All.Count)),
                Style = _style,
                Text = FormationShapes.Name(option).ToUpperInvariant(),
                TextColour = option == shape ? ChosenText : null,
                Action = _choose,
                Argument = $"{Text(squad)}:{option}",
            });
        }
        root.Children.Add(list);
        return root;
    }

    /// <summary>
    /// Whether <paramref name="squad"/>'s list is open.
    /// </summary>
    public bool IsOpen(int squad) => _open == squad;

    /// <summary>
    /// A click on the button of the squad named by <paramref name="argument"/>: opens its list, or closes it when open.
    /// </summary>
    public void Toggle(string argument)
    {
        if (!int.TryParse(argument, NumberStyles.Integer, CultureInfo.InvariantCulture, out int squad)) return;

        _open = _open == squad ? null : squad;
    }

    /// <summary>
    /// A click on a row of the list (<paramref name="argument"/> "squad:Shape"): asks the world for that shape and closes the list.
    /// </summary>
    public void Choose(string argument)
    {
        _open = null;
        var parts = argument.Split(':');
        if (parts.Length != 2 || !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int squad)
            || !Enum.TryParse<FormationShape>(parts[1], out var shape) || !Enum.IsDefined(shape)) return;

        if (shapes.Of(squad) == shape) return;
        shapes.Ask(squad, shape);
        enqueue(new SetSquadShape(squad, shape) { Tick = tick() });
    }

    /// <summary>
    /// A click on the tick box of the squad named by <paramref name="argument"/>: flips whether its leader walks ahead of the formation.
    /// </summary>
    public void ToggleLead(string argument)
    {
        if (!int.TryParse(argument, NumberStyles.Integer, CultureInfo.InvariantCulture, out int squad)) return;

        bool ahead = !shapes.LeaderAhead(squad);
        shapes.AskLeaderAhead(squad, ahead);
        enqueue(new SetSquadLeaderAhead(squad, ahead) { Tick = tick() });
    }

    /// <summary>
    /// The full path of the game's interface atlas (<c>data/gui/gfx/Kenshi_UI.png</c>) for a mod in <paramref name="modFolder"/>, null when not
    /// found: under <c>KENSHI_PATH</c>, the game two folders above the mod (<c>&lt;Kenshi&gt;/mods/&lt;mod&gt;</c>), the Steam game beside a
    /// workshop mod (<c>steamapps/workshop/content/233860/&lt;id&gt;</c>), or the default Steam folder.
    /// </summary>
    public static string? FindAtlas(string modFolder)
    {
        string atlas = Path.Combine("data", "gui", "gfx", "Kenshi_UI.png");
        string?[] roots =
        [
            Environment.GetEnvironmentVariable("KENSHI_PATH"),
            Path.Combine(modFolder, "..", ".."),
            Path.Combine(modFolder, "..", "..", "..", "..", "common", "Kenshi"),
            @"C:\Program Files (x86)\Steam\steamapps\common\Kenshi",
        ];
        return roots.Where(r => !string.IsNullOrEmpty(r)).Select(r => Path.GetFullPath(Path.Combine(r!, atlas))).FirstOrDefault(File.Exists);
    }

    /// <summary>
    /// The button's text for <paramref name="shape"/>, in capitals as the box's DELETE.
    /// </summary>
    public static string Caption(FormationShape shape) => $"FORMATION: {FormationShapes.Name(shape).ToUpperInvariant()}";

    /// <summary>
    /// A squad id as an action's argument.
    /// </summary>
    static string Text(int squad) => squad.ToString(CultureInfo.InvariantCulture);
}
