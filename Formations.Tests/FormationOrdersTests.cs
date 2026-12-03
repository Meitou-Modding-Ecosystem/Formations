using System.Numerics;
using Meitou.Game.Host.Input;
using Meitou.Simulation;

namespace Formations.Tests;

/// <summary>
/// The orders of an ended drag and the engine hooks they depend on (docs/formations.md "Orders", "Engine hooks").
/// </summary>
public sealed class FormationOrdersTests
{
    /// <summary>
    /// A formation of two characters.
    /// </summary>
    static readonly FormationStep Step = new(FormationStepKind.Formation, new(10, 0, 0),
        [(new CharacterId(1, 0), new Vector3(0, 0, 0)), (new CharacterId(2, 0), new Vector3(20, 0, 0))], Queued: true);

    /// <summary>
    /// A stand-in for an engine whose move order has per-character points.
    /// </summary>
    sealed class OrderWithPoints
    {
        public IReadOnlyDictionary<CharacterId, Vector3>? Points { get; init; }
    }

    /// <summary>
    /// A stand-in for a frame with the drag reads.
    /// </summary>
    sealed class FrameWithHooks
    {
        public bool Held(MouseButton button) => button == MouseButton.Right;

        public Vector3? MovePoint(Vector2 pixel) => null;
    }

    [Fact]
    public void Without_the_points_hook_each_character_gets_its_own_queued_order()
    {
        var orders = FormationOrders.Of(Step, tick: 7, points: null);

        Assert.Equal(2, orders.Count);
        Assert.All(orders, o => Assert.True(o.Queued && o.Tick == 7 && o.Characters.Count == 1));
        Assert.Equal(new Vector3(20, 0, 0), orders[1].Target);
    }

    [Fact]
    public void The_hooks_are_found_by_name_and_signature()
    {
        Assert.NotNull(EngineHooks.Method(typeof(FrameWithHooks), "Held", typeof(MouseButton), typeof(bool)));
        Assert.NotNull(EngineHooks.Method(typeof(FrameWithHooks), "MovePoint", typeof(Vector2), typeof(Vector3?)));
        Assert.Null(EngineHooks.Method(typeof(FrameWithHooks), "Held", typeof(Key), typeof(bool)));
        Assert.NotNull(EngineHooks.PointsOf(typeof(OrderWithPoints)));
        Assert.Null(EngineHooks.PointsOf(typeof(FrameWithHooks)));
    }

    [Fact]
    public void With_the_points_hook_the_formation_is_one_order_holding_every_place()
    {
        if (EngineHooks.PointsOf(typeof(MoveOrder)) is not { } points) return;   // the pinned engine predates MoveOrder.Points

        var order = Assert.Single(FormationOrders.Of(Step, 7, points));
        var given = (IReadOnlyDictionary<CharacterId, Vector3>)points.GetValue(order)!;

        Assert.Equal(2, order.Characters.Count);
        Assert.Equal(new Vector3(20, 0, 0), given[new CharacterId(2, 0)]);
    }

    [Fact]
    public void On_an_engine_with_the_drag_reads_the_mod_binds_them()
    {
        var held = EngineHooks.Method(typeof(Meitou.Modding.ModFrame), "Held", typeof(MouseButton), typeof(bool));
        if (held is null) return;   // the pinned engine predates them

        Assert.True(EngineHooks.Find().CanDrag);
    }
}
