using System.Numerics;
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
    /// The mod's context, for its command queue and the plain move.
    /// </summary>
    ModContext _context = null!;
    /// <summary>
    /// The world the drag began in (a load drops it).
    /// </summary>
    int _world;

    public void Initialize(ModContext context)
    {
        _context = context;
        _hooks = EngineHooks.Find();
        if (!_hooks.CanDrag)
        {
            context.Log("this Meitou build has no right-drag hooks (ModFrame.Held, ModFrame.MovePoint): formations are off");
            return;
        }

        if (_hooks.Points is null) context.Log("no MoveOrder.Points: each character gets an order of its own");
        if (_hooks.Facings is null) context.Log("no MoveOrder.Facings: the characters keep the way they walked");
        context.AddWorldPress(Press);
        context.AddFrame(Frame);
    }

    /// <summary>
    /// A right press on the ground: taken when a group is selected (the drag decides on the release what it was).
    /// </summary>
    bool Press(UiPickContext press) => _drag.Press(press.Pixel, press.Shift, press.Selected);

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
        if (_drag.Active)
        {
            var shown = frame.Snapshot.Characters;
            CharacterSnapshot? Find(CharacterId id) => shown.FirstOrDefault(c => c.Id == id);
            var step = _drag.Update(_hooks.Held!(frame, MouseButton.Right), frame.Pointer, p => _hooks.MovePoint!(frame, p),
                id => Find(id)?.Position, frame.Project, id => RadiusOf(Find(id)));
            Act(frame, step);
        }

        _markers.Draw(_context.Meshes);
    }

    /// <summary>
    /// Does what a frame of the drag asks: the preview, the plain move or the formation's orders.
    /// </summary>
    void Act(ModFrame frame, FormationStep step)
    {
        switch (step.Kind)
        {
            case FormationStepKind.Preview:
                Show(step);
                break;
            case FormationStepKind.Move:
                _markers.Clear();
                _context.Interface.MoveSelection(step.Target, step.Queued);
                break;
            case FormationStepKind.Formation:
                Show(step);
                _markers.Fade();
                foreach (var order in FormationOrders.Of(step, frame.Tick, _hooks.Points, _hooks.Facings)) _context.Enqueue(order);
                break;
        }
    }

    /// <summary>
    /// The markers of a step's places, each the size of its character.
    /// </summary>
    void Show(FormationStep step)
    {
        var places = step.Places.Select(p => OnGround(p.Place)).ToArray();
        var scales = step.Places.Select(p => FormationSize.Scale(step.RadiusOf(p.Who))).ToArray();
        _markers.Show(places, step.Facing, scales);
    }

    /// <summary>
    /// A shown character's body radius (<see cref="FormationSize.Radius"/>): its race's footprint at its size; a person's when it is not shown.
    /// </summary>
    static float RadiusOf(CharacterSnapshot? shown)
    {
        if (shown?.Appearance?.Race is not { } race) return FormationDrag.PersonRadius;

        float? footprint = race.Floats.TryGetValue(FormationSize.FootprintKey, out float f) ? f
            : race.Ints.TryGetValue(FormationSize.FootprintKey, out int n) ? n : null;
        return FormationSize.Radius(footprint, shown.Scale);
    }

    /// <summary>
    /// A place lifted onto the terrain where the dragged line runs under it (the line's own height stands on a floor or over a dip).
    /// </summary>
    Vector3 OnGround(Vector3 place) => place with { Y = MathF.Max(place.Y, _context.Terrain.HeightAt(place.X, place.Z)) };
}
