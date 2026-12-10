
namespace Liberty.Game.Content;
using static Liberty.Game.Content.ScanTask_cpp;

public partial class ScanTask
{
    protected ScanTask(ScanTask other) : base(other.owner)
    {
        directives.CopyFrom(other.directives);
        state = other.state;
        scan_range = other.scan_range;
        cargo_count = other.cargo_count;
        target = other.target;
        scanner = other.scanner;
        good = other.good;
        cargo = other.cargo;
        elapsed = other.elapsed;
        unknown54 = other.unknown54;
        scan_chance = other.scan_chance;
        timer = -1.0f;
        enabled = other.enabled;
        announce = other.announce;
    }

    protected override void Destruct()
    {
        release_target();
        directives.Delete();
        base.Destruct();
    }

    public override BehaviorTask? clone()
    {
        return Clone();
    }

    public override int get_status()
    {
        switch (state)
        {
            case 0:
                return 2;

            case 1:
                return 0;
        }
        return 1;
    }

    public void set_enabled(bool enabled)
    {
        this.enabled = enabled;
    }

    public void cancel()
    {
        release_target();
        loot.clear();
        directives.release_all();
        if (state != 0)
        {
            state = 1;
        }
        timer = -1.0f;
    }

    public bool check_target_lost()
    {
        NpcDirectives? ship = owner.get_system().find_ship(target);
        if (ship == null || ship.in_trade_lane())
        {
            cancel();
            return true;
        }
        return false;
    }

    public override void set_owner(NpcShip? owner)
    {
        set_owner_Own(owner);
    }

    private void set_owner_Own(NpcShip? owner)
    {
        if (owner == null)
        {
            cancel();
        }

        this.owner = owner;
        if (owner == null)
        {
            state = 0;
            return;
        }

        FactionProps? props = FindFactionProps(owner.rep.get_affiliation());
        int radar = 0;
        if (!props.scan.cargo.empty() && Pub.SpaceObj.GetScannerRange(owner.get_id(), ref radar, ref scan_range) == 0 &&
            scan_range > 500)
        {
            scan_range = 500;
            announce = props.scan.announce;

            Pub.AI.Personality? personality = owner.get_personality();
            if (personality.job.scan_chance != Pub.AI.Personality.SCAN_CHANCE_DEFAULT)
            {
                scan_chance = personality.job.scan_chance;
            }
            else
            {
                scan_chance = props.scan.chance;
            }

            if (state == 0)
            {
                state = 1;
            }
        }
        else
        {
            if (state != 0)
            {
                cancel();
            }
            state = 0;
        }
    }

    public bool find_target()
    {
        if (g_scan_clamp)
        {
            return false;
        }

        uint count = 0;
        SystemInfo? system = owner.get_system();
        global::System.Span<uint> ships = stackalloc uint[16];

        Pub.System.ScanObjects(system.get_id(), ships, 16, owner.get_position(), 2500.0f, OBJ_SHIPS, ref count);
        for (uint i = 0; i < count; i++)
        {
            uint ship = ships[(int)i];
            if (@checked.contains(ship) || owner.get_id() == ship)
            {
                continue;
            }

            NpcDirectives? npc = system.find_ship(ship);
            if (npc == null)
            {
                continue;
            }

            StdVector<NpcDirectives?> group = new();
            CollectFollowers(group, npc.leader);
            if (group.empty())
            {
                group.push_back(npc);
            }

            npc = group[0];
            if (npc.being_scanned || npc.in_trade_lane())
            {
                continue;
            }

            ship = npc.id;
            foreach (NpcDirectives? member in group)
            {
                @checked.insert(member.id);
            }

            int rep = 0;
            if (Pub.SpaceObj.GetRep(ship, ref rep) != 0)
            {
                continue;
            }

            float attitude = 0;
            Pub.Reputation.GetAttitude(owner.rep.get_rep(), rep, ref attitude);

            float min = REP_HOSTILE;
            float max = REP_FRIENDLY;
            if (FindPlayerByShip(ship) != null)
            {
                max = FindFactionProps(owner.rep.get_affiliation()).legality == 2 ? ATTITUDE_NEUTRAL_MAX : REP_FRIEND_MAXIMUM;
            }

            if (attitude >= min && attitude <= max && RandomChance(scan_chance))
            {
                npc.being_scanned = true;
                target = npc.get_id();
                break;
            }
        }

        return target != 0;
    }

