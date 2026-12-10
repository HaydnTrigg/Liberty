
namespace Liberty.Client;
using static Liberty.Client.tradelane_cpp;

public partial class TradeLane
{
    public TradeLane()
    {
        next = null;
        prev = null;
        side = false;
        active = true;
    }

    protected virtual void Destruct()
    {
        clear();
        effect.Delete();
        ring.Delete();
    }

    public void Delete() => Destruct();

    public void set_active(bool on)
    {
        active = on;
        if (!on && effect.alive())
        {
            effect.stop();
        }
    }

    public TradeLane? next;
    public TradeLane? prev;
    public StdList<uint> ships = new();
    public Watcher<IObjRW> ring = new();
    public bool side;
    public bool active;
    public DistanceFade fade = new();
    public EffectInstance effect = new();
}

public partial class TradeLane
{
    public void clear()
    {
        while (!ships.empty())
        {
            Ship? ship = (Ship?)ObjDB_FindByID(ships.front(), (int)OBJDB_SHIP);
            if (ship != null)
            {
                release(ship);
            }
            ships.pop_front();
        }
        effect.stop();
    }

    public void release(Ship? ship)
    {
        if (ship == Space_GetPlayer())
        {
            ship.laneState.tunnel.stop();
            ship.laneState.flags.tunnelKept = false;
        }
        if (ship.laneState.effect.alive())
        {
            ship.effects.remove(ship.laneState.effect);
        }
        ship.laneState.flags = default;
        ship.laneState.lane = null;
    }

    public bool update(float dt)
    {
        if (ring.get() == null)
        {
            return false;
        }

        Ship? nearest = nearest_ship();

        Vector point = lane_position(ring.get(), side);
        ref readonly Vector position = ref global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>();
        if (nearest != null)
        {
            position = ref nearest.get_position();
            if (!effect.alive() && active)
            {
                Archetype_Client.CliEQTradeLane? arch = get_lane_arch(ring.get());
                basicEffectFactory.create(arch.tlRingActive, ring.get(), ring.get().get_index(),
                    new Transform(get_lane_point(ring.get(), side)), effect);
            }
        }

        float level = fade.update(dt, in point, in position);
        if (ships.empty() && level <= 0.001f)
        {
            return false;
        }
        effect.set_strength(level);
        return true;
    }

    public GameObject? next_ring()
    {
        uint id = 0;
        if (ring.get().traverse_rings(ref id, side) != 0)
        {
            return null;
        }

        float health = 1.0f;
        ring.get().get_status(ref health);
        if (health == 0.0f)
        {
            return null;
        }
        return ObjDB_FindByID(id, (int)OBJDB_SOLAR);
    }

    public void add(Ship? ship)
    {
        ShipLaneState state = ship.laneState;
        if (state.lane != null)
        {
            if (state.lane == this)
            {
                if (state.flags.traveling)
                {
                    travel(ship);
                }
                return;
            }
            remove_from_lane(ship);
        }
        state.lane = this;
        state.flags.splashed = false;
        state.flags.exited = false;
        if (state.flags.traveling)
        {
            travel(ship);
        }
        ships.push_back(ship.get_id());
    }

    public void enter(Ship? ship)
    {
        ShipLaneState state = ship.laneState;
        if (state.flags.entered)
        {
            return;
        }
        state.flags.splashed = true;
        state.flags.entered = true;

        Archetype_Client.CliEQTradeLane? arch = get_lane_arch(ring.get());
        if (ship == Space_GetPlayer() && !arch.tlPlayerEnter.IsEmpty())
        {
            basicEffectFactory.create(arch.tlPlayerEnter, ship, ship.get_index(), Transform.Identity, null);
        }
        else
        {
            basicEffectFactory.create(arch.tlShipEnter, ship, ship.get_index(), Transform.Identity, null);
        }
    }

