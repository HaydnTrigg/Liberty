
namespace Liberty.Game.Content;
using static Liberty.Game.Content.Handlers_cpp;

public static partial class Globals
{
    public static GcsHandler? GetGcsHandler(int kind)
    {
        StdMap<int, GcsHandler?>.Iterator it = s_handlers.find(kind);
        if (it != s_handlers.end())
        {
            return it.Value.second;
        }

        GcsHandler handler;
        switch (kind)
        {
            case 0:
                handler = new GcsPhantomHandler();
                break;

            case 1:
                handler = new GcsCombatHandler();
                break;

            case 2:
                handler = new GcsChatterHandler();
                break;

            default:
                return null;
        }

        s_handlers[kind] = handler;
        return handler;
    }
}

public partial class GcsHandlerList
{
    protected virtual void Destruct()
    {
        foreach (GcsHandler? handler in handlers)
        {
            handler.Delete();
        }
    }

    public void Delete() => Destruct();

    public void add(int kind)
    {
        handlers.push_back(GetGcsHandler(kind));
    }

    public virtual void receive(int message, object? data)
    {
        if (message != (int)CONTROLLER_MSG_HAIL)
        {
            foreach (GcsHandler? handler in handlers)
            {
                handler.handle(message, data);
            }
            return;
        }

        HailMessage hail = (HailMessage)data;
        GcsPlayerHailEvent @event = new(GetSystemInfo(hail.system));
        @event.player = FindPlayerByShip(hail.ship);
        @event.npc = @event.system.find_npc_ship(hail.target);
        if (@event.player != null && @event.npc != null)
        {
            GcsManager.instance.handle(@event);
        }
    }
}

public partial class GcsPhantomHandler
{
    protected override void Destruct()
    {
        remove_phantoms(ALL_OBJECTS);
        base.Destruct();
    }

    public void add(uint ship, long phantom, int seconds)
    {
        pending.push_back(new StdPair<long, uint>(phantom, ship));

        Pub.Controller.TimerExpired expired = new(s_hail_timer);
        expired.data = pending.back();
        Pub.SetTimer(g_space_support_id, expired, (float)seconds);
    }

    public override void handle(int message, object? data)
    {
        switch (message)
        {
            case (int)CONTROLLER_MSG_TIMER_EXPIRED:
                if (((Pub.Controller.TimerExpired)data).id == s_hail_timer)
                {
                    pending.pop_front();
                }
                break;

            case (int)CONTROLLER_MSG_PHANTOM_ENTER:
            {
                PhantomMessage enter = (PhantomMessage)data;
                StdMap<uint, StdMap<object?, uint>>.Iterator system = phantoms.find(enter.system);
                if (system == phantoms.end() || is_pending(enter.@object, ObjectSerial.Of(enter.phantom)))
                {
                    break;
                }

                StdMap<object?, uint>.Iterator station = system.Value.second.find(enter.phantom);
                if (station == system.Value.second.end())
                {
                    break;
                }

                add(enter.@object, ObjectSerial.Of(enter.phantom), HAIL_SECONDS);

                GcsStationHailEvent @event = new(GetSystemInfo(enter.system));
                NpcShip? npc = @event.system.find_npc_ship(enter.@object);
                if (npc != null && IsFormationLeader(npc) && npc.is_space_pop())
                {
                    @event.sender = station.Value.second;
                    @event.receiver = enter.@object;
                    GcsManager.instance.handle(@event);
                }
            }
            break;

            case (int)CONTROLLER_MSG_SYSTEM_LOADED:
                create_phantoms((uint)data);
                break;

            case (int)CONTROLLER_MSG_SYSTEM_UNLOADED:
                remove_phantoms((uint)data);
                break;
        }
    }

