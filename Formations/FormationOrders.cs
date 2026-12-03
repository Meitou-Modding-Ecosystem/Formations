using System.Numerics;
using System.Reflection;
using Meitou.Simulation;

namespace Formations;

/// <summary>
/// The move orders of an ended drag (docs/formations.md "Orders"): one order with each character's point (<c>MoveOrder.Points</c>), which keeps
/// the group in one speed group as a right click does; without that hook, one order per character, each walking at its own pace.
/// </summary>
public static class FormationOrders
{
    /// <summary>
    /// The orders of <paramref name="step"/> for <paramref name="tick"/>; <paramref name="points"/> is the order's points property, null without.
    /// </summary>
    public static IReadOnlyList<MoveOrder> Of(FormationStep step, long tick, PropertyInfo? points)
    {
        if (step.Places.Count == 0) return [];
        if (points is null) return [.. step.Places.Select(p => new MoveOrder([p.Who], p.Place) { Tick = tick, Queued = step.Queued })];

        var order = new MoveOrder([.. step.Places.Select(p => p.Who)], step.Target) { Tick = tick, Queued = step.Queued };
        points.SetValue(order, step.Places.ToDictionary(p => p.Who, p => p.Place));
        return [order];
    }
}
