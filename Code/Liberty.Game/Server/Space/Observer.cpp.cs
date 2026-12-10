
namespace Liberty.Game.Server;
using static Liberty.Game.Server.Observer_cpp;

public partial class Observer
{
    public Observer(uint client)
    {
        leaving = false;
        time = 0.0;
        this.client = client;
        position = new Vector(0.0f, 0.0f, 0.0f);
    }

    public void update(double delta)
    {
        if (SinglePlayer())
        {
            return;
        }

        time += delta;

        GameObject? ship = FindGameObject(Players[client].ship);
        if (ship != null)
        {
            position = ship.get_position();
        }

        StdList<RemoteObject?> known = new();
        StdList<RemoteObject?> unknown = new();
        foreach (var remote in remotes)
        {
            if (remote.created)
            {
                known.push_back(remote);
                remote.sim.Doit(delta);
            }
            else
            {
                unknown.push_back(remote);
            }
        }

        global::System.Func<bool> saturated = () => pClient.CDPClientProxy__GetLinkSaturation(client) >= LINK_SATURATED;
        if (saturated())
        {
            return;
        }

        foreach (var remote in unknown)
        {
            GameObject? @object = remote.@object;
            if (!in_range(@object))
            {
                continue;
            }
            if (saturated())
            {
                return;
            }

            if (CObjectCast<CLoot>(@object) is CLoot loot)
            {
                FLPACKET_CREATELOOT_ITEM item = new FLPACKET_CREATELOOT_ITEM();
                FillLootInfo(item, loot);
                item.flagged = @object.has_flag(client);

                FLPACKET_CREATELOOT info = new FLPACKET_CREATELOOT();
                info.ownerID = loot.owner;
                info.unknown04 = 5;
                info.items = [item];
                info.count = 1;
                info.flagged = @object.has_flag(client);
                info.temporary = loot.is_loot_temporary();
                pClient.Send_FLPACKET_SERVER_CREATELOOT(client, info);
            }
            else if (CObjectCast<CShip>(@object) is CShip cship)
            {
                CShipCreateInfo info = new CShipCreateInfo();
                FillShipInfo(info, cship);
                info.playerVibe = Players[client].get_reputation();
                info.flagged = @object.has_flag(client);
                pClient.Send_FLPACKET_SERVER_CREATESHIP(client, info);

                IObjRW? target = cship.get_target();
                if (target != null)
                {
                    SendTarget(client, cship.get_id(), target, cship.get_sub_target());
                }

                CEquipTraverser traverser = new CEquipTraverser((int)EQUIP_GUN);
                for (CEGun? gun = CEGun.cast(cship.equipManager.Traverse(traverser)); gun != null;
                    gun = CEGun.cast(cship.equipManager.Traverse(traverser)))
                {
                    CSimple? gunTarget = null;
                    ushort gunSubTarget = SUBOBJ_ID_NONE;
                    gun.GetTarget(ref gunTarget, ref gunSubTarget);
                    if (gunTarget != null)
                    {
                        SendTarget(client, info.id, gun.GetID(), gunTarget, gunSubTarget);
                    }
                }
            }
            else if (CObjectCast<CCounterMeasure>(@object) is CCounterMeasure counterMeasure)
            {
                FLPACKET_CREATEMINE info = new FLPACKET_CREATEMINE();
                FillProjectileInfo(info, counterMeasure);
                pClient.Send_FLPACKET_SERVER_CREATECOUNTER(client, info);
            }
            else if (CObjectCast<CMine>(@object) is CMine mine)
            {
                FLPACKET_CREATEMINE info = new FLPACKET_CREATEMINE();
                FillProjectileInfo(info, mine);
                pClient.Send_FLPACKET_SERVER_CREATEMINE(client, info);
            }
            else if (CObjectCast<CGuided>(@object) is CGuided guided)
            {
                FLPACKET_CREATEGUIDED info = new FLPACKET_CREATEGUIDED();
                FillGuidedInfo(info, guided);
                pClient.Send_FLPACKET_SERVER_CREATEGUIDED(client, info);

                IObjRW? target = guided.get_target();
                if (target != null)
                {
                    SendTarget(client, guided.get_id(), target, guided.get_sub_target());
                }
            }

            remote.created = true;
            known.push_back(remote);
            remote.sim.Reset();
        }

        StdList<RemoteObject?> sync = new();
        foreach (var remote in known)
        {
            if (saturated())
            {
                return;
            }

            GameObject? @object = remote.@object;
            if (!in_range(@object))
            {
                FLPACKET_DESTROYOBJECT info = new FLPACKET_DESTROYOBJECT();
                info.unknown00 = @object.get_id();
                info.unknown04 = (uint)VANISH;
                pClient.Send_FLPACKET_SERVER_DESTROYOBJECT(client, info);
                remote.created = false;
                continue;
            }

            if (@object.csimple().GetOwnerPlayer() != 0)
            {
                continue;
            }

            Quaternion orientation = new Quaternion(@object.get_orientation());
            if (remote.sim.CheckForSync(position, @object.get_position(), orientation))
            {
                double simulationTime = remote.sim.GetSimulationTime();
                StdList<RemoteObject?>.Iterator it = sync.begin();
                while (it != sync.end() && simulationTime < it.Value.sim.GetSimulationTime())
                {
                    ++it;
                }
                sync.insert(it, remote);
            }
        }

        foreach (var remote in sync)
        {
            if (saturated())
            {
                return;
            }

            GameObject? @object = remote.@object;
            ref readonly Vector objectPosition = ref @object.get_position();
            Quaternion orientation = new Quaternion(@object.get_orientation());

            SSPObjUpdateInfoSimple info = new SSPObjUpdateInfoSimple();
            info.objID = @object.get_id();
            info.dir = orientation;
            info.pos = objectPosition;
            info.timestamp = (float)time;
            info.state = -1;

            CShip? cship = CObjectCast<CShip>(@object);
            if (cship != null)
            {
                info.throttle = cship.throttle;
                info.state = (sbyte)@object.get_behavior_id();
            }
            else
            {
                info.throttle = 0.0f;
            }

            pClient.Send_FLPACKET_COMMON_UPDATEOBJECT(client, info);
            remote.sim.RemoteUpdate(objectPosition, orientation, time);
        }

        if (saturated())
        {
            return;
        }

        StdList<GameObject?> objects = new();
        foreach (var id in damaged)
        {
            GameObject? @object = FindGameObject(id);
            if (@object != null && in_range(@object))
            {
                objects.push_back(@object);
            }
        }

        foreach (var @object in objects)
        {
            if (saturated())
            {
                return;
            }

            DamageList damage = new DamageList();
            damage.set_cause(DC_STATE);
            @object.limit_damage(damage, 2.0f);
            if (!damage.damageEntries.empty())
            {
                pClient.Send_FLPACKET_SERVER_DAMAGEOBJECT(client, @object.get_id(), damage);
            }
            damaged.erase(@object.get_id());
        }
    }

