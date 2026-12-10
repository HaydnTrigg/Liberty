
namespace Liberty.Game.Content;
using static Liberty.Game.Content.Sequences_cpp;

public partial class GcsSequence
{
    protected virtual void Destruct()
    {
        foreach (GcsLine? line in lines)
        {
            line.Delete();
        }
    }

    public void Delete() => Destruct();

    public virtual void start()
    {
        if (!lines.empty())
        {
            lines.front().send();
        }
    }

    public virtual bool comm_done(CommCompleteMessage comm)
    {
        for (StdVector<GcsLine?>.Iterator it = lines.begin(); it != lines.end(); ++it)
        {
            if (it.Value.is_done(comm))
            {
                it.Value.Delete();
                it = lines.erase(it);

                if (it != lines.end() && it.Value.can_send())
                {
                    it.Value.send();
                }
                else
                {
                    done = true;
                }
                return true;
            }
        }
        return false;
    }
}

public static partial class Globals
{
    public static bool AddSequenceLine(GcsSequence sequence, ref SystemInfo? system, GcsLine? line)
    {
        if (!line.can_send())
        {
            line.Delete();
            system = null;
            return false;
        }

        sequence.lines.push_back(line);
        return true;
    }
}

public partial class GcsDockHailSequence
{
    public GcsDockHailSequence(GcsCommEvent? @event)
    {
        system = @event.system;
        sender = @event.sender;
        receiver = @event.receiver;

        lines.reserve(4);

        int rep = 0;
        Pub.SpaceObj.GetRep(receiver, ref rep);

        ObjDistance? station = system.find_object(sender);
        if (station == null)
        {
            system = null;
            return;
        }

        RepInstance? instance = station.rep;
        if (instance == null)
        {
            return;
        }

        float attitude = 0;
        Pub.Reputation.GetAttitude(instance.get_rep(), rep, ref attitude);

        if (!AddSequenceLine(this, ref system, new GcsDockHail(system, sender, receiver, attitude)))
        {
            return;
        }

        NpcShip? npc = system.find_npc_ship(receiver);
        if (npc == null || !npc.is_space_pop())
        {
            return;
        }

        if (!(attitude > REP_HOSTILE))
        {
            AddSequenceLine(this, ref system, new GcsDockHailAngry(system, receiver, sender));
            return;
        }

        if (!AddSequenceLine(this, ref system, new GcsDockHailAnswer(system, receiver, sender)) ||
            !AddSequenceLine(this, ref system, new GcsDockHailReceived(system, sender, receiver)))
        {
            return;
        }

        switch (npc.get_behavior_type())
        {
            case MB_TRADE:
                if (AddSequenceLine(this, ref system, new GcsTradeHome(system, receiver, sender)))
                {
                    GcsLine cargo = new GcsTradeCargo(system, receiver, sender);
                    if (cargo.can_send())
                    {
                        lines.push_back(cargo);
                    }
                    else
                    {
                        cargo.Delete();
                        AddSequenceLine(this, ref system, new GcsGoingTo(system, receiver, sender));
                    }
                }
                break;

            case MB_PATROL_PATH:
                if (AddSequenceLine(this, ref system, new GcsPatrolHome(system, receiver, sender)) &&
                    AddSequenceLine(this, ref system, new GcsGoingTo(system, receiver, sender)))
                {
                    AddSequenceLine(this, ref system, new GcsPatrolWaypoints(system, receiver, sender));
                }
                break;

            case MB_WANDER:
                if (AddSequenceLine(this, ref system, new GcsPatrolHome(system, receiver, sender)))
                {
                    AddSequenceLine(this, ref system, new GcsGoingTo(system, receiver, sender));
                }
                break;
        }
    }

    public override bool is_valid()
    {
        return system != null && system.find_ship(receiver) != null && system.find_object(sender) != null;
    }
}