    public void travel(Ship? ship)
    {
        ShipLaneState state = ship.laneState;
        if (state.flags.travelStarted)
        {
            return;
        }
        state.flags.travelStarted = true;

        Archetype_Client.CliEQTradeLane? arch = get_lane_arch(ring.get());
        if (ship == Space_GetPlayer())
        {
            Matrix3 orientation = ring.get().get_orientation();
            if (!state.flags.laneSide)
            {
                orientation.SetK(-orientation.GetK());
            }
            particleTunnelFactory.create(arch.tlPlayerTravel, ship, -1, new Transform(orientation, ship.get_position()),
                state.tunnel);
        }
        else
        {
            basicEffectFactory.create(arch.tlShipTravel, ship, ship.get_index(), Transform.Identity, state.effect);
        }
    }

    public void splash(Ship? ship)
    {
        if (ship.laneState.flags.splashed)
        {
            return;
        }
        ship.laneState.flags.splashed = true;

        Archetype_Client.CliEQTradeLane? arch = get_lane_arch(ring.get());
        if (ship == Space_GetPlayer() && !arch.tlPlayerSplash.IsEmpty())
        {
            player_camera_effect(ship, arch.tlPlayerSplash);
        }
        else
        {
            Transform transform = new Transform(lane_position(ring.get(), ship.laneState.flags.laneSide));
            basicEffectFactory.create(arch.tlShipSplash, transform, new Vector(0.0f, 0.0f, 0.0f), null);
        }
    }

    public void exit(Ship? ship, bool arrive)
    {
        if (ship.laneState.flags.exited)
        {
            return;
        }
        ship.laneState.flags.splashed = true;
        ship.laneState.flags.exited = true;

        bool player = ship == Space_GetPlayer();
        Archetype_Client.CliEQTradeLane? arch = get_lane_arch(ring.get());
        if (player)
        {
            if (arrive)
            {
                CSolar? solar = CSolar.cast((GameObject?)ring.get());
                if (solar != null)
                {
                    uint name = solar.get_tradelane_space_name();
                    if (name != 0)
                    {
                        ArrivalText_ShowLocation(name);
                    }
                }
            }
            ship.laneState.tunnel.stop();
            ship.laneState.flags.tunnelKept = false;
        }
        if (ship.laneState.effect.alive())
        {
            ship.effects.remove(ship.laneState.effect);
        }

        if (player && !arch.tlPlayerExit.IsEmpty())
        {
            player_camera_effect(ship, arch.tlPlayerExit);
        }
        else
        {
            basicEffectFactory.create(arch.tlShipExit, ship, ship.get_index(), Transform.Identity, null);
        }
    }

    public void disrupt(Ship? ship)
    {
        if (ship.laneState.flags.exited)
        {
            return;
        }

        Archetype_Client.CliEQTradeLane? arch = get_lane_arch(ring.get());
        if (ship == Space_GetPlayer())
        {
            ship.laneState.flags.tunnelKept = false;
            ship.laneState.tunnel.stop();
        }
        if (ship.laneState.effect.alive())
        {
            ship.effects.remove(ship.laneState.effect);
        }

        Solar? solar = (Solar?)(GameObject?)ship.laneState.lane.ring.get();
        if (!solar.ringActive)
        {
            if (ship == Space_GetPlayer() && !arch.tlPlayerDisrupt.IsEmpty())
            {
                player_camera_effect(ship, arch.tlPlayerDisrupt);
            }
            else
            {
                basicEffectFactory.create(arch.tlShipDisrupt, ship, ship.get_index(), Transform.Identity, null);
            }
        }
        else
        {
            exit(ship, false);
        }
        ship.laneState.flags.splashed = true;
        ship.laneState.flags.exited = true;
    }

    public void init(GameObject? @object, bool laneSide)
    {
        active = true;
        ring.CopyFrom(@object);
        side = laneSide;

        Archetype_Client.CliEQTradeLane? arch = get_lane_arch(ring.get());
        fade.level = 0.0f;
        fade.set(0.0f, arch.activationEnd, arch.activationStart);
    }