    public void follow(uint ship, DirectiveList directives)
    {
        using ComPtr<NpcTractorBeamDirective> tractor = new();
        NewDirective(NPC_DIRECTIVE_TRACTOR_BEAM, tractor, 0);
        tractor.ptr.set_target(ship, false);
        directives.add(tractor.ptr);
    }

    public void attack(uint ship, DirectiveList directives)
    {
        using ComPtr<NpcGotoDirective> go = new();
        NewDirective(NPC_DIRECTIVE_GOTO_SHIP, go, 0);
        go.ptr.set_target(ship, 50.0f, ATTACK_RANGE);
        directives.add(go.ptr);
        Pub.AI.submit_forced_target(owner.get_id(), ship);
    }

    public override int handle_event(int @event, object? data)
    {
        switch (@event)
        {
            case (int)CONTROLLER_MSG_COMM_COMPLETE:
            {
                CommCompleteMessage comm = (CommCompleteMessage)data;
                if (comm.arg1 == scanner && comm.arg2 == target)
                {
                    if (state == 7)
                    {
                        Pub.AI.get_scan_response(owner.id, target, good);
                        state = 8;
                    }
                    else if (state == 5)
                    {
                        state = 4;
                    }
                }
                break;
            }

            case (int)CONTROLLER_MSG_HEARTBEAT:
            {
                bool stop = true;
                for (;;)
                {
                    switch (state)
                    {
                        case 1:
                            if (!enabled)
                            {
                                break;
                            }

                            if (@checked.empty())
                            {
                                StdVector<NpcDirectives?> group = new();
                                CollectFollowers(group, owner.leader);
                                foreach (NpcDirectives? member in group)
                                {
                                    @checked.insert(member.id);
                                }
                            }

                            if (find_target())
                            {
                                state = 2;
                                stop = false;

                                using ComPtr<NpcTrailDirective> trail = new();
                                NewDirective(NPC_DIRECTIVE_TRAIL, trail, 1);
                                trail.ptr.set_target(target, (float)scan_range);
                                directives.add(trail.ptr);
                                continue;
                            }
                            stop = true;
                            break;

                        case 2:
                        case 4:
                        {
                            Vector position = default;
                            Matrix3 orientation = default;
                            Pub.SpaceObj.GetLocation(target, ref position, ref orientation);

                            Vector delta = owner.get_position() - position;
                            float distance = (float)global::System.Math.Sqrt(delta.Y * delta.Y + delta.Z * delta.Z + delta.X * delta.X);
                            if (distance < scan_range)
                            {
                                state = state == 2 ? 3 : 6;
                                stop = false;
                                continue;
                            }
                            stop = true;
                            break;
                        }

                        case 3:
                            if (!announce)
                            {
                                state = 4;
                                stop = false;
                                continue;
                            }
                            send_scan_event(17, 0, 0, 1);
                            state = 5;
                            stop = true;
                            break;

                        case 6:
                        {
                            if (check_target_lost())
                            {
                                stop = true;
                                break;
                            }

                            Pub.SpaceObj.EQScanInfo info = new();
                            info.target = target;
                            info.type = 1;
                            info.activate = true;
                            Pub.SpaceObj.ActivateEquipment(owner.get_id(), info);

                            FactionProps? props = FindFactionProps(owner.rep.get_affiliation());
                            cargo = null;
                            int level = 0;
                            float space = -1.0f;
                            foreach (ScanCargo wanted in props.scan.cargo)
                            {
                                EquipDesc? desc = info.cargo.traverse_equipment_type(wanted.archetype, null);
                                if (desc != null)
                                {
                                    float occupied = desc.get_cargo_space_occupied();
                                    if (wanted.level > level || (wanted.level == level && occupied > space))
                                    {
                                        space = occupied;
                                        level = wanted.level;
                                        cargo = desc;
                                    }
                                }
                            }

                            if (cargo == null)
                            {
                                if (announce)
                                {
                                    send_scan_event(18, 0, 0, 1);
                                }
                                cancel();
                                stop = true;
                                info.Delete();
                                break;
                            }

                            Pub.TranslateArchToGood(cargo.get_arch_id(), ref good);
                            cargo_count = cargo.get_count();

                            if (FindPlayerByShip(target) == null)
                            {
                                int response = 3;
                                if (!cargo.temporary)
                                {
                                    GcsScanEvent found = new GcsScanEvent(owner.get_system(), 19, owner.get_id());
                                    found.target = target;
                                    found.good = good;
                                    scanner = owner.get_id();
                                    GcsManager.instance.handle(found);
                                    response = (int)Pub.AI.get_scan_response(owner.get_id(), target, good);
                                }

                                stop = false;
                                if (response == 0)
                                {
                                    Pub.SpaceObj.JettisonEquipment(target, cargo.get_id(), cargo_count);
                                    state = 10;
                                }
                                else if (response > 0 && response <= 2)
                                {
                                    send_scan_event(21, 0, 0, response);
                                    state = 13;
                                }
                                else
                                {
                                    if (announce)
                                    {
                                        send_scan_event(18, 0, 0, 1);
                                    }
                                    cancel();
                                    stop = true;
                                }
                            }
                            else if (cargo.temporary)
                            {
                                state = 13;
                            }
                            else
                            {
                                elapsed = 0.0f;
                                GcsScanEvent found = new GcsScanEvent(owner.get_system(), 19, owner.get_id());
                                found.target = target;
                                found.good = good;
                                scanner = owner.get_id();
                                GcsManager.instance.handle(found);
                                state = 7;
                                stop = true;
                            }
                            info.Delete();
                            break;
                        }

                        case 8:
                            elapsed += (float)data;
                            if (FloatToInt(elapsed) >= SCAN_RESPONSE_TIME)
                            {
                                state = 13;
                                stop = false;
                                continue;
                            }
                            stop = true;
                            break;

                        case 10:
                            if (check_target_lost())
                            {
                                stop = true;
                                break;
                            }
                            send_scan_event(20, 0, 0, 1);
                            state = 11;
                            stop = true;
                            break;

                        case 11:
                        case 12:
                            if (timer > 0.0f)
                            {
                                timer -= (float)data;
                                if (timer <= 0.0f)
                                {
                                    timer = -1.0f;
                                    if (!loot.empty())
                                    {
                                        if (state == 11)
                                        {
                                            follow(loot[0], directives);
                                        }
                                        else
                                        {
                                            attack(loot[0], directives);
                                        }
                                    }
                                }
                            }
                            break;

                        case 13:
                            if (check_target_lost())
                            {
                                stop = true;
                                break;
                            }
                            send_scan_event(22, 0, 0, 1);
                            SetShipAttitude(owner.get_system(), owner.get_id(), target, true, true, REP_HOSTILE_MAXIMUM);
                            cancel();
                            stop = true;
                            break;
                    }

                    if (stop)
                    {
                        break;
                    }
                }
                break;
            }

            case (int)CONTROLLER_MSG_JETTISON:
            {
                if (state == 1 || state == 0 || check_target_lost())
                {
                    break;
                }

                JettisonMessage jettison = (JettisonMessage)data;
                if (target != 0 && jettison.ship == target && FindPlayerByShip(target) != null && good == jettison.good &&
                    jettison.count == (uint)cargo_count)
                {
                    state = 10;
                    handle_event((int)CONTROLLER_MSG_HEARTBEAT, null);
                }
                break;
            }

            case CONTENT_MSG_COMBAT_STATE:
            {
                CombatStateMessage combat = (CombatStateMessage)data;
                if (combat.sender == owner.id && (int)combat.type == 0 && state >= 2 && state <= 7)
                {
                    cancel();
                }
                break;
            }

            case (int)CONTROLLER_MSG_SYSTEM_EXIT:
                if (state != 1 && state != 0)
                {
                    SystemExitMessage exit = (SystemExitMessage)data;
                    MPlayer? player = FindPlayer(exit.client);
                    if (player != null && player.ship != null && player.get_ship_id() == target)
                    {
                        cancel();
                    }
                }
                break;

            case (int)CONTROLLER_MSG_OBJECT_DESTROYED:
            {
                if (state == 1 || state == 0)
                {
                    break;
                }

                ObjectDestroyedMessage destroyed = (ObjectDestroyedMessage)data;
                if (destroyed.@object == target)
                {
                    cancel();
                }
                else if (loot.contains(destroyed.@object))
                {
                    loot.remove(destroyed.@object);
                    if (loot.empty())
                    {
                        cancel();
                    }
                    else if ((state == 11 || state == 12) && timer < 0.0f)
                    {
                        timer = SCAN_LOOT_DELAY;
                    }

                    if (destroyed.killer != 0 && !IsInGroup(owner, destroyed.killer))
                    {
                        int type = (int)destroyed.type;
                        if (type >= 0 && type <= 2)
                        {
                            send_scan_event(24, destroyed.killer, 0, 1);
                        }
                        SetShipAttitude(owner.get_system(), owner.get_id(), destroyed.killer, true, true, REP_HOSTILE_MAXIMUM);
                    }
                }
                break;
            }

            case (int)CONTROLLER_MSG_TRACTORED:
            {
                TractoredMessage tractored = (TractoredMessage)data;
                if ((state != 11 && state != 12) || !loot.contains(tractored.loot))
                {
                    break;
                }

                if (tractored.ship == owner.id)
                {
                    if (state == 11 &&
                        (float)owner.get_cargo_occupied() / owner.get_cargo_hold_size() > SCAN_CARGO_FULL)
                    {
                        state = 12;
                    }
                    break;
                }

                if (!IsInGroup(owner, tractored.ship))
                {
                    send_scan_event(24, tractored.ship, 0, 1);
                    SetShipAttitude(owner.get_system(), owner.get_id(), tractored.ship, true, true, REP_HOSTILE_MAXIMUM);
                }
                break;
            }

            case (int)CONTROLLER_MSG_LOOT_CREATED:
            {
                LootCreatedMessage created = (LootCreatedMessage)data;
                if ((state == 11 || state == 12) && created.owner == target && created.good == good)
                {
                    loot.insert(created.id);
                    if (state == 11)
                    {
                        float occupied = (float)owner.get_cargo_occupied();
                        if (occupied / owner.get_cargo_hold_size() > SCAN_CARGO_FULL)
                        {
                            state = 12;
                            if (timer < 0.0f)
                            {
                                timer = SCAN_LOOT_DELAY;
                            }
                        }
                        else if (loot.size() == 1 && timer < 0.0f)
                        {
                            timer = SCAN_LOOT_DELAY;
                        }
                    }
                }
                break;
            }
        }

        return get_status();
    }

    public override int update(DirectiveList directives)
    {
        directives.CopyFrom(this.directives);
        this.directives.release_all();
        return get_status();
    }
}

internal static partial class ScanTask_cpp
{
    internal const float SCAN_LOOT_DELAY = 3.1f;
    internal const float SCAN_RESPONSE_TIME = 20.0f;
    internal const float SCAN_CARGO_FULL = 0.7f;
    internal const float ATTACK_RANGE = -1.0f;
}