public partial class GcsPlayerHailSequence
{
    public GcsPlayerHailSequence(GcsPlayerHailEvent? @event)
    {
        system = @event.system;
        player = @event.player;
        npc = @event.npc;

        lines.reserve(2);

        NpcShip? speaker = npc;
        if (npc.leader != -1)
        {
            NpcDirectives? leader = FindGroupLeader(npc.leader);
            if (leader != null && FindPlayerByShip(leader.get_id()) == null)
            {
                speaker = (NpcShip)leader;
            }
        }

        float attitude = 0;
        Pub.Reputation.GetAttitude(speaker.rep.get_rep(), player.get_rep(), ref attitude);
        if (!(attitude >= REP_HOSTILE) || !speaker.is_space_pop())
        {
            return;
        }

        uint ship = player.get_ship().get_id();
        if (speaker.is_in_combat())
        {
            AddSequenceLine(this, ref system, new GcsHailCombatBlowoff(system, speaker.get_id(), ship));
            return;
        }

        if (player == speaker.get_hailed_by() &&
            GetTimeDifference(speaker.get_hail_time(), Globals.GetGameTime()) < HAIL_REPEAT_TIME)
        {
            speaker.set_hailed_by(player);
            AddSequenceLine(this, ref system, new GcsHailBlowoff(system, speaker.get_id(), ship));
            return;
        }

        speaker.set_hailed_by(player);
        if (!AddSequenceLine(this, ref system, new GcsThisIs(system, speaker.get_id(), player.get_ship_id())))
        {
            return;
        }

        switch (speaker.get_behavior_type())
        {
            case MB_TRADE:
                if (AddSequenceLine(this, ref system, new GcsTradeHome(system, speaker.get_id(), ship)))
                {
                    GcsLine cargo = new GcsTradeCargo(system, speaker.get_id(), ship);
                    if (cargo.can_send())
                    {
                        lines.push_back(cargo);
                    }
                    else
                    {
                        cargo.Delete();
                        AddSequenceLine(this, ref system, new GcsGoingTo(system, speaker.get_id(), ship));
                    }
                }
                break;

            case MB_PATROL_PATH:
                if (AddSequenceLine(this, ref system, new GcsPatrolHome(system, speaker.get_id(), ship)) &&
                    AddSequenceLine(this, ref system, new GcsGoingTo(system, speaker.get_id(), ship)))
                {
                    AddSequenceLine(this, ref system, new GcsPatrolWaypoints(system, speaker.get_id(), ship));
                }
                break;

            case MB_WANDER:
                AddSequenceLine(this, ref system, new GcsPatrolHome(system, speaker.get_id(), ship));
                break;
        }
    }
}

public partial class GcsScanSequence
{
    public GcsScanSequence(GcsScanEvent? @event)
    {
        system = @event.system;
        scanner = @event.receiver;
        target = @event.target;

        lines.reserve(2);

        GcsLine? line = null;
        switch (@event.get_type())
        {
            case 17:
                line = new GcsScanAnnounce(system, scanner, target);
                break;

            case 18:
                line = new GcsScanNothingFound(system, scanner, target);
                break;

            case 19:
                line = new GcsScanOrderDrop(system, scanner, target);
                break;

            case 20:
                if (FindPlayerByShip(target) != null)
                {
                    line = new GcsScanHappy(system, scanner, target);
                }
                else
                {
                    line = new GcsScanComply(system, target, scanner);
                    if (line.can_send())
                    {
                        lines.push_back(line);
                        line = new GcsScanHappy(system, scanner, target);
                    }
                }
                break;

            case 21:
                if (FindPlayerByShip(target) == null)
                {
                    line = new GcsScanRefuse(system, target, scanner);
                }
                break;

            case 22:
                line = new GcsScanAngry(system, scanner, target);
                break;

            case 24:
                line = new GcsScanLootDestroyed(system, scanner, @event.loot);
                break;
        }

        if (line != null)
        {
            AddSequenceLine(this, ref system, line);
        }
    }
}

public partial class GcsDockSequence
{
    public GcsDockSequence(GcsDockEvent? @event)
    {
        system = @event.system;
        station = @event.sender;
        ship = @event.receiver;
        number = @event.number;
        dock_type = @event.dock_type;
        response = @event.response;
        cleared = @event.cleared;

        lines.reserve(2);

        uint type = 0;
        Pub.SpaceObj.GetType(station, ref type);
        switch (type)
        {
            case OBJ_TRADELANE_RING:
            {
                NpcShip? npc = system.find_npc_ship(ship);
                if (npc != null && npc.is_space_pop() && InGroup(npc) && IsFormationLeader(npc))
                {
                    AddSequenceLine(this, ref system, new GcsTradeLaneStart(system, ship, 0));
                }
            }
            break;

            case OBJ_AIRLOCK_GATE:
                break;

            case OBJ_JUMP_GATE:
            case OBJ_JUMP_HOLE:
            {
                NpcShip? npc = system.find_npc_ship(ship);
                if (npc == null || !npc.is_space_pop() || !InGroup(npc) || !IsFormationLeader(npc))
                {
                    break;
                }

                uint destination = 0, gate = 0;
                Pub.SpaceObj.GetJumpTarget(station, ref destination, ref gate);
                if (response != 4)
                {
                    AddSequenceLine(this, ref system, new GcsJumpGateDelayed(system, ship, 0, destination));
                }
                else if (!cleared || AddSequenceLine(this, ref system, new GcsJumpGateReady(system, ship, 0)))
                {
                    AddSequenceLine(this, ref system, new GcsJumpGateOpen(system, ship, 0, destination));
                }
            }
            break;

            default:
            {
                NpcShip? npc = system.find_npc_ship(ship);
                if (cleared)
                {
                    AddSequenceLine(this, ref system, new GcsDockCleared(system, station, ship, dock_type));
                    return;
                }

                if (npc != null && npc.is_space_pop())
                {
                    if (InGroup(npc) && IsFormationLeader(npc) &&
                        !AddSequenceLine(this, ref system, new GcsTradeLaneStop(system, ship, 0)))
                    {
                        return;
                    }
                    if (!AddSequenceLine(this, ref system, new GcsDockRequest(system, ship, station, dock_type)))
                    {
                        return;
                    }
                }

                switch (response)
                {
                    case 4:
                        AddSequenceLine(this, ref system, new GcsDockGranted(system, station, ship, dock_type, number));
                        break;

                    case 3:
                        AddSequenceLine(this, ref system, new GcsDockStandby(system, station, ship));
                        break;

                    case 2:
                        AddSequenceLine(this, ref system, new GcsDockDenied(system, station, ship, dock_type));
                        break;

                    case 0:
                        AddSequenceLine(this, ref system, new GcsDockHostile(system, station, ship));
                        break;
                }
            }
            break;
        }
    }