    public void update_object(SSPObjUpdateInfoSimple info)
    {
        if (SinglePlayer())
        {
            return;
        }

        foreach (var remote in remotes)
        {
            if (remote.@object.get_id() == info.objID)
            {
                if (remote.created)
                {
                    pClient.Send_FLPACKET_COMMON_UPDATEOBJECT(client, info);
                }
                remote.sim.RemoteUpdate(info.pos, info.dir, info.timestamp);
                return;
            }
        }
    }

    public void create_ship(CShipCreateInfo info, GameObject? @object)
    {
        if (@object.csimple().GetOwnerPlayer() == client || leaving)
        {
            return;
        }

        if (@object.is_dead())
        {
            SERVER_WARNING("Server/Space/Observer.cpp", 324, "Ship(%d) 'dead' before creation packet sent.", @object.get_id());
            return;
        }

        add_object(@object);
        if (SinglePlayer())
        {
            info.playerVibe = Players[client].get_reputation();
            pClient.Send_FLPACKET_SERVER_CREATESHIP(client, info);
        }
    }

    public void create_solar(CSolarCreateInfo info, GameObject? @object)
    {
        if (!leaving && (in_range(@object) || info.dynamic))
        {
            pClient.Send_FLPACKET_SERVER_CREATESOLAR(client, info);
        }
    }

    public void send_equipment(GameObject? @object)
    {
        foreach (var remote in remotes)
        {
            if (remote.@object != @object)
            {
                continue;
            }

            if (remote.created)
            {
                EquipDescVector equipment = new EquipDescVector();
                CShip? ship = CObjectCast<CShip>(@object.cobject());
                ship.get_equip_desc_list(equipment);
                pClient.Send_FLPACKET_SERVER_REMOTEOBJECTCARGOUPDATE(client, ship.get_id(), equipment, 1);
            }
            return;
        }
    }

