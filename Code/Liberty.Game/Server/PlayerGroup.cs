using Liberty.Game.Server.Players;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Server;

public class PlayerGroup
{
    public uint GetId()
    {
        return Id;
    }

    public bool IsFull()
    {
        return Members.Count >= 8;
    }

    protected uint Id;
    protected global::System.Collections.Generic.SortedSet<uint> Members = new();
    protected global::System.Collections.Generic.SortedSet<uint> Invites = new();

    public PlayerGroup()
    {
        Id = ++ServerModule.Current._lastGroupId;
    }

    protected virtual void Destruct()
    {
        ServerModule module = ServerModule.Current;
        if (Id == module._lastGroupId)
        {
            module._lastGroupId--;
        }
    }

    public void Delete() => Destruct();

    public void AddMember(uint client)
    {
        PlayerData player = ServerModule.Current.Players[client];

        foreach (uint member in Members)
        {
            ServerChat.SendGroupMessage(member, GroupMessageType.MemberAdded, client);
        }
        foreach (uint member in Members)
        {
            ServerChat.SendGroupMessage(client, GroupMessageType.MemberAdded, member);
        }

        uint mission = 0;
        foreach (uint member in Members)
        {
            if (ServerModule.Current.Players[member].MissionId != 0)
            {
                mission = ServerModule.Current.Players[member].MissionId;
                break;
            }
        }
        uint setBy = 0;
        foreach (uint member in Members)
        {
            if (ServerModule.Current.Players[member].MissionSetBy != 0)
            {
                setBy = ServerModule.Current.Players[member].MissionSetBy;
                break;
            }
        }

        if (player.MissionId != 0 && mission == 0)
        {
            mission = player.MissionId;
            setBy = player.MissionSetBy;
            foreach (uint member in Members)
            {
                ServerModule.Current.Players[member].MissionId = mission;
                ServerModule.Current.Players[member].MissionSetBy = setBy;
                ServerModule.Current._client.SendGroupMission(member, mission, setBy);
            }
        }
        else
        {
            player.MissionId = mission;
            player.MissionSetBy = setBy;
            ServerModule.Current._client.SendGroupMission(client, mission, setBy);
        }

        Members.Add(client);
        ServerModule.Current.Players.SendGroupId(client, Id);
        player.Group = this;

        uint who = client;
        Controllers.SendToAll((int)ControllerMessage.GroupMemberAdded, who);

        SetShipGroup(player, Id);
    }

    public void RemoveMember(uint client)
    {
        if (!Members.Contains(client))
        {
            return;
        }

        uint who = client;
        Controllers.SendToAll((int)ControllerMessage.GroupMemberRemoved, who);
        Members.Remove(client);

        PlayerData player = ServerModule.Current.Players[client];
        foreach (uint member in Members)
        {
            ServerChat.SendGroupMessage(member, GroupMessageType.MemberLeft, client);
        }
        ServerChat.SendGroupMessage(client, GroupMessageType.YouLeft, client);

        player.MissionId = 0;
        player.MissionSetBy = 0;
        ServerModule.Current._client.SendGroupMission(client, 0, 0);
        ServerMissionObjectives objectives = new ServerMissionObjectives();
        ServerModule.Current._client.SendSetMissionObjectives(client, objectives);

        ServerModule.Current.Players.SendGroupId(client, 0);
        player.Group = null;

        SetShipGroup(player, 0);
    }

    public uint GetMemberCount()
    {
        return (uint)Members.Count;
    }

    public bool IsMember(uint client)
    {
        return Members.Contains(client);
    }

    public void AddInvite(uint client)
    {
        Invites.Add(client);
    }

    public void RemoveInvite(uint client)
    {
        Invites.Remove(client);
    }

    public bool IsInvited(uint client)
    {
        return Invites.Contains(client);
    }

    public void HandleClientLogout(uint client)
    {
        RemoveInvite(client);
        RemoveMember(client);
        if (GetMemberCount() == 0)
        {
            Delete();
            return;
        }
    }

    public void DeliverChat(uint size, byte[]? rdl)
    {
        foreach (uint member in Members)
        {
            ServerModule.Current._chatClient.DispatchChat(member, ChatId.Group, size, rdl);
        }
    }

    public void SetMissionMessage(SetMissionMessage message)
    {
        foreach (uint member in Members)
        {
            ServerModule.Current._client.SendSetMissionMessage(member, message);
        }
    }

    public void StoreMemberList(global::System.Collections.Generic.List<uint> members)
    {
        members.AddRange(Members);
    }

    public void RewardMembers(int money)
    {
        foreach (uint member in Members)
        {
            ServerModule.Current.Players[member].AdjustCash(money, true);
        }
    }

    public uint GetMember(int index)
    {
        if (index < 0 || (uint)index >= (uint)Members.Count)
        {
            return 0;
        }
        foreach (uint member in Members)
        {
            if (index == 0)
            {
                return member;
            }
            index--;
        }
        return 0;
    }

    internal static void SetShipGroup(PlayerData player, uint group)
    {
        ServerObject? @object = null;
        StarSystem? system = null;
        if (!ServerSpace.FindObject(player.Ship, ref @object, ref system) || @object == null)
        {
            return;
        }

        SpaceObject found = @object;
        Ship? ship = ObjectCast.To<Ship>(found.GetCommonObject());
        if (ship == null)
        {
            return;
        }

        ship.PlayerGroupId = group;
        if (ServerModule.Current._systemMap.TryGetValue(player.System, out StarSystem? playerSystem))
        {
            playerSystem.ShipGroupChanged(player.Ship);
        }
    }
}
