using System.Numerics;
using Meitou.Data.Gameplay.Ai;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Player;
using Meitou.Simulation.Production;
using Meitou.Simulation.Saving;
using Meitou.Data.Save;
using Meitou.Simulation.Factions;

namespace CloseRanks.Tests;

/// <summary>
/// A synthetic world on open ground with the player and movement systems and the mod's system, and helpers to give bodyguard jobs and orders.
/// </summary>
sealed class Rig : IDisposable
{
    /// <summary>
    /// Where the leader is sent first, far to the east.
    /// </summary>
    public static readonly Vector3 East = new(9000, 300, 2000);

    /// <summary>
    /// Where the leader is sent next, queued after <see cref="East"/>.
    /// </summary>
    public static readonly Vector3 North = new(9000, 300, 9000);

    static readonly RaceData Race = new() { WalkSpeed = 15 };

    readonly OpenGroundWalkability _walk = new((_, _) => 300);

    public World World { get; }

    public CloseRanksSystem System { get; }

    public CloseRanksSettings Settings { get; } = new();

    public Rig(EngineHooks? hooks = null)
    {
        System = new CloseRanksSystem(Settings, hooks ?? new EngineHooks());
        var systems = new List<ITickSystem> { new PlayerSystem(), new MovementSystem(new PathService(_walk, true)), System };
        World = new World(new WorldSettings { Seed = 3, Threads = 1, PublishSnapshots = false }, _walk, systems);
    }

    /// <summary>
    /// A living character at <paramref name="x"/>, the player's unless <paramref name="player"/> is false.
    /// </summary>
    public CharacterId Put(float x = 1000, bool player = true, float maxSpeed = 40, byte speedMode = SpeedMode.Group)
    {
        var cold = new CharacterCold
        {
            IsPlayer = player, RunSpeed = speedMode, Race = Race, Stats = new CharacterStats(), Medical = MedicalState.Create(Race, 50),
        };
        var hot = new CharacterHot { Health = 100, Alive = true, Position = new Vector3(x, 300, 2000), MaxSpeed = maxSpeed, WalkSpeed = 15 };
        return World.Characters.Spawn(hot, cold, 0);
    }

    public CharacterCold Cold(CharacterId id) => World.Characters.Cold(id.Slot)!;

    /// <summary>
    /// Gives <paramref name="guard"/> a Bodyguard job on <paramref name="charge"/>.
    /// </summary>
    public void Guard(CharacterId guard, CharacterId charge) => Cold(guard).Jobs.Add(PermaJob.OfCharacter(TaskType.Bodyguard, charge));

    /// <summary>
    /// Orders <paramref name="who"/> east, then north queued.
    /// </summary>
    public void Send(CharacterId who)
    {
        World.GiveOrder(who, TaskType.MoveCusOrdered, point: East);
        World.GiveOrder(who, TaskType.MoveCusOrdered, point: North, queued: true);
    }

    /// <summary>
    /// Gives <paramref name="who"/> move orders as a save's load does: read into its saved orders, which the decision step puts in its second list.
    /// The decision step asks only a character with a squad, so it is given one.
    /// </summary>
    public void Load(CharacterId who, params Vector3[] points)
    {
        var cold = Cold(who);
        if (cold.SquadId < 0)
        {
            int id = World.Squads.Count;
            World.Squads.Add(new Squad { Id = id, TemplateId = "t", Members = { who } });
            cold.SquadId = id;
        }

        cold.SavedOrders = [.. points.Select(p => new SavedOrder(TaskType.MoveCusOrdered, p, Hand.Null, null, null, 0, false))];
    }

    /// <summary>
    /// The move points queued for <paramref name="who"/>.
    /// </summary>
    public Vector3[] Points(CharacterId who) => [.. Cold(who).OrderQueue.Select(o => o.Point)];

    /// <summary>
    /// Puts <paramref name="who"/> in a fight or out of it.
    /// </summary>
    public void Fight(CharacterId who, bool on) => Cold(who).InCombat = on;

    public void Run(int ticks) => World.RunTicks(ticks);

    /// <summary>
    /// The system's contribution to a state hash.
    /// </summary>
    public ulong Hash()
    {
        var hasher = new StateHasher();
        System.Hash(ref hasher);
        return hasher.Value;
    }

    public void Dispose() => World.Dispose();
}
