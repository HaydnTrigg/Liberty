
namespace Liberty.Game.Server;
using static Liberty.Game.Server.PlayerGroup_cpp;

public partial class CPlayerGroup
{
    public CPlayerGroup()
    {
        id = ++s_uiGroupID;
        s_GroupIDToGroupPtrMap[id] = this;
    }

    protected virtual void Destruct()
    {
        if (id == s_uiGroupID)
        {
            s_uiGroupID--;
        }
        s_GroupIDToGroupPtrMap.erase(id);
    }

    public void Delete() => Destruct();

    public static CPlayerGroup? FromGroupID(uint id)
    {
        var it = s_GroupIDToGroupPtrMap.find(id);
        return it != s_GroupIDToGroupPtrMap.end() ? it.Value.second : null;
    }

    public bool AddMember(uint client)
    {
        PlayerData player = Players[client];

        foreach (uint member in members)
        {
            SendGroupMessage(member, GROUP_MEMBER_ADDED, client);
        }
        foreach (uint member in members)
        {
            SendGroupMessage(client, GROUP_MEMBER_ADDED, member);
        }

        uint mission = 0;
        foreach (uint member in members)
        {
            if (Players[member].missionID != 0)
            {
                mission = Players[member].missionID;
                break;
            }
        }
        uint setBy = 0;
        foreach (uint member in members)
        {
            if (Players[member].missionSetBy != 0)
            {
                setBy = Players[member].missionSetBy;
                break;
            }
        }

        if (player.missionID != 0 && mission == 0)
        {
            mission = player.missionID;
            setBy = player.missionSetBy;
            foreach (uint member in members)
            {
                Players[member].missionID = mission;
                Players[member].missionSetBy = setBy;
                pClient.Send_FLPACKET_SERVER_MISCOBJUPDATE_7(member, mission, setBy);
            }
        }
        else
        {
            player.missionID = mission;
            player.missionSetBy = setBy;
            pClient.Send_FLPACKET_SERVER_MISCOBJUPDATE_7(client, mission, setBy);
        }

        members.insert(client);
        Players.SendGroupID(client, id);
        player.group = this;

        uint who = client;
        SendControllerMessage((int)ControllerMessage.CONTROLLER_MSG_GROUP_MEMBER_ADDED, who);

        SetShipGroup(player, id);
        return true;
    }

    public bool DelMember(uint client)
    {
        var found = members.find(client);
        if (found == members.end())
        {
            return false;
        }

        uint who = client;
        SendControllerMessage((int)ControllerMessage.CONTROLLER_MSG_GROUP_MEMBER_REMOVED, who);
        members.erase(found);

        PlayerData player = Players[client];
        foreach (uint member in members)
        {
            SendGroupMessage(member, GROUP_MEMBER_LEFT, client);
        }
        SendGroupMessage(client, GROUP_YOU_LEFT, client);

        player.missionID = 0;
        player.missionSetBy = 0;
        pClient.Send_FLPACKET_SERVER_MISCOBJUPDATE_7(client, 0, 0);
        CMissionObjectives objectives = new CMissionObjectives();
        pClient.Send_FLPACKET_SERVER_SETMISSIONOBJECTIVES(client, objectives);

        Players.SendGroupID(client, 0);
        player.group = null;

        SetShipGroup(player, 0);
        return true;
    }

    public uint GetMemberCount()
    {
        return (uint)members.size();
    }

    public bool IsMember(uint client)
    {
        return members.find(client) != members.end();
    }

    public bool AddInvite(uint client)
    {
        invites.insert(client);
        return true;
    }

    public bool DelInvite(uint client)
    {
        var it = invites.find(client);
        if (it == invites.end())
        {
            return false;
        }
        invites.erase(it);
        return true;
    }

    public uint GetInviteCount()
    {
        return (uint)invites.size();
    }

    public bool IsInvited(uint client)
    {
        return invites.find(client) != invites.end();
    }

    public void HandleClientLogout(uint client)
    {
        DelInvite(client);
        DelMember(client);
        if (GetMemberCount() == 0)
        {
            Delete();
            return;
        }
    }

    public void SendGroup(BaseGroupMessage.Type type, uint client)
    {
        foreach (uint member in members)
        {
            SendGroupMessage(member, type, client);
        }
    }

    public void SendChat(int style, string? format, params object?[] args)
    {
        string text = Text.Fit(CFormat.Swprintf(format!, args), 1023);

        foreach (uint member in members)
        {
            SendChatText((ushort)style, member, "%s", text);
        }
    }

    public void DeliverChat(uint size, object? rdl)
    {
        foreach (uint member in members)
        {
            pChatClient.DispatchChat(member, CHATID_GROUP, size, rdl);
        }
    }

    public void SetMissionObjectives(CMissionObjectives objectives)
    {
        foreach (uint member in members)
        {
            pClient.Send_FLPACKET_SERVER_SETMISSIONOBJECTIVES(member, objectives);
        }
    }

    public void SetMissionMessage(CSetMissionMessage message)
    {
        foreach (uint member in members)
        {
            pClient.Send_FLPACKET_SERVER_SET_MISSION_MESSAGE(member, message);
        }
    }

    public void StoreMemberList(StdVector<uint> list)
    {
        foreach (uint member in members)
        {
            list.push_back(member);
        }
    }

    public void RewardMembers(int money)
    {
        foreach (uint member in members)
        {
            Players[member].adjust_cash(money, true);
        }
    }

    public uint GetMissionID()
    {
        foreach (uint member in members)
        {
            if (Players[member].missionID != 0)
            {
                return Players[member].missionID;
            }
        }
        return 0;
    }

    public uint GetMissionSetBy()
    {
        foreach (uint member in members)
        {
            if (Players[member].missionSetBy != 0)
            {
                return Players[member].missionSetBy;
            }
        }
        return 0;
    }

    public void SetMissionID(uint mission, uint set_by)
    {
        foreach (uint member in members)
        {
            Players[member].missionID = mission;
            Players[member].missionSetBy = set_by;
            pClient.Send_FLPACKET_SERVER_MISCOBJUPDATE_7(member, mission, set_by);
        }
    }

    public uint GetMember(int index)
    {
        if (index < 0 || (uint)index >= (uint)members.size())
        {
            return 0;
        }
        foreach (uint member in members)
        {
            if (index == 0)
            {
                return member;
            }
            index--;
        }
        return 0;
    }
}

internal static partial class PlayerGroup_cpp
{
    internal const BaseGroupMessage.Type GROUP_MEMBER_ADDED = (BaseGroupMessage.Type)6;
    internal const BaseGroupMessage.Type GROUP_YOU_LEFT = (BaseGroupMessage.Type)7;
    internal const BaseGroupMessage.Type GROUP_MEMBER_LEFT = (BaseGroupMessage.Type)8;

    internal static void SetShipGroup(PlayerData player, uint group)
    {
        GameObject? @object = null;
        StarSystem? system = null;
        if (!FindObject(player.ship, ref @object, ref system) || @object == null)
        {
            return;
        }

        IObjRW found = @object;
        CShip? ship = CObjectCast<CShip>(found.cobject());
        if (ship == null)
        {
            return;
        }

        ship.groupID = group;
        var it = SysDB.SysMap.find(player.system);
        if (it != SysDB.SysMap.end())
        {
            it.Value.second.ship_group_changed(player.ship);
        }
    }
}