    public override bool is_valid()
    {
        return system != null && system.find_ship(ship) != null && system.find_object(station) != null;
    }
}

public partial class GcsTalkSequence
{
    public GcsTalkSequence(GcsChatterEvent? @event)
    {
        system = @event.system;
        npc = @event.npc;
        topic = @event.variant;

        lines.reserve(1);

        int type = npc.get_behavior_type();
        if (type == MB_TRADE)
        {
            switch (topic)
            {
                case 0:
                {
                    uint good = ((TradeBehavior)npc.get_behavior()).get_good();
                    if (good != 0 && RandomIndex(2) == 0)
                    {
                        AddSequenceLine(this, ref system, new GcsTalkCargo(system, npc.get_id(), 0, good));
                    }
                    else
                    {
                        AddSequenceLine(this, ref system, new GcsTradeSimple(system, npc.get_id(), 0));
                    }
                }
                break;

                case 1:
                {
                    StdVector<NpcDirectives?> wing = new();
                    CollectWing(wing, npc.leader);
                    if (wing.size() > 1)
                    {
                        AddStatusLines(this, ref system, npc, wing);
                    }
                    else
                    {
                        AddSequenceLine(this, ref system, new GcsTradeSimple(system, npc.get_id(), 0));
                    }
                }
                break;

                case 2:
                    AddSequenceLine(this, ref system, new GcsTradeRumor(system, npc.get_id(), 0));
                    break;
            }
        }
        else if (type == MB_PATROL_PATH || type == MB_WANDER)
        {
            switch (topic)
            {
                case 0:
                    AddSequenceLine(this, ref system, new GcsFidgetPatrol(system, npc.get_id(), 0));
                    break;

                case 1:
                {
                    StdVector<NpcDirectives?> wing = new();
                    CollectWing(wing, npc.leader);
                    if (wing.size() <= 1)
                    {
                        AddSequenceLine(this, ref system, new GcsFidgetPatrol(system, npc.get_id(), 0));
                    }
                    else if (type == MB_WANDER || RandomIndex(2) != 0)
                    {
                        AddStatusLines(this, ref system, npc, wing);
                    }
                    else if (AddSequenceLine(this, ref system, new GcsWaypointQuery(system, wing[1].get_id(), npc.get_id())))
                    {
                        AddSequenceLine(this, ref system, new GcsWaypointAnswer(system, npc.get_id(), wing[1].get_id()));
                    }
                }
                break;

                case 2:
                    AddSequenceLine(this, ref system, new GcsPatrolRumor(system, npc.get_id(), 0));
                    break;
            }
        }
    }
}

public partial class GcsLaunchSequence
{
    public GcsLaunchSequence(GcsLaunchEvent? @event)
    {
        system = @event.system;
        station = @event.sender;
        ship = @event.receiver;
        number = @event.number;
        dock_type = @event.dock_type;

        lines.reserve(2);

        if (AddSequenceLine(this, ref system, new GcsDockLaunch(system, station, ship, dock_type)) &&
            FindPlayerByShip(ship) == null)
        {
            AddSequenceLine(this, ref system, new GcsAcknowledge(system, ship, station));
        }
    }
}

internal static partial class Sequences_cpp
{
    internal const double HAIL_REPEAT_TIME = 15.0;

    internal static void AddStatusLines(GcsSequence sequence, ref SystemInfo? system, NpcShip? npc, StdVector<NpcDirectives?> wing)
    {
        if (!AddSequenceLine(sequence, ref system, new GcsAskStatus(system, npc.get_id(), 0)))
        {
            return;
        }

        for (StdVector<NpcDirectives?>.Iterator it = wing.begin() + 1; it != wing.end(); ++it)
        {
            if (!AddSequenceLine(sequence, ref system, new GcsSayStatus(system, it.Value.get_id(), npc.get_id())))
            {
                return;
            }
        }
    }
}