    public Ship? nearest_ship()
    {
        Ship? nearest = null;
        float nearestDistance = 1.0e7f;
        var it = ships.begin();
        while (it != ships.end())
        {
            var current = it++;
            Ship? ship = (Ship?)ObjDB_FindByID(current.Value, (int)OBJDB_SHIP);
            if (ship == null || ship.laneState.lane != this)
            {
                ships.erase(current);
                continue;
            }

            Archetype_Client.CliEQTradeLane? arch = get_lane_arch(ring.get());
            float distance = (ship.get_position() - ring.get().get_position()).Magnitude();
            float speed = ship.laneState.flags.traveling ? LANE_SPEED : ship.get_velocity().Magnitude();
            float time = NO_TIME;
            if (speed > 1.0f)
            {
                time = distance / speed;
            }

            if (time < arch.secsBeforeEnter)
            {
                enter(ship);
                if (travelOnEnter)
                {
                    travel(ship);
                }
            }

            if (!ship.laneState.flags.traveling)
            {
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = ship;
                }
                continue;
            }

            GameObject? nextRing = next_ring();
            if (nextRing != null)
            {
                if (time < arch.secsBeforeSplash)
                {
                    splash(ship);
                }
            }
            else if (time < arch.secsBeforeExit)
            {
                exit(ship, true);
            }

            bool ringSide = true;
            ring.get().get_ring_side(ship.get_transform(), ref ringSide);
            if (ship.laneState.flags.ringSide != ringSide)
            {
                ships.erase(current);
                ship.laneState.lane = null;
                if (nextRing != null)
                {
                    TradeLane? lane = find_lane(nextRing, side, true);
                    if (ship.laneState.flags.travelStarted && ship == Space_GetPlayer())
                    {
                        ship.laneState.flags.tunnelKept = true;
                    }
                    lane.add(ship);
                }
                else
                {
                    ship.laneState.flags = default;
                }
            }
        }
        return nearest;
    }
}

public partial class CliTradeLaneEquip
{
    public CliTradeLaneEquip(CEquip? equip, GameObject? owner) : base(equip, owner)
    {
        angle = 0.0f;
        speed = 0.0f;
        disabled = 0;
        left.instance = -1;
        right.instance = -1;
        speed = get_lane_arch(this.equip).spinMax;
        find_rings();
        create_effects();
        get_lane_arch(this.equip).load_effects();
    }

    protected override void Destruct()
    {
        get_lane_arch(equip).unload_effects();
        base.Destruct();
    }

    public void find_rings()
    {
        int root = equip.GetOwner().get_index();
        for (int child = DALib.Engine.GetInstanceChildNext(root, global::Liberty.Engine.Scene.EngineFlags.None, global::Liberty.Engine.Scene.SceneEngine.InvalidIndex);
            child != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex; child = DALib.Engine.GetInstanceChildNext(root, global::Liberty.Engine.Scene.EngineFlags.None, child))
        {
            string? name = DALib.Engine.GetInstancePartName(child).Name;
            if (name == null)
            {
                name = "";
            }

            CliTradeLaneEquip.RingAnimation? ring;
            CliTradeLaneEquip.RingAnimation? other;
            if (string.CompareOrdinal(name, "TLR_Right") == 0)
            {
                ring = right;
                other = left;
            }
            else if (string.CompareOrdinal(name, "TLR_Left") == 0)
            {
                ring = left;
                other = right;
            }
            else
            {
                continue;
            }

            ring.instance = child;
            ring.equip = this;
            if (other.instance != -1)
            {
                break;
            }
        }
    }

    public void create_effects()
    {
        GameObject? @object = owner;
        int index = @object.get_index();
        Archetype_Client.CliEQTradeLane? arch = get_lane_arch(equip);

        int part = 0;
        global::Liberty.Engine.Scene.HardpointInfo info = default;
        EffectArch? effect = EffectArch_Find(arch.tlRingTube.id);
        if (effect != null)
        {
            if (FindHardpoint_PS(index, HP_RIGHT_LANE, ref part, ref info))
            {
                Transform transform = new Transform(info.Orientation, info.Point);
                basicEffectFactory.create(effect, @object, index, transform, null);
            }
            if (FindHardpoint_PS(index, HP_LEFT_LANE, ref part, ref info))
            {
                Transform transform = new Transform(info.Orientation, info.Point);
                basicEffectFactory.create(effect, @object, index, transform, null);
            }
        }

        effect = EffectArch_Find(arch.tlRingShield.id);
        if (effect != null && FindHardpoint_PS(index, "HpShield01", ref part, ref info))
        {
            Transform transform = new Transform(info.Orientation, info.Point);
            basicEffectFactory.create(effect, @object, index, transform, null);
        }
    }

