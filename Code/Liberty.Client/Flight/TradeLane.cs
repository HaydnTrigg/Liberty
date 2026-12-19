using System;
using System.Collections.Generic;
using Liberty.Client.Common;
using Liberty.Client.Screens;
using Liberty.Engine.Cameras;
using Liberty.Engine.Scene;
using Liberty.Game.Common.Ai;

namespace Liberty.Client.Flight;

public class TradeLane
{
    public TradeLane() => Active = true;

    public virtual void Delete()
    {
        Clear();
        ActiveEffect.Delete();
        Ring.Delete();
    }

    private SpaceObject RequiredRing => Ring.Get() ?? throw new InvalidOperationException("The lane's ring is gone.");

    public void SetActive(bool active)
    {
        Active = active;
        if (!active && ActiveEffect.Alive())
        {
            ActiveEffect.Stop();
        }
    }

    public TradeLane? Next;
    public TradeLane? Previous;
    public readonly LinkedList<ObjectId> Ships = [];
    public readonly Watcher<SpaceObject> Ring = new();
    public bool Side;
    public bool Active;
    public DistanceFade Fade = new();
    public readonly EffectInstance ActiveEffect = new();

    internal const float LaneSpeed = 2500.0f;
    internal const float SecondsToRingWhenStill = 100.0f;

    public class ParticleTunnel : ParticleEffect
    {
        public ParticleTunnel() : base(EffectType.None)
        {
        }

        public override bool UpdateVisibility(float seconds, IRenderCamera camera)
        {
            Shown = Space.GetFirstPersonCamera() == camera || Space.GetThirdPersonCamera() == camera ||
                Space.GetTurretCamera() == camera;
            return Shown;
        }

        public override bool Update(float seconds, IRenderCamera camera)
        {
            Transform world = default;
            GetWorldTransform(ref world);
            Transform = new Transform(world.Orientation, camera.Position);
            return base.Update(seconds, camera);
        }
    }

    internal static readonly CreateEffectFactory s_particleTunnelFactory = new(() => new ParticleTunnel(), () => new Sound.Source(true));

    internal static Vector GetLanePoint(SpaceObject ring, bool side)
    {
        if (!s_lanePointsFound)
        {
            s_lanePointsFound = true;
            EngineInstance? part = null;
            HardpointInfo hardpoint = default;
            Hierarchy.FindHardpointInParentSpace(ring.GetInstance(), s_rightLaneHardpoint, ref part, ref hardpoint);
            s_rightLanePoint = hardpoint.Point;
            Hierarchy.FindHardpointInParentSpace(ring.GetInstance(), s_leftLaneHardpoint, ref part, ref hardpoint);
            s_leftLanePoint = hardpoint.Point;
        }
        return side ? s_rightLanePoint : s_leftLanePoint;
    }

    internal static Vector LanePosition(SpaceObject ring, bool side) => ring.GetTransform() * GetLanePoint(ring, side);

    internal static void PlayerCameraEffect(ClientShip ship, in IdString name)
    {
        float radius = 0;
        Vector center = default;
        ship.GetPhysicalRadius(ref radius, ref center);
        CreateEffectFactory.Camera.Create(name, new Transform(new Vector(0.0f, 0.0f, -radius)), new Vector(0.0f, 0.0f, 0.0f), null);
    }

    public class LaneList
    {
        public TradeLane? Following(TradeLane? lane) => lane == null ? Head : lane.Next;

        public void Remove(TradeLane lane)
        {
            if (lane.Previous == null)
            {
                Head = lane.Next;
            }
            else
            {
                lane.Previous.Next = lane.Next;
            }
            if (lane.Next == null)
            {
                Tail = lane.Previous;
            }
            else
            {
                lane.Next.Previous = lane.Previous;
            }
            Count--;
        }

        public void Insert(TradeLane lane, TradeLane? before)
        {
            TradeLane? after;
            if (before == null)
            {
                after = Tail;
                Tail = lane;
            }
            else
            {
                after = before.Previous;
                before.Previous = lane;
            }
            if (after == null)
            {
                Head = lane;
            }
            else
            {
                after.Next = lane;
            }
            lane.Next = before;
            lane.Previous = after;
            Count++;
        }

        public TradeLane? Head;
        public TradeLane? Tail;
        public int Count;
    }

