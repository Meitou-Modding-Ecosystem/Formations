using System.Linq.Expressions;
using System.Reflection;
using Meitou.Simulation;
using Meitou.Simulation.Ai;

namespace CloseRanks;

/// <summary>
/// The engine calls the mod uses that a Meitou release may not have yet, found by reflection so the mod loads on any game it supports
/// (docs/close-ranks.md "Engine"): <c>DecisionSystem.JobCheck</c> (whether a job would run now) and <c>CharacterCold.SpeedCaps</c> (keyed caps on a
/// character's walking speed). Each is null on a game without it, and the mod does without.
/// </summary>
public sealed class EngineHooks
{
    /// <summary>
    /// <c>world.Decisions.JobCheck(world, slot, k)</c>: whether job <c>k</c> of the character in <c>slot</c> would run now.
    /// </summary>
    public Func<World, int, int, DecisionCheck>? JobCheck { get; init; }

    /// <summary>
    /// <c>cold.SpeedCaps.Set(key, speed)</c> (a speed of null: <c>Remove(key)</c>).
    /// </summary>
    public Action<CharacterCold, string, float?>? SpeedCaps { get; init; }

    /// <summary>
    /// The hooks of the running game.
    /// </summary>
    public static EngineHooks Find() => new() { JobCheck = FindJobCheck(), SpeedCaps = FindSpeedCaps() };

    /// <summary>
    /// The job check, bound to the world's own decision system.
    /// </summary>
    static Func<World, int, int, DecisionCheck>? FindJobCheck()
    {
        var method = typeof(DecisionSystem).GetMethod("JobCheck", BindingFlags.Public | BindingFlags.Instance, [typeof(World), typeof(int), typeof(int)]);
        if (method is null || method.ReturnType != typeof(DecisionCheck)) return null;

        var check = method.CreateDelegate<Func<DecisionSystem, World, int, int, DecisionCheck>>();
        return (world, slot, k) => check(world.Decisions, world, slot, k);
    }

    /// <summary>
    /// The speed cap setter: <c>Set(string, float)</c> and <c>Remove(string)</c> on the object <c>CharacterCold.SpeedCaps</c> gives.
    /// </summary>
    static Action<CharacterCold, string, float?>? FindSpeedCaps()
    {
        var property = typeof(CharacterCold).GetProperty("SpeedCaps", BindingFlags.Public | BindingFlags.Instance);
        var set = property?.PropertyType.GetMethod("Set", [typeof(string), typeof(float)]);
        var remove = property?.PropertyType.GetMethod("Remove", [typeof(string)]);
        if (property is null || set is null || remove is null) return null;

        var cold = Expression.Parameter(typeof(CharacterCold));
        var key = Expression.Parameter(typeof(string));
        var speed = Expression.Parameter(typeof(float));
        var caps = Expression.Property(cold, property);
        var setter = Expression.Lambda<Action<CharacterCold, string, float>>(Expression.Call(caps, set, key, speed), cold, key, speed).Compile();
        var remover = Expression.Lambda<Action<CharacterCold, string>>(Expression.Call(caps, remove, key), cold, key).Compile();

        return (c, k, s) => Apply(setter, remover, c, k, s);
    }

    /// <summary>
    /// Sets the cap, or removes it for a speed of null.
    /// </summary>
    static void Apply(Action<CharacterCold, string, float> setter, Action<CharacterCold, string> remover, CharacterCold cold, string key, float? speed)
    {
        if (speed is { } s) setter(cold, key, s);
        else remover(cold, key);
    }
}