    public override bool update(float dt)
    {
        if (GetConfigOption((int)CONFIG_TRADE_LANES) == 0)
        {
            return true;
        }

        Archetype_Client.CliEQTradeLane? arch = get_lane_arch(equip);
        if (disabled == 0)
        {
            speed += dt * arch.spinAccel;
            if (speed > arch.spinMax)
            {
                speed = arch.spinMax;
            }
        }
        else
        {
            speed -= dt * arch.spinAccel;
            if (speed < 0.0f)
            {
                speed = 0.0f;
            }
        }

        angle += dt * speed;
        while (angle > 360.0f)
        {
            angle -= 360.0f;
        }

        if (left.instance != -1)
        {
            AnimDB.Add(left);
        }
        if (right.instance != -1)
        {
            AnimDB.Add(right);
        }
        return true;
    }
}

public partial class CliTradeLaneEquip
{
    public partial class RingAnimation
    {
        public override void Update(float dt)
        {
            float angle = equip.angle * MathConstants.DegreesToRadians;
            DALib.Engine.SetJointState(GetInstance(), global::Liberty.Engine.Scene.JointStateType.Basic, new global::System.ReadOnlySpan<float>(in angle));
        }
    }
}

public static partial class Globals
{
    public static void Tradelane_Update(float dt, global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        GameObject? player = Space_GetPlayer();
        if (player != null)
        {
            CShip? cship = CShip.cast(player);
            if (cship != null && !cship.is_using_tradelane())
            {
                Ship? ship = (Ship?)player;
                if (ship.laneState.flags.traveling)
                {
                    remove_from_lane(ship);
                    ship.laneState.effect.stop();
                    ship.laneState.tunnel.stop();
                }
            }
        }

        update_lanes(dt);
    }

    public static void Tradelane_ReleaseAll()
    {
        TradeLane? lane;
        while ((lane = lanes.head) != null)
        {
            lanes.remove(lane);
            lane.Delete();
        }
        while ((lane = freeLanes.head) != null)
        {
            freeLanes.remove(lane);
            lane.Delete();
        }
    }

    public static bool Tradelane_StartTravel(GameObject? ring1, GameObject? ring2, GameObject? @object, bool entered)
    {
        bool forward = true;
        uint next = 0;
        bool found = ring1.traverse_rings(ref next, forward) >= 0 && next == ring2.get_id();
        if (!found)
        {
            forward = false;
            found = ring1.traverse_rings(ref next, forward) >= 0 && next == ring2.get_id();
            if (!found)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : ERROR:General:%s", "Lancer/space/tradelane.cpp", 810,
                    "server passed non-contigious ring information.... start tradlane command ignored");
                return false;
            }
        }

        GameObject? ring = entered ? ring2 : ring1;
        TradeLane? lane = find_lane(ring, forward, true);
        Ship? ship = (Ship?)@object;
        if (ship.laneState.lane != null && ship.laneState.lane != lane)
        {
            remove_from_lane(ship);
        }

        bool side = false;
        ring2.get_ring_side(ship.get_transform(), ref side);
        ship.laneState.flags.ringSide = side;
        ship.laneState.flags.traveling = true;
        ship.laneState.flags.laneSide = lane.side;
        if (entered)
        {
            ship.laneState.flags.entered = true;
        }
        lane.add(ship);
        return true;
    }

    public static void Tradelane_StopTravel(GameObject? ship)
    {
        remove_from_lane(ship);
    }

    public static void Tradelane_ActivateRing(Solar? ring, uint shipID, byte activate)
    {
        Ship? ship = (Ship?)ObjDB_FindByID(shipID, (int)OBJDB_SHIP);
        if (ship == null)
        {
            return;
        }

        if (activate == 0)
        {
            TradeLane? lane1 = remove_from_lane(ship);
            if (lane1 != null)
            {
                lane1.update(0.0f);
            }
            return;
        }

        if (ship.laneState.lane != null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/tradelane.cpp", 861,
                "tradelane activate: server activating a tradelane twice for the same ship. ignoring. ");
            TradeLane? lane2 = remove_from_lane(ship);
            if (lane2 != null)
            {
                lane2.update(0.0f);
            }
        }

        bool side = false;
        if (ring.get_lane_direction(ship.get_transform(), ref side) != 0)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/tradelane.cpp", 872,
                " couldnt find lane direction for activation effect. ignoring. ");
            return;
        }

        TradeLane? lane = find_lane(ring, side, true);
        if (lane != null)
        {
            lane.add(ship);
        }
    }

    public static bool Tradelane_SetRingState(Solar? ring, byte state)
    {
        CliTradeLaneEquip? equip = find_lane_equip(ring);
        if (state == 0)
        {
            equip.disabled++;
        }
        else
        {
            equip.disabled--;
        }
        if (equip.disabled != 0)
        {
            equip.owner.effects.clear(EFT_LANE_TUBE);
        }
        else
        {
            equip.create_effects();
        }

        bool active = equip.disabled == 0;
        set_lane_active(ring, true, active);
        set_lane_active(ring, false, active);
        return active;
    }
}

