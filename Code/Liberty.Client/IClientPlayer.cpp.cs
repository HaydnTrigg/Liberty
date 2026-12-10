
namespace Liberty.Client;
using static Liberty.Client.IClientPlayer_cpp;

public partial class IClientImpl
{
    public override void CDPClientProxy__Disconnect(uint client)
    {
        if (SinglePlayer())
        {
            return;
        }

        bool wasConnected = serverConnected;
        clientID = 0;
        if (wasConnected)
        {
            serverConnectionLost = true;
        }
    }

    public override void Send_FLPACKET_SERVER_SETREPUTATION(uint client, FLPACKET_SETREPUTATION info)
    {
        if (!SinglePlayer())
        {
            Reputation.Vibe.EnsureExists(info.vibe);
            Reputation.Vibe.SetAttitudeTowardsPlayer(info.vibe, info.attitude);
            Reputation.Vibe.SetAffiliation(info.vibe, info.affiliation, false);
            return;
        }

        string buffer = "";
        string? name = Text.FromWide(info.name);
        if (info.secondName.strid != 0)
        {
            info.secondName.sprintf(ref buffer, 24);
            name = buffer;
        }

        uint rank = 0;
        Reputation.Vibe.GetRank(info.vibe, ref rank);
        Reputation.Relation[] relations = new Reputation.Relation[info.relations != null ? info.relations.Length : 0];
        for (int i = 0; i < relations.Length; i++)
        {
            relations[i].group = info.relations![i].group;
            relations[i].feelings = info.relations[i].feeling;
        }
        Reputation.Vibe.Set(info.vibe, info.affiliation, rank, info.relationCount,
            relations, info.firstName, info.secondName, name);
    }

    public override void Send_FLPACKET_SERVER_SET_MISSION_MESSAGE(uint client, FLPACKET_SETMISSIONMESSAGE info)
    {
        StoryStar_SetMissionMessage(info.text, info.type);
    }

    public override void Send_FLPACKET_SERVER_SETMISSIONOBJECTIVES(uint client, FLPACKET_SETMISSIONOBJECTIVES info)
    {
        for (StdMap<uint, MissionObjectives>.ReverseIterator it = missionObjectives.rbegin(); it != missionObjectives.rend(); ++it)
        {
            it.Value.second.Delete();
        }
        missionObjectives.clear();
        if ((info.title.strid == 0 || info.title.strid == 1) && Player_GetWaypointCount() > 0 &&
            (info.missionType == MISSION_WAYPOINTS_7 || info.missionType == MISSION_WAYPOINTS_8))
        {
            return;
        }

        if (info.objectiveCount != 0)
        {
            MissionObjectives entry = missionObjectives[info.missionId];
            entry.objectives.reserve((int)info.objectiveCount);
            for (uint i = 0; i < info.objectiveCount; i++)
            {
                MissionObjective objective = new MissionObjective();
                objective.text.CopyFrom(info.objectives![i].text);
                objective.state = info.objectives[i].state;
                entry.objectives.push_back(objective);
            }
            entry.title.CopyFrom(info.title);
            entry.missionType = info.missionType;
            entry.text.CopyFrom(info.text);
        }
        StoryStar_ShowChangedObjectives();
    }

    public override void Send_FLPACKET_SERVER_SETMISSIONOBJECTIVESTATE(uint client, FLPACKET_SETMISSIONOBJECTIVESTATE info)
    {
        var it = missionObjectives.find(info.missionId);
        if (it != missionObjectives.end() && info.objective < it.Value.second.objectives.size())
        {
            it.Value.second.objectives[info.objective].state = info.state;
        }
    }

    public override void Send_FLPACKET_SERVER_MARKOBJ(uint client, uint @object, uint mark)
    {
        GameObject? target = ObjDB_FindByID(@object, (int)OBJDB_SHIP);
        if (target == null)
        {
            target = ObjDB_FindByID(@object, (int)OBJDB_SOLAR);
        }
        if (target == null)
        {
            target = ObjDB_FindByID(@object, (int)OBJDB_LOOT);
        }
        if (target != null)
        {
            ((Simple)target).set_listed((int)mark);
        }
    }