    internal static readonly LaneList s_lanes = new();
    internal static readonly LaneList s_freeLanes = new();

    internal static TradeLane? FindLane(ClientGameObject ring, bool side, bool create)
    {
        TradeLane? lane = null;
        if (!ring.RequireCommonObject<Solar>().IsLaneRing())
        {
            return null;
        }

        while ((lane = s_lanes.Following(lane)) != null)
        {
            if (lane.Ring.Get() == ring && lane.Side == side)
            {
                break;
            }
        }

        if (lane == null && create)
        {
            if (s_freeLanes.Count == 0)
            {
                lane = new TradeLane();
            }
            else
            {
                lane = Require(s_freeLanes.Head);
                s_freeLanes.Remove(lane);
            }
            lane.Init(ring, side);
            s_lanes.Insert(lane, s_lanes.Head);
        }
        return lane;
    }

    private static TradeLane RequireLane(ClientGameObject ring, bool side) =>
        FindLane(ring, side, true) ?? throw new InvalidOperationException("The object is no lane ring.");

    internal static TradeLane? RemoveFromLane(ClientGameObject @object)
    {
        ClientShip ship = (ClientShip)@object;
        if (ship.LaneState.Lane is not { } lane)
        {
            return null;
        }

        ObjectId id = ship.GetId();
        if (lane.Ships.Find(id) is { } node)
        {
            if (ship.LaneState.Progress.Traveling && lane.Ring.Get() != null)
            {
                lane.Disrupt(ship);
            }
            lane.Release(ship);
            lane.Ships.Remove(node);
            return lane;
        }
        Log.Error("LaneList.RemoveFromLane: the ship is on no lane");
        return null;
    }

    internal static void UpdateLanes(float delta)
    {
        TradeLane? lane = s_lanes.Head;
        while (lane != null)
        {
            TradeLane? next = lane.Next;
            if (!lane.Update(delta))
            {
                s_lanes.Remove(lane);
                s_freeLanes.Insert(lane, null);
                lane.Clear();
            }
            lane = next;
        }
    }

    internal static ClientTradeLaneEquip FindLaneEquip(ClientSolar ring)
    {
        foreach (ClientEquip clientEquipment in ring.ClientEquipment)
        {
            if (TradeLaneEquip.Cast(clientEquipment.Equipment) != null)
            {
                return (ClientTradeLaneEquip)clientEquipment;
            }
        }
        throw new InvalidOperationException("The ring has no trade lane equipment.");
    }

    internal static void SetLaneActive(ClientSolar ring, bool side, bool active) => FindLane(ring, side, false)?.SetActive(active);

    internal static readonly string? s_rightLaneHardpoint = "HpRightLane";
    internal static readonly string? s_leftLaneHardpoint = "HpLeftLane";

    internal static ArchetypeClient.TradeLane GetLaneArchetype(SpaceObject ring) =>
        GetLaneArchetype(ring.RequireCommonObject<Solar>().EquipManager.FindFirst(EquipType.TradeLaneEquip));

    internal static ArchetypeClient.TradeLane GetLaneArchetype(Equip? equipment) =>
        (ArchetypeClient.TradeLane?)equipment?.GetArchetype().ClientObject ??
            throw new InvalidOperationException("There is no trade lane equipment with a client archetype.");

    internal static Vector s_rightLanePoint;

    internal static Vector s_leftLanePoint;

    internal static bool s_lanePointsFound;

    public static void UpdateAll(float delta)
    {
        if (Space.GetPlayer() is { } player)
        {
            Ship? commonShip = Ship.Cast(player);
            if (commonShip != null && !commonShip.IsUsingTradelane())
            {
                ClientShip ship = (ClientShip)player;
                if (ship.LaneState.Progress.Traveling)
                {
                    TradeLane.RemoveFromLane(ship);
                    ship.LaneState.LaneEffect.Stop();
                    ship.LaneState.TunnelEffect.Stop();
                }
            }
        }

        TradeLane.UpdateLanes(delta);
    }

    public static void ReleaseAll()
    {
        TradeLane? lane;
        while ((lane = TradeLane.s_lanes.Head) != null)
        {
            TradeLane.s_lanes.Remove(lane);
            lane.Delete();
        }
        while ((lane = TradeLane.s_freeLanes.Head) != null)
        {
            TradeLane.s_freeLanes.Remove(lane);
            lane.Delete();
        }
    }

