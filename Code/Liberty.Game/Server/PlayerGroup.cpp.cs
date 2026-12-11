
namespace Liberty.Game.Server;
using static Liberty.Game.Server.PlayerGroup_cpp;

public partial class CPlayerGroup
{
    public CPlayerGroup()
    {
        id = ++ServerModule.Current.s_uiGroupID;
    }

    protected virtual void Destruct()
    {
        ServerModule module = ServerModule.Current;
        if (id == module.s_uiGroupID)
        {
            module.s_uiGroupID--;
        }
    }

    public void Delete() => Destruct();

    public void AddMember(uint client)
    {
        PlayerData player = ServerModule.Current.Players[client];

        foreach (uint member in members)
        {
            SendGroupMessage(member, GroupMessageType.MEMBER_ADDED, client);
        }
        foreach (uint member in members)
        {
            SendGroupMessage(client, GroupMessageType.MEMBER_ADDED, member);
        }

        uint mission = 0;
        foreach (uint member in members)
        {
            if (ServerModule.Current.Players[member].missionID != 0)
            {
                mission = ServerModule.Current.Players[member].missionID;
                break;
            }
        }
        uint setBy = 0;
        foreach (uint member in members)
        {
            if (ServerModule.Current.Players[member].missionSetBy != 0)
            {
                setBy = ServerModule.Current.Players[member].missionSetBy;
                break;
            }
        }

        if (player.missionID != 0 && mission == 0)
        {
            mission = player.missionID;
            setBy = player.missionSetBy;
            foreach (uint member in members)
            {
                ServerModule.Current.Players[member].missionID = mission;
                ServerModule.Current.Players[member].missionSetBy = setBy;
                ServerModule.Current.pClient.Send_FLPACKET_SERVER_MISCOBJUPDATE_GROUP_MISSION(member, mission, setBy);
            }
        }
        else
        {
            player.missionID = mission;
            player.missionSetBy = setBy;
            ServerModule.Current.pClient.Send_FLPACKET_SERVER_MISCOBJUPDATE_GROUP_MISSION(client, mission, setBy);
        }

        members.Add(client);
        ServerModule.Current.Players.SendGroupID(client, id);
        player.group = this;

        uint who = client;
        SendControllerMessage((int)ControllerMessage.CONTROLLER_MSG_GROUP_MEMBER_ADDED, who);

        SetShipGroup(player, id);
    }

    public void DelMember(uint client)
    {
        if (!members.Contains(client))
        {
            return;
        }

        uint who = client;
        SendControllerMessage((int)ControllerMessage.CONTROLLER_MSG_GROUP_MEMBER_REMOVED, who);
        members.Remove(client);

        PlayerData player = ServerModule.Current.Players[client];
        foreach (uint member in members)
        {
            SendGroupMessage(member, GroupMessageType.MEMBER_LEFT, client);
        }
        SendGroupMessage(client, GroupMessageType.YOU_LEFT, client);

        player.missionID = 0;
        player.missionSetBy = 0;
        ServerModule.Current.pClient.Send_FLPACKET_SERVER_MISCOBJUPDATE_GROUP_MISSION(client, 0, 0);
        CMissionObjectives objectives = new CMissionObjectives();
        ServerModule.Current.pClient.Send_FLPACKET_SERVER_SETMISSIONOBJECTIVES(client, objectives);

        ServerModule.Current.Players.SendGroupID(client, 0);
        player.group = null;

        SetShipGroup(player, 0);
    }

    public uint GetMemberCount()
    {
        return (uint)members.Count;
    }

    public bool IsMember(uint client)
    {
        return members.Contains(client);
    }

    public void AddInvite(uint client)
    {
        invites.Add(client);
    }

    public void DelInvite(uint client)
    {
        invites.Remove(client);
    }

    public bool IsInvited(uint client)
    {
        return invites.Contains(client);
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

    public void DeliverChat(uint size, byte[]? rdl)
    {
        foreach (uint member in members)
        {
            ServerModule.Current.pChatClient.DispatchChat(member, CHATID_GROUP, size, rdl);
        }
    }

    public void SetMissionMessage(CSetMissionMessage message)
    {
        foreach (uint member in members)
        {
            ServerModule.Current.pClient.Send_FLPACKET_SERVER_SET_MISSION_MESSAGE(member, message);
        }
    }

    public void StoreMemberList(global::System.Collections.Generic.List<uint> list)
    {
        list.AddRange(members);
    }

    public void RewardMembers(int money)
    {
        foreach (uint member in members)
        {
            ServerModule.Current.Players[member].adjust_cash(money, true);
        }
    }

    public uint GetMember(int index)
    {
        if (index < 0 || (uint)index >= (uint)members.Count)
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
        if (ServerModule.Current.SysMap.TryGetValue(player.system, out StarSystem? playerSystem))
        {
            playerSystem.ship_group_changed(player.ship);
        }
    }
}
