using System.Numerics;
using GutenStructure.WhatsNew;
using Meitou.Game.Host.Input;
using Meitou.Modding;
using Meitou.Simulation;

namespace Formations;

/// <summary>
/// The mod's entry, named by "entry" in meitou.json (docs/formations.md): with a group selected, a right drag on the ground lays the group out
/// along the dragged line, a longer drag spacing them further apart; a plain right click stays the game's move. Needs the engine's drag hooks
/// (<see cref="EngineHooks"/>); without them it registers nothing.
/// </summary>
public sealed class FormationsMod : IMod
{
    /// <summary>
    /// The mod's manifest id.
    /// </summary>
    public const string Id = "formations";

    /// <summary>
    /// The engine calls found at start.
    /// </summary>
    EngineHooks _hooks = null!;
    /// <summary>
    /// The drag being followed.
    /// </summary>
    readonly FormationDrag _drag = new();
    /// <summary>
    /// The markers showing the places and the way the formation faces.
    /// </summary>
    readonly FormationMarkers _markers = new();
    /// <summary>
    /// Each squad's shape, as the interface reads it.
    /// </summary>
    readonly SquadShapes _shapes = new();
    /// <summary>
    /// The mod's context, for its command queue and the plain move.
    /// </summary>
    ModContext _context = null!;
    /// <summary>
    /// The world the drag began in (a load drops it).
    /// </summary>
    int _world;
    /// <summary>
    /// Whether the left button was held last frame (a press while the interface is hidden cancels the drag too).
    /// </summary>
    bool _leftHeld;

    public void Initialize(ModContext context)
    {
        _context = context;
        WhatsNewWindow.Add(context, context.AddSettings(new FormationsSettings()));
        _hooks = EngineHooks.Find();
        if (!_hooks.CanDrag)
        {
            context.Log("this Meitou build has no right-drag hooks (ModFrame.Held, ModFrame.MovePoint): formations are off");
            return;
        }

        if (_hooks.Points is null) context.Log("no MoveOrder.Points: each character gets an order of its own");
        if (_hooks.Facings is null) context.Log("no MoveOrder.Facings: the characters keep the way they walked");
        context.AddSystem("squad-shapes", _ => new SquadShapesSystem(_shapes), Meitou.Simulation.SystemAnchor.End);
        context.AddUi(new DragCancel(() => _drag.Active, CancelDrag));
        context.AddUi(new SquadShapeButton(_shapes, () => context.Tick, context.Enqueue, SquadShapeButton.FindAtlas(context.Folder)));
        context.AddWorldPress(Press);
        context.AddFrame(Frame);
    }

    /// <summary>
    /// A right press on the ground: taken when a group is selected (the drag decides on the release what it was), each squad of it in its own
    /// shape, side by side along the drag.
    /// </summary>
    bool Press(UiPickContext press) => _drag.PressSquads(press.Pixel, press.Shift, _shapes.Squads(press.Selected, press.Snapshot));

    /// <summary>
    /// Once a frame: follows the drag and acts on what it answers.
    /// </summary>
    void Frame(ModFrame frame)
    {
        _markers.Advance(frame.Seconds);
        if (frame.WorldNumber != _world)
        {
            _world = frame.WorldNumber;
            _drag.Cancel();
            _markers.Clear();
        }
        bool left = _hooks.Held!(frame, MouseButton.Left);
        if (_drag.Active && left && !_leftHeld) CancelDrag();
        _leftHeld = left;
        if (_drag.Active)
        {
            var shown = frame.Snapshot.Characters;
            var step = _drag.Update(_hooks.Held!(frame, MouseButton.Right), frame.Pointer, p => _hooks.MovePoint!(frame, p),
                id => shown.FirstOrDefault(c => c.Id == id)?.Position, frame.Project,
                id => CharacterSize.RadiusOf(shown.FirstOrDefault(c => c.Id == id)));
            Act(frame, step);
        }

        _markers.Draw(_context.Meshes);
    }

    /// <summary>
    /// A left press during a drag (<see cref="DragCancel"/>): drops it and its preview, giving no order and keeping no spacing.
    /// </summary>
    void CancelDrag()
    {
        _drag.Cancel();
        _markers.Clear();
    }

    /// <summary>
    /// Does what a frame of the drag asks: the preview, the plain move or the formation's orders.
    /// </summary>
    void Act(ModFrame frame, FormationStep step)
    {
        switch (step.Kind)
        {
            case FormationStepKind.Preview:
                _markers.Show([.. step.Places.Select(p => OnGround(p.Place))], step.Facing, step.Radii, step.Facings);
                break;
            case FormationStepKind.Move:
                _markers.Clear();
                _context.Interface.MoveSelection(step.Target, step.Queued);
                break;
            case FormationStepKind.Formation:
                _markers.Show([.. step.Places.Select(p => OnGround(p.Place))], step.Facing, step.Radii, step.Facings);
                _markers.Fade();
                foreach (var order in FormationOrders.Of(step, frame.Tick, _hooks.Points, _hooks.Facings)) _context.Enqueue(order);
                KeepSpacing(frame, step);
                break;
        }
    }

    /// <summary>
    /// Has each squad of the formation keep its spacing while it follows (<see cref="SquadSpacing"/>).
    /// </summary>
    void KeepSpacing(ModFrame frame, FormationStep step)
    {
        var squadOf = frame.Snapshot.Characters.Where(c => c.SquadId >= 0).ToDictionary(c => c.Id, c => c.SquadId);
        foreach (var (squad, gap) in SquadSpacing.BySquad(step, id => squadOf.GetValueOrDefault(id, -1)))
            _context.Enqueue(new SetSquadSpacing(squad, gap) { Tick = frame.Tick });
    }

    /// <summary>
    /// A place lifted onto the terrain where the dragged line runs under it (the line's own height stands on a floor or over a dip).
    /// </summary>
    Vector3 OnGround(Vector3 place) => place with { Y = MathF.Max(place.Y, _context.Terrain.HeightAt(place.X, place.Z)) };
}