    public static void StartTravel(ClientGameObject? entranceRing, ClientGameObject? exitRing, ClientGameObject @object, bool entered)
    {
        ArgumentNullException.ThrowIfNull(entranceRing);
        ArgumentNullException.ThrowIfNull(exitRing);
        bool forward = true;
        ObjectId next = ObjectId.None;
        bool found = entranceRing.TraverseRings(ref next, forward) >= ObjectResult.Ok && next == exitRing.GetId();
        if (!found)
        {
            forward = false;
            found = entranceRing.TraverseRings(ref next, forward) >= ObjectResult.Ok && next == exitRing.GetId();
            if (!found)
            {
                Log.Error("server passed non-contigious ring information.... start tradlane command ignored");
                return;
            }
        }

        ClientGameObject ring = entered ? exitRing : entranceRing;
        TradeLane lane = TradeLane.RequireLane(ring, forward);
        ClientShip ship = (ClientShip)@object;
        if (ship.LaneState.Lane != null && ship.LaneState.Lane != lane)
        {
            TradeLane.RemoveFromLane(ship);
        }

        bool side = false;
        exitRing.GetRingSide(ship.GetTransform(), ref side);
        ship.LaneState.Progress.RingSide = side;
        ship.LaneState.Progress.Traveling = true;
        ship.LaneState.Progress.LaneSide = lane.Side;
        if (entered)
        {
            ship.LaneState.Progress.Entered = true;
        }
        lane.Add(ship);
    }

    public static void StopTravel(ClientGameObject ship) => TradeLane.RemoveFromLane(ship);

    public static void ActivateRing(ClientSolar ring, ObjectId shipId, bool activate)
    {
        if ((ClientShip?)ObjectDatabase.FindById(shipId, ObjectKind.Ship) is not { } ship)
        {
            return;
        }

        if (!activate)
        {
            TradeLane.RemoveFromLane(ship)?.Update(0.0f);
            return;
        }

        if (ship.LaneState.Lane != null)
        {
            Log.Warning("tradelane activate: server activating a tradelane twice for the same ship. ignoring. ");
            TradeLane.RemoveFromLane(ship)?.Update(0.0f);
        }

        bool side = false;
        if (ring.GetLaneDirection(ship.GetTransform(), ref side) != ObjectResult.Ok)
        {
            Log.Warning(" couldnt find lane direction for activation effect. ignoring. ");
            return;
        }

        TradeLane.FindLane(ring, side, true)?.Add(ship);
    }

    public static bool SetRingState(ClientSolar ring, bool enable)
    {
        ClientTradeLaneEquip? laneEquipment = TradeLane.FindLaneEquip(ring);
        if (!enable)
        {
            laneEquipment.DisableCount++;
        }
        else
        {
            laneEquipment.DisableCount--;
        }
        if (laneEquipment.DisableCount != 0)
        {
            laneEquipment.Owner.Effects.Clear(EffectType.LaneTube);
        }
        else
        {
            laneEquipment.CreateEffects();
        }

        bool active = laneEquipment.DisableCount == 0;
        TradeLane.SetLaneActive(ring, true, active);
        TradeLane.SetLaneActive(ring, false, active);
        return active;
    }

    public void Clear()
    {
        while (Ships.First != null)
        {
            if ((ClientShip?)ObjectDatabase.FindById(Ships.First.Value, ObjectKind.Ship) is { } ship)
            {
                Release(ship);
            }
            Ships.RemoveFirst();
        }
        ActiveEffect.Stop();
    }

    public void Release(ClientShip ship)
    {
        if (ship == Space.GetPlayer())
        {
            ship.LaneState.TunnelEffect.Stop();
        }
        if (ship.LaneState.LaneEffect.Alive())
        {
            ship.Effects.Remove(ship.LaneState.LaneEffect);
        }
        ship.LaneState.Progress = default;
        ship.LaneState.Lane = null;
    }

