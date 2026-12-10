
namespace Liberty.Game.Content;

public partial class EncounterObjectList
{
    public void delete_all()
    {
        foreach (EncounterObject? @object in this)
        {
            @object?.Delete();
        }
    }

    public new EncounterObject? find(uint @object)
    {
        if (@object == 0)
        {
            return null;
        }
        foreach (EncounterObject? it in this)
        {
            if (it!.@object == @object)
            {
                return it;
            }
        }
        return null;
    }

    public new EncounterObject? find(string name)
    {
        name = Text.Fit(name, 47);
        if (name.Length == 0)
        {
            return null;
        }
        foreach (EncounterObject? it in this)
        {
            if (string.CompareOrdinal(name, it!.name) == 0)
            {
                return it;
            }
        }
        return null;
    }
}

public partial class EncounterSolarMachine
{
    protected override void Destruct()
    {
        solars.delete_all();
        base.Destruct();
    }

    public override bool handle_event(SMEventData? @event, int state)
    {
        if (state != 0)
        {
            return false;
        }

        ObjectDestroyedMessage? destroyed_message =
            (ObjectDestroyedMessage?)GetControllerData(@event, (int)CONTROLLER_MSG_OBJECT_DESTROYED);
        if (destroyed_message != null)
        {
            EncounterObject? solar = find(destroyed_message.@object);
            if (solar != null)
            {
                solar.state = OBJECT_DESTROYED;

                SolarStateMessage destroyed = new(MSG_SOLAR_DESTROYED, solar.@object);
                send_immediate_message(destroyed, owner);
            }
            return true;
        }
        return false;
    }

    public EncounterObjectList find(int kind, int state, uint flags)
    {
        EncounterObjectList result = new();
        foreach (EncounterObject? solar in solars)
        {
            if ((kind == -1 || ((EncounterSolar)solar!).kind == kind) && (state == 0 || solar!.state == state) &&
                (flags == 0 || (solar!.flags & flags) != 0))
            {
                result.push_back(solar);
            }
        }
        return result;
    }
}

public partial class EncounterLootMachine
{
    protected override void Destruct()
    {
        loot.delete_all();
        base.Destruct();
    }

    public void add(EncounterLoot record)
    {
        loot.push_back(record.Clone());

        LootStateMessage created = new(MSG_LOOT_CREATED, record.@object, 0);
        send_immediate_message(created, owner);
    }