internal static partial class tradelane_cpp
{
    internal const float LANE_SPEED = 2500.0f;
    internal const float NO_TIME = 100.0f;
    internal static readonly string? HP_RIGHT_LANE = "HpRightLane";
    internal static readonly string? HP_LEFT_LANE = "HpLeftLane";

    public partial class ParticleTunnel : ParticleEffect
    {
        public ParticleTunnel() : base(0)
        {
        }

        public override bool update_visibility(float seconds, global::Liberty.Engine.Cameras.IRenderCamera? camera)
        {
            shown = Space_GetFirstPersonCamera() == camera || Space_GetThirdPersonCamera() == camera ||
                Space_GetTurretCamera() == camera;
            return shown;
        }

        public override bool update(float seconds, global::Liberty.Engine.Cameras.IRenderCamera? camera)
        {
            Transform world = default;
            get_world_transform(ref world);
            transform = new Transform(world.Orientation, camera.Position);
            return base.update(seconds, camera);
        }
    }

    public partial class particle_tunnel_factory : CreateEffectFactory
    {
        public override Effect? create_effect()
        {
            return new ParticleTunnel();
        }

        public override Sound.Source? create_sound()
        {
            return new Sound.Source(1);
        }

        public override GameLight? create_light()
        {
            return new GameLight();
        }
    }

    internal static particle_tunnel_factory particleTunnelFactory = new();

    internal static Archetype_Client.CliEQTradeLane? get_lane_arch(IObjRW? ring)
    {
        CEquip? equip = CSolar.cast((GameObject?)ring).equipManager.FindFirst(
            CEquip.TRADE_LANE_EQUIP_TYPE);
        if (equip == null || equip.EquipArch() == null)
        {
            return null;
        }
        return (Archetype_Client.CliEQTradeLane?)equip.EquipArch().cliObj;
    }

    internal static Archetype_Client.CliEQTradeLane? get_lane_arch(CEquip? equip)
    {
        return (Archetype_Client.CliEQTradeLane?)equip.EquipArch().cliObj;
    }

    internal static Vector get_lane_point_right;

    internal static Vector get_lane_point_left;

    internal static bool get_lane_point_found = false;

    internal static Vector get_lane_point(IObjRW? ring, bool side)
    {
        if (!get_lane_point_found)
        {
            get_lane_point_found = true;
            int part = 0;
            global::Liberty.Engine.Scene.HardpointInfo info = default;
            FindHardpoint_PS(ring.get_index(), HP_RIGHT_LANE, ref part, ref info);
            get_lane_point_right = info.Point;
            FindHardpoint_PS(ring.get_index(), HP_LEFT_LANE, ref part, ref info);
            get_lane_point_left = info.Point;
        }
        return side ? get_lane_point_right : get_lane_point_left;
    }