    public void destroy_object(GameObject? @object, uint type)
    {
        FLPACKET_DESTROYOBJECT info = new FLPACKET_DESTROYOBJECT();
        info.unknown00 = @object.get_id();
        info.unknown04 = type;

        for (StdList<RemoteObject>.Iterator it = remotes.begin(); it != remotes.end(); ++it)
        {
            if (it.Value.@object.get_id() == info.unknown00)
            {
                if (it.Value.created)
                {
                    pClient.Send_FLPACKET_SERVER_DESTROYOBJECT(client, info);
                }
                remotes.erase(it);
                return;
            }
        }

        if (@object.csimple().GetOwnerPlayer() == client || (@object.get_object_type() & OBJ_SOLARS) != 0)
        {
            pClient.Send_FLPACKET_SERVER_DESTROYOBJECT(client, info);
        }
    }

    public void damage_object(uint id, DamageList damage, DamageList state)
    {
        GameObject? @object = FindGameObject(id);
        if (@object == null)
        {
            return;
        }

        CSolar? solar = CObjectCast<CSolar>(@object.cobject());
        if (knows(@object) || (solar != null && solar.is_lane_ring()))
        {
            pClient.Send_FLPACKET_SERVER_DAMAGEOBJECT(client, id, damage);
        }
        else if (!SinglePlayer() && solar != null)
        {
            if (!state.damageEntries.empty())
            {
                pClient.Send_FLPACKET_SERVER_DAMAGEOBJECT(client, id, state);
            }
            else
            {
                damaged.insert(id);
            }
        }
    }

    public void send_comm(uint sender, uint receiver, uint voice, Costume costume, uint name, global::System.ReadOnlySpan<uint> lines, int line_count, uint type, float radio_silence)
    {
        if (knows(sender) && knows(receiver))
        {
            pClient.Send_FLPACKET_SERVER_SENDCOMM(client, sender, receiver, voice, costume, name, lines, line_count, type,
                radio_silence, receiver == Players[client].ship);
        }
    }

    public void create_countermeasure(FLPACKET_CREATEMINE info, GameObject? @object)
    {
        if (leaving)
        {
            return;
        }

        if (@object.is_dead())
        {
            SERVER_WARNING("Server/Space/Observer.cpp", 440, "CounterMeasure(%d) 'dead' before creation packet sent.", @object.get_id());
            return;
        }

        RemoteObject? remote = add_object(@object);
        if (SinglePlayer() || in_range(@object))
        {
            remote.created = true;
            pClient.Send_FLPACKET_SERVER_CREATECOUNTER(client, info);
        }
    }

    public void create_loot(FLPACKET_CREATELOOT info, StdVector<GameObject?> objects)
    {
        if (leaving)
        {
            return;
        }

        foreach (var @object in objects)
        {
            if (@object.is_dead())
            {
                SERVER_ERROR("Server/Space/Observer.cpp", 463, "Loot(%d) 'dead' before creation packet sent.", @object.get_id());
                return;
            }

            info.flagged = @object.has_flag(client);
            add_object(@object);
        }

        if (SinglePlayer())
        {
            pClient.Send_FLPACKET_SERVER_CREATELOOT(client, info);
        }
    }

    public void create_guided(FLPACKET_CREATEGUIDED info, StdVector<GameObject?> objects)
    {
        if (leaving || objects.empty())
        {
            return;
        }

        RemoteObject? remote = add_object(objects.front());
        if (SinglePlayer() || in_range(objects.front()))
        {
            remote.created = true;
            pClient.Send_FLPACKET_SERVER_CREATEGUIDED(client, info);
        }
    }

    public void create_mine(FLPACKET_CREATEMINE info, GameObject? @object)
    {
        if (leaving)
        {
            return;
        }

        if (@object.is_dead())
        {
            SERVER_WARNING("Server/Space/Observer.cpp", 502, "Mine(%d) 'dead' before creation packet sent.", @object.get_id());
            return;
        }

        RemoteObject? remote = add_object(@object);
        if (SinglePlayer() || in_range(@object))
        {
            remote.created = true;
            pClient.Send_FLPACKET_SERVER_CREATEMINE(client, info);
        }
    }

    public void explode_asteroid_mine(FLPACKET_EXPLODEASTEROIDMINE explosion)
    {
        if (knows(explosion.id))
        {
            pClient.Send_FLPACKET_SERVER_EXPLODEASTEROIDMINE(client, explosion);
        }
    }