    public void create_phantoms(uint system)
    {
        const uint types = OBJ_STATION | OBJ_CAPITAL;
        global::System.Span<uint> objects = stackalloc uint[64];
        uint count = 0;
        Pub.System.ScanObjects(system, objects, 64, new Vector(0.0f, 0.0f, 0.0f), -1.0f, types, ref count);

        for (uint i = 0; i < count; i++)
        {
            uint type = 0;
            Pub.SpaceObj.GetType(objects[(int)i], ref type);
            if ((type & types) == 0 || (type & OBJ_PLANET) != 0)
            {
                continue;
            }

            uint @base = 0;
            Pub.SpaceObj.GetDockingTarget(objects[(int)i], ref @base);
            BaseInfo? info = FindBaseInfo(@base);
            if (info == null || !((CommReferrable)info).HasVoiceInfo())
            {
                continue;
            }

            Vector position = default;
            Matrix3 orientation = default;
            object? phantom = null;
            Pub.SpaceObj.GetLocation(objects[(int)i], ref position, ref orientation);
            Pub.Phantom.Create(system, PHANTOM_RADIUS, position, OBJ_SHIPS, ref phantom);
            Pub.Phantom.SetActive(phantom, true);
            phantoms[system][phantom] = objects[(int)i];
        }
    }

    public void remove_phantoms(uint system)
    {
        if (system != ALL_OBJECTS)
        {
            StdMap<uint, StdMap<object?, uint>>.Iterator it = phantoms.find(system);
            if (it != phantoms.end())
            {
                foreach (ref StdPair<object?, uint> station in it.Value.second)
                {
                    Pub.Phantom.Destroy(station.first);
                }
                it.Value.second.clear();
            }
            return;
        }

        foreach (ref StdPair<uint, StdMap<object?, uint>> entry in phantoms)
        {
            foreach (ref StdPair<object?, uint> station in entry.second)
            {
                Pub.Phantom.Destroy(station.first);
            }
        }
        phantoms.clear();
    }
}

internal static partial class Handlers_cpp
{
    internal const float PHANTOM_RADIUS = 2500.0f;
    internal const int HAIL_SECONDS = 30;
    internal const float CHATTER_DISTANCE_SQUARED = (float)(2500.0f * 2500.0f);
    internal const float CHATTER_CHANCE = (float)(1.0f / 120.0f);
    internal const float CHATTER_RUMOR_CHANCE = (float)(1.0f / 30.0f);
    internal const float CHATTER_WING_CHANCE = 0.2f;
    internal static uint s_hail_timer;
    internal static StdMap<int, GcsHandler?> s_handlers = new();

    public partial class GcsCombatHandler : GcsHandler
    {
        public override int get_type()
        {
            return 1;
        }
    }

    public partial class GcsChatterHandler : GcsHandler
    {
        public override int get_type()
        {
            return 2;
        }
    }

    internal static bool IsGroupTalking(NpcShip? npc)
    {
        StdVector<NpcDirectives?> group = new();
        CollectFollowers(group, npc.get_leader_id());
        foreach (NpcDirectives? ship in group)
        {
            if (ship.is_in_combat())
            {
                return true;
            }
        }
        return false;
    }

    internal static void HandleCombatEvent(SystemInfo? system, int kind, uint sender, uint receiver)
    {
        AddGcsHistory(kind, system, sender, receiver);

        GcsCombatEvent @event = new(system, kind);
        @event.sender = sender;
        @event.receiver = receiver;
        GcsManager.instance.handle(@event);
    }