    public override bool handle_event(SMEventData? @event, int state)
    {
        if (state != 0)
        {
            return false;
        }

        StateMachineMessage? message = GetStateMessage(@event, get_state(), MSG_DROP_LOOT);
        if (message != null)
        {
            LootStateMessage drop = (LootStateMessage)message;
            uint ship = drop.value;
            MPlayer? player = FindPlayerByShip(ship);
            EncounterLoot? item = (EncounterLoot?)find(drop.@object);

            Pub.Player.RemoveCargo(item!.client, item.cargo, 1);

            Pub.SpaceObj.LootInfo info = new();
            info.system = player!.get_system()!.get_id();
            info.archID = Good2Arch(item.good);
            info.owner = player.get_ship_id();

            Vector velocity = default;
            Vector spin = default;
            Pub.SpaceObj.GetMotion(info.owner, ref velocity, ref spin);
            info.position = player.get_ship()!.get_position() + new Vector(0.0f, 10.0f, 0.0f);
            info.velocity = velocity + new Vector(0.0f, 10.0f, 0.0f);
            info.angularVelocity = spin;
            info.count = 1;
            info.hitPtsPercentage = (float)(CRuntime.rand() * (1.0f / 32768.0f) * 0.5) + 0.5f;
            info.canAITractor = false;
            info.isMissionLoot = true;
            Pub.SpaceObj.CreateLoot(ref item.@object, info);

            item.state = OBJECT_ALIVE;
            item.count = (int)info.count;
            item.client = 0;
            item.cargo = SUBOBJ_ID_NONE;

            LootStateMessage dropped = new(MSG_LOOT_DROPPED, item.@object, ship);
            send_immediate_message(dropped, owner);
            return true;
        }

        ObjectDestroyedMessage? destroyed_message =
            (ObjectDestroyedMessage?)GetControllerData(@event, (int)CONTROLLER_MSG_OBJECT_DESTROYED);
        if (destroyed_message != null)
        {
            EncounterLoot? item = (EncounterLoot?)find(destroyed_message.@object);
            if (item != null)
            {
                item.state = destroyed_message.type == (uint)FUSE || destroyed_message.type == (uint)VANISH ? OBJECT_DESTROYED : OBJECT_CARRIED;

                if (destroyed_message.type == (uint)FUSE)
                {
                    LootStateMessage destroyed = new(MSG_LOOT_DESTROYED, item.@object, 0);
                    send_immediate_message(destroyed, owner);
                }
                else if (destroyed_message.type == (uint)VANISH)
                {
                    LootStateMessage vanished = new(MSG_LOOT_VANISHED, item.@object, 0);
                    send_immediate_message(vanished, owner);
                }

                if (item.kind == PART_CRITICAL_LOOT && find(0, PART_CRITICAL_LOOT, 0, OBJECT_ALIVE, 0).empty())
                {
                    LootStateMessage gone = new(MSG_LOOT_ALL_GONE, item.@object, destroyed_message.killer);
                    send_immediate_message(gone, owner);
                }
            }
            return true;
        }

        TractoredMessage? tractored_message = (TractoredMessage?)GetControllerData(@event, (int)CONTROLLER_MSG_TRACTORED);
        if (tractored_message != null)
        {
            EncounterLoot? item = (EncounterLoot?)find(tractored_message.loot);
            if (item != null)
            {
                item.count -= (int)tractored_message.count;
                item.good = tractored_message.good;
                item.cargo = tractored_message.id;
                item.client = FindPlayerByShip(tractored_message.ship)!.get_client();
                if (item.count == 0)
                {
                    LootStateMessage tractored = new(MSG_LOOT_TRACTORED, item.@object, tractored_message.ship);
                    send_immediate_message(tractored, owner);

                    if (item.kind == PART_CRITICAL_LOOT && find(0, PART_CRITICAL_LOOT, 0, OBJECT_ALIVE, 0).empty())
                    {
                        LootStateMessage gone = new(MSG_LOOT_ALL_GONE, item.@object, tractored_message.ship);
                        send_immediate_message(gone, owner);
                    }
                }
            }
            return true;
        }

        DockedMessage? docked_message = (DockedMessage?)GetControllerData(@event, (int)CONTROLLER_MSG_DOCKED);
        if (docked_message != null)
        {
            MPlayer? player = FindPlayerByShip(docked_message.ship);
            if (player != null)
            {
                EncounterObjectList carried = find(0, PART_CRITICAL_LOOT, 0, OBJECT_CARRIED, player.client);
                foreach (EncounterObject? item in carried)
                {
                    LootPlayerMessage docked = new(MSG_LOOT_DOCKED, item!.@object, docked_message.ship, docked_message.target);
                    send_immediate_message(docked, owner);
                }
            }
            return true;
        }

        object? system_data = GetControllerData(@event, (int)CONTROLLER_MSG_SYSTEM_UNLOADED);
        if (system_data != null)
        {
            uint unloaded = (uint)system_data;
            EncounterObjectList left = find(0, PART_CRITICAL_LOOT, 0, OBJECT_ALIVE, 0);
            if (!left.empty())
            {
                uint @object = left.front()!.@object;
                uint system = 0;
                Pub.SpaceObj.GetSystem(@object, ref system);
                if (system == unloaded)
                {
                    Pub.SpaceObj.Destroy(@object, VANISH);
                }
            }
            return true;
        }

        return false;
    }

    public EncounterObjectList find(int goal, int kind, uint owner, int state, uint client)
    {
        EncounterObjectList result = new();
        foreach (EncounterObject? @object in loot)
        {
            EncounterLoot item = (EncounterLoot)@object!;
            if ((owner == 0 || item.owner == owner) && (client == 0 || item.client == client) &&
                (goal == 0 || item.goal == goal) && (kind == 0 || item.kind == kind) &&
                (state == 0 || item.state == state))
            {
                result.push_back(@object);
            }
        }
        return result;
    }
}

public partial class EncounterShipMachine
{
    protected override void Destruct()
    {
        ships.delete_all();
        base.Destruct();
    }

