using System.Numerics;
using System.Reflection;
using Meitou.Simulation;

namespace Formations;

/// <summary>
/// The move orders of an ended drag (docs/formations.md "Orders"): one order with each character's point (<c>MoveOrder.Points</c>), which keeps
/// the group in one speed group as a right click does; without that hook, one order per character, each walking at its own pace. With
/// <c>MoveOrder.Facings</c> every character turns to its place's facing on arrival (the formation's front; a circle's face out).
/// </summary>
public static class FormationOrders
{
    /// <summary>
    /// The orders of <paramref name="step"/> for <paramref name="tick"/>; <paramref name="points"/> and <paramref name="facings"/> are the order's
    /// points and facings properties, null without.
    /// </summary>
    public static IReadOnlyList<MoveOrder> Of(FormationStep step, long tick, PropertyInfo? points, PropertyInfo? facings = null)
    {
        if (step.Places.Count == 0) return [];

        var orders = points is null
            ? step.Places.Select(p => new MoveOrder([p.Who], p.Place) { Tick = tick, Queued = step.Queued }).ToList()
            : [Together(step, tick, points)];
        if (facings is not null && step.Facing.LengthSquared() > 1e-8f)
        {
            var yaws = new Dictionary<CharacterId, float>();
            for (int i = 0; i < step.Places.Count; i++)
                if (step.FacingAt(i) is { } way && way.LengthSquared() > 1e-8f) yaws[step.Places[i].Who] = Yaw(way);
            foreach (var order in orders) facings.SetValue(order, order.Characters.Where(yaws.ContainsKey).ToDictionary(id => id, id => yaws[id]));
        }

        return orders;
    }

    /// <summary>
    /// The yaw (radians, the characters' <c>atan2(x, z)</c>) of a direction on the ground plane (X, Z).
    /// </summary>
    public static float Yaw(Vector2 direction) => MathF.Atan2(direction.X, direction.Y);

    /// <summary>
    /// The one order holding every character with its own point.
    /// </summary>
    static MoveOrder Together(FormationStep step, long tick, PropertyInfo points)
    {
        var order = new MoveOrder([.. step.Places.Select(p => p.Who)], step.Target) { Tick = tick, Queued = step.Queued };
        points.SetValue(order, step.Places.ToDictionary(p => p.Who, p => p.Place));
        return order;
    }
}