    public bool Update(float delta)
    {
        if (Ring.Get() == null)
        {
            return false;
        }

        ClientShip? nearest = UpdateShips();

        Vector point = LanePosition(RequiredRing, Side);
        if (nearest != null)
        {
            if (!ActiveEffect.Alive() && Active)
            {
                ArchetypeClient.TradeLane archetype = GetLaneArchetype(RequiredRing);
                CreateEffectFactory.Basic.Create(archetype.RingActive, RequiredRing, RequiredRing.GetInstance(),
                    new Transform(GetLanePoint(RequiredRing, Side)), ActiveEffect);
            }
        }

        float level = Fade.Update(delta, in point, nearest?.GetPosition());
        if (Ships.Count == 0 && level <= 0.001f)
        {
            return false;
        }
        ActiveEffect.SetStrength(level);
        return true;
    }

    public ClientGameObject? NextRing()
    {
        ObjectId id = ObjectId.None;
        if (RequiredRing.TraverseRings(ref id, Side) != ObjectResult.Ok)
        {
            return null;
        }

        float health = 1.0f;
        RequiredRing.GetStatus(ref health);
        if (health == 0.0f)
        {
            return null;
        }
        return ObjectDatabase.FindById(id, ObjectKind.Solar);
    }

    public void Add(ClientShip ship)
    {
        ShipLaneState state = ship.LaneState;
        if (state.Lane != null)
        {
            if (state.Lane == this)
            {
                if (state.Progress.Traveling)
                {
                    Travel(ship);
                }
                return;
            }
            RemoveFromLane(ship);
        }
        state.Lane = this;
        state.Progress.Splashed = false;
        state.Progress.Exited = false;
        if (state.Progress.Traveling)
        {
            Travel(ship);
        }
        Ships.AddLast(ship.GetId());
    }

    public void Enter(ClientShip ship)
    {
        ShipLaneState state = ship.LaneState;
        if (state.Progress.Entered)
        {
            return;
        }
        state.Progress.Splashed = true;
        state.Progress.Entered = true;

        ArchetypeClient.TradeLane archetype = GetLaneArchetype(RequiredRing);
        if (ship == Space.GetPlayer() && !archetype.PlayerEnter.IsEmpty())
        {
            CreateEffectFactory.Basic.Create(archetype.PlayerEnter, ship, ship.GetInstance(), Transform.Identity, null);
        }
        else
        {
            CreateEffectFactory.Basic.Create(archetype.ShipEnter, ship, ship.GetInstance(), Transform.Identity, null);
        }
    }

    public void Travel(ClientShip ship)
    {
        ShipLaneState state = ship.LaneState;
        if (state.Progress.TravelStarted)
        {
            return;
        }
        state.Progress.TravelStarted = true;

        ArchetypeClient.TradeLane archetype = GetLaneArchetype(RequiredRing);
        if (ship == Space.GetPlayer())
        {
            Matrix3 orientation = RequiredRing.GetOrientation();
            if (!state.Progress.LaneSide)
            {
                orientation.SetK(-orientation.GetK());
            }
            s_particleTunnelFactory.Create(archetype.PlayerTravel, ship, null, new Transform(orientation, ship.GetPosition()),
                state.TunnelEffect);
        }
        else
        {
            CreateEffectFactory.Basic.Create(archetype.ShipTravel, ship, ship.GetInstance(), Transform.Identity, state.LaneEffect);
        }
    }

    public void Splash(ClientShip ship)
    {
        if (ship.LaneState.Progress.Splashed)
        {
            return;
        }
        ship.LaneState.Progress.Splashed = true;

        ArchetypeClient.TradeLane archetype = GetLaneArchetype(RequiredRing);
        if (ship == Space.GetPlayer() && !archetype.PlayerSplash.IsEmpty())
        {
            PlayerCameraEffect(ship, archetype.PlayerSplash);
        }
        else
        {
            Transform transform = new Transform(LanePosition(RequiredRing, ship.LaneState.Progress.LaneSide));
            CreateEffectFactory.Basic.Create(archetype.ShipSplash, transform, new Vector(0.0f, 0.0f, 0.0f), null);
        }
    }