    public override bool handle_event(SMEventData? @event, int state)
    {
        if (state != 0)
        {
            return false;
        }

        ObjectDestroyedMessage? destroyed_message =
            (ObjectDestroyedMessage?)GetControllerData(@event, (int)CONTROLLER_MSG_OBJECT_DESTROYED);
        if (destroyed_message != null)
        {
            EncounterShip? ship = (EncounterShip?)find(destroyed_message.@object);
            if (ship != null)
            {
                ship.state = OBJECT_DESTROYED;

                ShipStateMessage destroyed = new(MSG_SHIP_DESTROYED, ship.@object);
                send_immediate_message(destroyed, owner);

                EncounterObjectList group = find_group(ship.group);
                uint count = 0;
                bool targets_left = false;
                foreach (EncounterObject? other in group)
                {
                    if (other!.state == OBJECT_DESTROYED)
                    {
                        count++;
                    }
                    if (other.state == OBJECT_ALIVE && (other.flags & OBJECT_TARGET) != 0)
                    {
                        targets_left = true;
                    }
                }
                if (count == (uint)group.size())
                {
                    ShipStateMessage group_destroyed = new(MSG_SHIP_GROUP_DESTROYED, ship.@object);
                    send_immediate_message(group_destroyed, owner);
                }
                if ((ship.flags & OBJECT_TARGET) != 0 && !targets_left)
                {
                    ShipStateMessage last = new(MSG_SHIP_LAST_DESTROYED, ship.@object);
                    send_immediate_message(last, owner);
                }
            }
            return true;
        }
        return false;
    }

    public EncounterObjectList find(int role, int state, uint flags)
    {
        EncounterObjectList result = new();
        foreach (EncounterObject? ship in ships)
        {
            if ((role == 0 || ((EncounterShip)ship!).role == role) && (state == 0 || ship!.state == state) &&
                (flags == 0 || (ship!.flags & flags) != 0))
            {
                result.push_back(ship);
            }
        }
        return result;
    }

    public EncounterObjectList find_group(int group)
    {
        EncounterObjectList result = new();
        if (group != -1)
        {
            foreach (EncounterObject? ship in ships)
            {
                if (((EncounterShip)ship!).group == group)
                {
                    result.push_back(ship);
                }
            }
        }
        return result;
    }
}

public partial class ShipCountTrigger
{
    public override void on_wait(SMEventData? @event, int state)
    {
        if (state != 1)
        {
            return;
        }

        if (IsEnterEvent(@event) || GetControllerData(@event, (int)CONTROLLER_MSG_OBJECT_DESTROYED) != null)
        {
            if (count_ships() <= count)
            {
                set_state(2);
            }
            return;
        }
    }

    public int count_ships()
    {
        int alive = 0;
        foreach (EncounterObject? ship in ships!)
        {
            if (ship!.hostile && ship.state == OBJECT_ALIVE)
            {
                alive++;
            }
        }
        return alive;
    }
}

public partial class ShipHealthTrigger
{
    public override void on_wait(SMEventData? @event, int state)
    {
        if (state != 1)
        {
            return;
        }

        if (IsEnterEvent(@event))
        {
            int health = lowest_health();
            if (health != -1 && health <= percent)
            {
                set_state(2);
            }
            return;
        }

        DamageMessage? hit = (DamageMessage?)GetControllerData(@event, (int)CONTROLLER_MSG_DAMAGE);
        if (hit != null)
        {
            foreach (EncounterObject? ship in ships!)
            {
                if (ship!.@object == hit.@object)
                {
                    if (((EncounterShip)ship).role == role)
                    {
                        float health = 0.0f;
                        float max_health = 0.0f;
                        Pub.SpaceObj.GetHealth(ship.@object, ref health, ref max_health);
                        if (FloatToInt(hit.relativeDamage * -100.0f) - FloatToInt(health / max_health * -100.0f) <
                            percent)
                        {
                            set_object(ship.@object);
                            set_state(2);
                        }
                    }
                    break;
                }
            }
            return;
        }
    }

    public int lowest_health()
    {
        int lowest = -1;
        foreach (EncounterObject? ship in ships!)
        {
            if (ship!.hostile && ship.state == OBJECT_ALIVE && ((EncounterShip)ship).role == role)
            {
                float health = 0.0f;
                float max_health = 0.0f;
                Pub.SpaceObj.GetHealth(ship.@object, ref health, ref max_health);

                int percent = FloatToInt(health / max_health * 100.0f);
                if (lowest == -1 || percent < lowest)
                {
                    lowest = percent;
                }
            }
        }
        return lowest;
    }
}