    public partial class GcsCombatHandler
    {
        public override void handle(int message, object? data)
        {
            switch (message)
            {
                case (int)CONTROLLER_MSG_DAMAGE:
                {
                    DamageMessage damage = (DamageMessage)data;
                    int cause = (int)damage.cause;
                    if (!(damage.damage > 0.0f) || cause < (int)DC_GUN || (cause > (int)DC_MISSILE && cause != (int)DC_MINE))
                    {
                        break;
                    }

                    SystemInfo? system = GetSystemInfo(damage.system);
                    uint type = 0;
                    if (Pub.SpaceObj.GetType(damage.@object, ref type) != 0 ||
                        !CanSendGcsLine(6, system, damage.inflictor, damage.@object))
                    {
                        break;
                    }

                    float health = 0;
                    Pub.SpaceObj.GetRelativeHealth(damage.@object, ref health);
                    if (health < 1.0f)
                    {
                        AddGcsHistory(6, system, damage.inflictor, damage.@object);

                        GcsCombatEvent @event = new(system, 6);
                        @event.sender = damage.inflictor;
                        @event.receiver = damage.@object;
                        @event.health = health;
                        GcsManager.instance.handle(@event);
                    }
                }
                break;

                case (int)CONTROLLER_MSG_DEATH_FUSE:
                {
                    DeathFuseMessage fuse = (DeathFuseMessage)data;
                    SystemInfo? system = GetSystemInfo(fuse.system);
                    if (system.find_ship(fuse.@object) != null && CanSendGcsLine(7, system, 0, fuse.@object))
                    {
                        GcsCombatEvent @event = new(system, 7);
                        @event.receiver = fuse.@object;
                        fuse.time = GcsManager.instance.handle(@event);
                        AddGcsHistory(7, system, 0, fuse.@object);
                    }
                }
                break;

                case (int)CONTROLLER_MSG_OBJECT_DESTROYED:
                {
                    ObjectDestroyedMessage destroyed = (ObjectDestroyedMessage)data;
                    if (destroyed.type != (uint)FUSE)
                    {
                        break;
                    }

                    SystemInfo? system = GetSystemInfo(destroyed.system);
                    NpcDirectives? killer = system.find_ship(destroyed.killer);
                    NpcDirectives? victim = system.find_ship(destroyed.@object);
                    if (killer == null)
                    {
                        break;
                    }

                    if (victim != null && FindPlayerByShip(killer.get_id()) != null &&
                        FindPlayerByShip(victim.get_id()) == null)
                    {
                        float attitude = 0.0f;
                        Pub.Reputation.GetGroupFeelingsTowards(killer.rep.get_rep(), victim.rep.get_affiliation(), ref attitude);
                        if (attitude >= ATTITUDE_NEUTRAL_MIN)
                        {
                            break;
                        }
                    }

                    if (CanSendGcsLine(7, system, destroyed.killer, destroyed.@object))
                    {
                        GcsCombatEvent @event = new(system, 7);
                        @event.sender = destroyed.killer;
                        GcsManager.instance.handle(@event);
                        AddGcsHistory(7, system, destroyed.killer, destroyed.@object);
                    }
                }
                break;

                case CONTENT_MSG_COMBAT_DRIFT:
                {
                    ShipSystemMessage drift = (ShipSystemMessage)data;
                    SystemInfo? system = GetSystemInfo(drift.system);
                    if (CanSendGcsLine(13, system, drift.ship, 0))
                    {
                        HandleCombatEvent(system, 13, drift.ship, 0);
                    }
                }
                break;

                case CONTENT_MSG_COMBAT_STATE:
                {
                    CombatStateMessage state = (CombatStateMessage)data;
                    SystemInfo? system = GetSystemInfo(state.system);
                    switch ((int)state.type)
                    {
                        case 0:
                            if (CanSendGcsLine(9, system, state.sender, state.receiver))
                            {
                                HandleCombatEvent(system, 9, state.sender, state.receiver);
                            }
                            break;

                        case 1:
                        case 2:
                            if (CanSendGcsLine(11, system, state.sender, state.receiver))
                            {
                                uint type = 0;
                                Pub.SpaceObj.GetType(state.sender, ref type);
                                if ((type & OBJ_SHIPS) != 0)
                                {
                                    AddGcsHistory(11, system, state.sender, state.receiver);

                                    GcsCombatEvent @event = new(system, 11);
                                    @event.detail = (int)state.type;
                                    @event.sender = state.sender;
                                    @event.receiver = state.receiver;
                                    GcsManager.instance.handle(@event);
                                }
                            }
                            break;

                        case 3:
                        case 4:
                            if (CanSendGcsLine(10, system, state.sender, state.receiver))
                            {
                                AddGcsHistory(10, system, state.sender, state.receiver);

                                GcsCombatEvent @event = new(system, 10);
                                @event.detail = (int)state.type;
                                @event.sender = state.sender;
                                @event.receiver = state.receiver;
                                GcsManager.instance.handle(@event);
                            }
                            break;
                    }
                }
                break;

                case CONTENT_MSG_HELP:
                case CONTENT_MSG_INSIGHTS:
                {
                    int kind = message == CONTENT_MSG_HELP ? 12 : 8;
                    ShipObjectMessage pair = (ShipObjectMessage)data;
                    SystemInfo? system = GetSystemInfo(pair.system);
                    if (CanSendGcsLine(kind, system, pair.ship, pair.@object))
                    {
                        HandleCombatEvent(system, kind, pair.ship, pair.@object);
                    }
                }
                break;

                case CONTENT_MSG_FLEE:
                {
                    ShipObjectMessage flee = (ShipObjectMessage)data;
                    SystemInfo? system = GetSystemInfo(flee.system);
                    if (CanSendGcsLine(14, system, flee.ship, 0))
                    {
                        AddGcsHistory(14, system, flee.ship, 0);

                        GcsCombatEvent @event = new(system, 14);
                        @event.sender = flee.ship;
                        @event.detail = (int)flee.@object;
                        GcsManager.instance.handle(@event);
                    }
                }
                break;

                case CONTENT_MSG_FRIENDLY_FIRE:
                {
                    AngerMessage fire = (AngerMessage)data;
                    if (fire.hostile == 0)
                    {
                        SystemInfo? system = GetSystemInfo(fire.system);
                        if (CanSendGcsLine(15, system, fire.playerShip, fire.@object))
                        {
                            HandleCombatEvent(system, 15, fire.playerShip, fire.@object);
                        }
                    }
                }
                break;

                case CONTENT_MSG_NEW_LEADER:
                {
                    NpcShip?[] ships = (NpcShip?[])data;
                    NpcShip? leader = ships[0];
                    SystemInfo? system = leader.get_system();
                    if (leader.is_space_pop() && InGroup(leader) &&
                        CanSendGcsLine(16, system, leader.get_id(), ships[1].get_id()))
                    {
                        HandleCombatEvent(system, 16, leader.get_id(), ships[1].get_id());
                    }
                }
                break;
            }
        }
    }