    public void Exit(ClientShip ship, bool arrive)
    {
        if (ship.LaneState.Progress.Exited)
        {
            return;
        }
        ship.LaneState.Progress.Splashed = true;
        ship.LaneState.Progress.Exited = true;

        bool player = ship == Space.GetPlayer();
        ArchetypeClient.TradeLane archetype = GetLaneArchetype(RequiredRing);
        if (player)
        {
            if (arrive)
            {
                if (Solar.Cast((ClientGameObject?)Ring.Get()) is { } solar)
                {
                    StringId name = solar.TradelaneSpaceName;
                    if (name != StringId.None)
                    {
                        NeuroNetArrivalText.ShowArrivalLocation(name);
                    }
                }
            }
            ship.LaneState.TunnelEffect.Stop();
        }
        if (ship.LaneState.LaneEffect.Alive())
        {
            ship.Effects.Remove(ship.LaneState.LaneEffect);
        }

        if (player && !archetype.PlayerExit.IsEmpty())
        {
            PlayerCameraEffect(ship, archetype.PlayerExit);
        }
        else
        {
            CreateEffectFactory.Basic.Create(archetype.ShipExit, ship, ship.GetInstance(), Transform.Identity, null);
        }
    }

    public void Disrupt(ClientShip ship)
    {
        if (ship.LaneState.Progress.Exited)
        {
            return;
        }

        ArchetypeClient.TradeLane archetype = GetLaneArchetype(RequiredRing);
        if (ship == Space.GetPlayer())
        {
            ship.LaneState.TunnelEffect.Stop();
        }
        if (ship.LaneState.LaneEffect.Alive())
        {
            ship.Effects.Remove(ship.LaneState.LaneEffect);
        }

        ClientSolar solar = (ClientSolar)Require(ship.LaneState.Lane).RequiredRing;
        if (!solar.RingActive)
        {
            if (ship == Space.GetPlayer() && !archetype.PlayerDisrupt.IsEmpty())
            {
                PlayerCameraEffect(ship, archetype.PlayerDisrupt);
            }
            else
            {
                CreateEffectFactory.Basic.Create(archetype.ShipDisrupt, ship, ship.GetInstance(), Transform.Identity, null);
            }
        }
        else
        {
            Exit(ship, false);
        }
        ship.LaneState.Progress.Splashed = true;
        ship.LaneState.Progress.Exited = true;
    }

    public void Init(ClientGameObject ring, bool laneSide)
    {
        Active = true;
        Ring.CopyFrom(ring);
        Side = laneSide;

        ArchetypeClient.TradeLane archetype = GetLaneArchetype(RequiredRing);
        Fade.Level = 0.0f;
        Fade.Set(0.0f, archetype.ActivationEnd, archetype.ActivationStart);
    }

    public ClientShip? UpdateShips()
    {
        ClientShip? nearest = null;
        float nearestDistance = 1.0e7f;
        for (LinkedListNode<ObjectId>? node = Ships.First; node != null;)
        {
            LinkedListNode<ObjectId> current = node;
            node = node.Next;
            ClientShip? ship = (ClientShip?)ObjectDatabase.FindById(current.Value, ObjectKind.Ship);
            if (ship == null || ship.LaneState.Lane != this)
            {
                Ships.Remove(current);
                continue;
            }

            ArchetypeClient.TradeLane archetype = GetLaneArchetype(RequiredRing);
            float distance = (ship.GetPosition() - RequiredRing.GetPosition()).Magnitude();
            float speed = ship.LaneState.Progress.Traveling ? LaneSpeed : ship.GetVelocity().Magnitude();
            float secondsToRing = SecondsToRingWhenStill;
            if (speed > 1.0f)
            {
                secondsToRing = distance / speed;
            }

            if (secondsToRing < archetype.SecondsBeforeEnter)
            {
                Enter(ship);
            }

            if (!ship.LaneState.Progress.Traveling)
            {
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = ship;
                }
                continue;
            }

            ClientGameObject? nextRing = NextRing();
            if (nextRing != null)
            {
                if (secondsToRing < archetype.SecondsBeforeSplash)
                {
                    Splash(ship);
                }
            }
            else if (secondsToRing < archetype.SecondsBeforeExit)
            {
                Exit(ship, true);
            }

            bool ringSide = true;
            RequiredRing.GetRingSide(ship.GetTransform(), ref ringSide);
            if (ship.LaneState.Progress.RingSide != ringSide)
            {
                Ships.Remove(current);
                ship.LaneState.Lane = null;
                if (nextRing != null)
                {
                    TradeLane lane = RequireLane(nextRing, Side);
                    lane.Add(ship);
                }
                else
                {
                    ship.LaneState.Progress = default;
                }
            }
        }
        return nearest;
    }
}