    public void switch_out(uint @object, uint gate)
    {
        bool created = false;
        for (StdList<RemoteObject>.Iterator it = remotes.begin(); it != remotes.end(); ++it)
        {
            if (it.Value.@object.get_id() == @object)
            {
                created = it.Value.created;
                remotes.erase(it);
                break;
            }
        }

        damaged.clear();

        if (@object == Players[client].ship)
        {
            leaving = true;
        }

        if (created || leaving)
        {
            FLPACKET_SYSTEM_SWITCH_OUT info = new FLPACKET_SYSTEM_SWITCH_OUT();
            info.unknown00 = @object;
            info.unknown04 = gate;
            pClient.Send_FLPACKET_SERVER_SYSTEM_SWITCH_OUT(client, info);
        }
    }

    public void land(uint ship, uint host, uint target)
    {
        bool created = false;
        for (StdList<RemoteObject>.Iterator it = remotes.begin(); it != remotes.end(); ++it)
        {
            if (it.Value.@object.get_id() == ship)
            {
                created = it.Value.created;
                remotes.erase(it);
                break;
            }
        }

        FLPACKET_LAND info = new FLPACKET_LAND();
        info.unknown00 = ship;
        info.unknown04 = host;
        info.unknown08 = target;

        bool own = ship == Players[client].ship;
        if (created || own)
        {
            if (!SinglePlayer() && own)
            {
                Players[client].save();
            }
            pClient.Send_FLPACKET_SERVER_LAND(client, info);
        }
    }

    public void ship_group_changed(uint ship)
    {
        GameObject? @object = FindGameObject(ship);
        if (@object != null && knows(@object))
        {
            CShip? cship = CObjectCast<CShip>(@object.cobject());
            if (cship != null)
            {
                pClient.Send_FLPACKET_SERVER_MISCOBJUPDATE_6(client, ship, cship.groupID);
            }
        }
    }

    public RemoteObject? add_object(GameObject? @object)
    {
        RemoteObject? remote = remotes.emplace_back(new RemoteObject());
        remote.@object = @object;
        remote.created = SinglePlayer();

        if (!SinglePlayer())
        {
            Quaternion orientation = new Quaternion(@object.get_orientation());
            remote.sim.RemoteUpdate(@object.get_position(), orientation, time);
        }
        return remote;
    }

    public bool in_range(GameObject? @object)
    {
        if (@object == null || SinglePlayer())
        {
            return true;
        }

        uint owner = @object.csimple().GetOwnerPlayer();
        if (owner == client)
        {
            return true;
        }

        float distanceSq = (@object.get_position() - position).MagnitudeSquared();
        if (owner != 0)
        {
            CPlayerGroup? group = Players[client].group;
            if (group != null && group == Players[owner].group && distanceSq <= GROUP_RANGE_SQ)
            {
                return true;
            }
            return distanceSq <= PLAYER_RANGE_SQ;
        }
        return distanceSq <= RANGE_SQ;
    }

    public bool knows(uint id)
    {
        if (SinglePlayer())
        {
            return true;
        }
        return knows(FindGameObject(id));
    }

    public bool knows(GameObject? @object)
    {
        if (@object == null || SinglePlayer())
        {
            return true;
        }

        if (@object.csimple().GetOwnerPlayer() == client)
        {
            return true;
        }

        foreach (var remote in remotes)
        {
            if (remote.@object == @object)
            {
                return remote.created;
            }
        }
        return in_range(@object);
    }

    public void get_known_players(StdSet<uint> players)
    {
        foreach (var remote in remotes)
        {
            if (remote.@object == null)
            {
                continue;
            }

            uint owner = remote.@object.csimple().GetOwnerPlayer();
            if (owner != 0 && remote.created)
            {
                players.insert(owner);
            }
        }
    }
}

internal static partial class Observer_cpp
{
    internal const double LINK_SATURATED = 0.9;

    internal const float RANGE_SQ = 6250000.0f;
    internal const float PLAYER_RANGE_SQ = 25000000.0f;
    internal const float GROUP_RANGE_SQ = 100000000.0f;

    internal static void SendTarget(uint client, uint @object, ushort slot, CSimple? target, ushort sub_obj)
    {
        XSetTarget set = new XSetTarget();
        set.ship = @object;
        set.slot = slot;
        set.target = target.get_id();
        set.subObjID = sub_obj;
        pClient.Send_FLPACKET_COMMON_SETTARGET(client, set);
    }

    internal static void SendTarget(uint client, uint @object, IObjRW? target, ushort sub_obj)
    {
        XSetTarget set = new XSetTarget();
        set.ship = @object;
        set.slot = SUBOBJ_ID_NONE;
        set.target = target.get_id();
        set.subObjID = sub_obj;
        pClient.Send_FLPACKET_COMMON_SETTARGET(client, set);
    }
}
