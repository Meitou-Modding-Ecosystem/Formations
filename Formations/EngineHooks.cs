using System.Numerics;
using System.Reflection;
using Meitou.Game.Host.Input;
using Meitou.Modding;
using Meitou.Simulation;

namespace Formations;

/// <summary>
/// The engine calls the mod needs that not every Meitou build has (docs/formations.md "Engine hooks"), found by reflection so the mod loads on
/// any game from its floor: <c>ModFrame.Held(MouseButton)</c> and <c>ModFrame.MovePoint(Vector2)</c> to follow a right drag, and
/// <c>MoveOrder.Points</c> to give the whole formation in one order, <c>MoveOrder.Facings</c> to turn the characters to its front on arrival.
/// Without the first two the mod takes no press and the right click is the game's own; without the third each character gets an order of its
/// own; without the fourth the characters keep the way they walked.
/// </summary>
public sealed class EngineHooks
{
    /// <summary>
    /// Whether a mouse button is held now; null without the hook.
    /// </summary>
    public Func<ModFrame, MouseButton, bool>? Held { get; }
    /// <summary>
    /// The ground point a right click at a pixel sends the selection to; null without the hook.
    /// </summary>
    public Func<ModFrame, Vector2, Vector3?>? MovePoint { get; }
    /// <summary>
    /// The move order's per-character points; null without the hook.
    /// </summary>
    public PropertyInfo? Points { get; }
    /// <summary>
    /// The move order's per-character facings on arrival; null without the hook.
    /// </summary>
    public PropertyInfo? Facings { get; }

    /// <summary>
    /// Whether the mod can follow a drag (both frame reads are there).
    /// </summary>
    public bool CanDrag => Held is not null && MovePoint is not null;

    /// <summary>
    /// The hooks found on <paramref name="frame"/> and <paramref name="order"/>.
    /// </summary>
    public EngineHooks(Type frame, Type order)
    {
        Held = Bind<Func<ModFrame, MouseButton, bool>>(frame, "Held", typeof(MouseButton), typeof(bool));
        MovePoint = Bind<Func<ModFrame, Vector2, Vector3?>>(frame, "MovePoint", typeof(Vector2), typeof(Vector3?));
        Points = PointsOf(order);
        Facings = FacingsOf(order);
    }

    /// <summary>
    /// The hooks of the running game.
    /// </summary>
    public static EngineHooks Find() => new(typeof(ModFrame), typeof(MoveOrder));

    /// <summary>
    /// The settable per-character points property of a move order type, null when it has none.
    /// </summary>
    public static PropertyInfo? PointsOf(Type order) =>
        order.GetProperty("Points", typeof(IReadOnlyDictionary<CharacterId, Vector3>)) is { CanWrite: true } p ? p : null;

    /// <summary>
    /// The settable per-character facings property of a move order type, null when it has none.
    /// </summary>
    public static PropertyInfo? FacingsOf(Type order) =>
        order.GetProperty("Facings", typeof(IReadOnlyDictionary<CharacterId, float>)) is { CanWrite: true } p ? p : null;

    /// <summary>
    /// The public instance method <paramref name="name"/>(<paramref name="parameter"/>) of <paramref name="type"/> returning
    /// <paramref name="result"/>; null when there is none.
    /// </summary>
    public static MethodInfo? Method(Type type, string name, Type parameter, Type result) =>
        type.GetMethod(name, BindingFlags.Public | BindingFlags.Instance, [parameter]) is { } m && m.ReturnType == result ? m : null;

    /// <summary>
    /// <see cref="Method"/> as a delegate taking the instance first; null when there is none or the type is not <see cref="ModFrame"/> (a
    /// test's), whose methods cannot be bound to it.
    /// </summary>
    static T? Bind<T>(Type type, string name, Type parameter, Type result) where T : Delegate =>
        Method(type, name, parameter, result) is { DeclaringType: var owner } m && owner == typeof(ModFrame)
            ? (T)Delegate.CreateDelegate(typeof(T), m)
            : null;
}