    public partial class GcsChatterHandler
    {
        public override void handle(int message, object? arg1)
        {
            if (message != (int)CONTROLLER_MSG_HEARTBEAT)
            {
                return;
            }

            VectorSet<MPlayer?> talked = new();
            for (StdMap<uint, MPlayer?>.Iterator it = g_players.begin(); it != g_players.end(); ++it)
            {
                MPlayer? player = it.Value.second;
                if (!player.has_ship() || talked.contains(player) || !RandomChance(CHATTER_CHANCE))
                {
                    continue;
                }

                PlayerShip? ship = player.get_ship();
                if (!CanSendGcsLine(25, ship.get_system(), 0, ship.get_id()))
                {
                    continue;
                }

                SystemInfo? system = ship.get_system();
                StdVector<NpcShip?> candidates = new();
                candidates.reserve(system.ships.size());
                foreach (NpcShip? npc in system.ships)
                {
                    if (npc.is_space_pop() && !IsFollower(npc) && !npc.is_in_combat())
                    {
                        candidates.push_back(npc);
                    }
                }

                NpcShip? partner = null;
                Vector position = ship.get_position();
                while (partner == null && !candidates.empty())
                {
                    StdVector<NpcShip?>.Iterator candidate = candidates.begin() + RandomIndex(candidates.size());
                    Vector npc_position = candidate.Value.get_position();
                    if ((position - npc_position).MagnitudeSquared() < CHATTER_DISTANCE_SQUARED && !IsGroupTalking(candidate.Value))
                    {
                        partner = candidate.Value;
                        for (StdMap<uint, MPlayer?>.Iterator other = g_players.begin(); other != g_players.end(); ++other)
                        {
                            if (!talked.contains(other.Value.second) && other.Value.second.has_ship() &&
                                (other.Value.second.get_ship().get_position() - npc_position).MagnitudeSquared() < CHATTER_DISTANCE_SQUARED)
                            {
                                talked.insert(other.Value.second);
                            }
                        }
                    }
                    else
                    {
                        candidates.erase(candidate);
                    }
                }

                if (partner == null)
                {
                    continue;
                }

                AddGcsHistory(25, ship.get_system(), partner.get_id(), ship.get_id());

                GcsChatterEvent @event = new(system, partner);
                if (RandomChance(CHATTER_RUMOR_CHANCE))
                {
                    @event.variant = 2;
                }
                else if (RandomChance(CHATTER_WING_CHANCE))
                {
                    @event.variant = 1;
                }
                else
                {
                    @event.variant = 0;
                }
                GcsManager.instance.handle(@event);
            }
        }
    }
}