    public override void Send_FLPACKET_SERVER_SETCASH(uint client, uint cash)
    {
        Player_SetCash((int)cash, false);
    }

    public override void PlayerInitiateTrade(uint client, uint target)
    {
        NeuroNet_CloseWindow();
        Win3D_CreateWindow("NN_Trade", "NN_Trade", null, 0);
        tradeWindow!.move_to(new Vector(0.0f, 0.35f, -1.4f));
        tradeWindow.show();
        tradeWindow.set_other_ship(target);
        Chat_RemoveTradeRequest(target);
    }

    public override void PlayerAcceptTrade(uint client, uint ship, bool accept)
    {
        if (tradeWindow != null)
        {
            if (ship != playerShip)
            {
                tradeWindow.show_other_acceptance(accept);
            }
            else
            {
                tradeWindow.show_own_acceptance(accept);
            }
        }
    }

    public override void PlayerTradeTarget(uint client, uint result)
    {
        if (tradeWindow != null)
        {
            if (result == 1)
            {
                GameObject? @object = ObjDB_FindByID(playerShip, (int)OBJDB_SHIP);
                if (@object != null)
                {
                    CShip? ship = CShip.cast(Ship.cast(@object)!.CBase_state.cobj);
                    ship!.sync_cargo(Player_GetEquipment()!);
                }
            }
            tradeWindow.handle_message(WIN_COMMAND_HIDE, 0, 0);
        }
        tradeRequestSent = false;
    }

    public override void PlayerSetTradeMoney(uint client, uint ship, uint money)
    {
        if (tradeWindow != null)
        {
            if (ship != playerShip)
            {
                tradeWindow.set_other_money(money);
            }
            tradeWindow.show_other_acceptance(false);
            tradeWindow.show_own_acceptance(false);
        }
    }

    public override void PlayerAddTradeEquip(uint client, uint ship, EquipDesc item)
    {
        if (tradeWindow != null)
        {
            if (ship != playerShip)
            {
                tradeWindow.add_other_item(item);
            }
            tradeWindow.show_other_acceptance(false);
            tradeWindow.show_own_acceptance(false);
        }
    }

    public override void PlayerRemoveTradeEquip(uint client, uint ship, EquipDesc item)
    {
        if (tradeWindow != null)
        {
            if (ship != playerShip)
            {
                tradeWindow.remove_other_item(item);
            }
            tradeWindow.show_other_acceptance(false);
            tradeWindow.show_own_acceptance(false);
        }
    }

    public override void PlayerRequestTrade(uint client, uint ship)
    {
        GameObject? @object = ObjDB_FindByID(ship, (int)OBJDB_SHIP);
        if (@object != null && @object.kind == (int)OBJDB_SHIP)
        {
            ((Ship)@object).tradeRequested = true;
            Chat_AddTradeRequest(ship);
        }
    }

    public override void PlayerStopTradeRequest(uint client, uint ship)
    {
        GameObject? @object = ObjDB_FindByID(ship, (int)OBJDB_SHIP);
        if (@object != null && @object.kind == (int)OBJDB_SHIP)
        {
            ((Ship)@object).tradeRequested = false;
            Chat_RemoveTradeRequest(ship);
        }
        tradeRequestSent = false;
    }

    public virtual void DispatchChat(CHAT_ID to, CHAT_ID from, uint size, object? rdl)
    {
        Chat_Receive(from, (byte[]?)rdl, size);
    }

    public override void Send_FLPACKET_SERVER_PLAYERLIST(uint client, string? name, uint player, sbyte quiet)
    {
        Chat_AddMember(name, player, quiet == 0);
    }

    public override void PlayerIsLeavingServer(uint client, uint player)
    {
        Chat_RemoveMember(player, true);
    }
}

internal static partial class IClientPlayer_cpp
{
    internal const byte MISSION_WAYPOINTS_7 = 7;
    internal const byte MISSION_WAYPOINTS_8 = 8;
}