    internal static Vector lane_position(IObjRW? ring, bool side)
    {
        return ring.get_transform() * get_lane_point(ring, side);
    }

    internal static void player_camera_effect(Ship? ship, in ID_String name)
    {
        float radius = 0;
        Vector center = default;
        ship.get_physical_radius(ref radius, ref center);
        cameraEffectFactory.create(name, new Transform(new Vector(0.0f, 0.0f, -radius)), new Vector(0.0f, 0.0f, 0.0f), null);
    }

    internal static readonly bool travelOnEnter = false;

    public partial class LaneList
    {
        public TradeLane? following(TradeLane? lane)
        {
            return lane == null ? head : lane.next;
        }

        public void remove(TradeLane? lane)
        {
            if (lane.prev == null)
            {
                head = lane.next;
            }
            else
            {
                lane.prev.next = lane.next;
            }
            if (lane.next == null)
            {
                tail = lane.prev;
            }
            else
            {
                lane.next.prev = lane.prev;
            }
            count--;
        }

        public void insert(TradeLane? lane, TradeLane? before)
        {
            TradeLane? after;
            if (before == null)
            {
                after = tail;
                tail = lane;
            }
            else
            {
                after = before.prev;
                before.prev = lane;
            }
            if (after == null)
            {
                head = lane;
            }
            else
            {
                after.next = lane;
            }
            lane.next = before;
            lane.prev = after;
            count++;
        }

        public TradeLane? head;
        public TradeLane? tail;
        public int count = 0;
    }

    internal static LaneList lanes = new();
    internal static LaneList freeLanes = new();

    internal static TradeLane? find_lane(GameObject? ring, bool side, bool create)
    {
        TradeLane? lane = null;
        if (!CSolar.cast(ring).is_lane_ring())
        {
            return null;
        }

        while ((lane = lanes.following(lane)) != null)
        {
            if (lane.ring.get() == ring && lane.side == side)
            {
                break;
            }
        }

        if (lane == null && create)
        {
            if (freeLanes.count == 0)
            {
                lane = new TradeLane();
            }
            else
            {
                lane = freeLanes.head;
                freeLanes.remove(lane);
            }
            lane.init(ring, side);
            lanes.insert(lane, lanes.head);
        }
        return lane;
    }

    internal static TradeLane? remove_from_lane(GameObject? @object)
    {
        Ship? ship = (Ship?)@object;
        TradeLane? lane = ship.laneState.lane;
        if (lane == null)
        {
            return null;
        }

        uint id = ship.get_id();
        for (var it = lane.ships.begin(); it != lane.ships.end(); ++it)
        {
            if (it.Value == id)
            {
                if (ship.laneState.flags.traveling && lane.ring.get() != null)
                {
                    lane.disrupt(ship);
                }
                lane.release(ship);
                lane.ships.erase(it);
                return lane;
            }
        }
        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : ERROR:General:%s", "Lancer/space/tradelane.cpp", 369,
            "bad things (tm)");
        return null;
    }

    internal static void update_lanes(float dt)
    {
        TradeLane? lane = lanes.head;
        while (lane != null)
        {
            TradeLane? next = lane.next;
            if (!lane.update(dt))
            {
                lanes.remove(lane);
                freeLanes.insert(lane, null);
                lane.clear();
            }
            lane = next;
        }
    }

    internal static CliTradeLaneEquip? find_lane_equip(Solar? ring)
    {
        foreach (ClientEquip? equip in ring.equipment)
        {
            if (CETradeLaneEquip.cast(equip.equip) != null)
            {
                return (CliTradeLaneEquip)equip;
            }
        }
        return null;
    }

    internal static void set_lane_active(Solar? ring, bool side, bool active)
    {
        TradeLane? lane = find_lane(ring, side, false);
        if (lane != null)
        {
            lane.set_active(active);
        }
    }
}
