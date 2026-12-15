using Liberty.Game.Server.Players;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Server;

public class PlayerGroup
{
    public const int MaximumMembers = 8;

    public uint GetId()
    {
        return Id;
    }

    public bool IsFull()
    {
        return Members.Count >= MaximumMembers;
    }

    protected uint Id;
    protected global::System.Collections.Generic.SortedSet<ClientId> Members = new();
    protected global::System.Collections.Generic.SortedSet<ClientId> Invites = new();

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

    public void AddMember(ClientId client)
    {
        PlayerData player = ServerModule.Current.Players[client];

        foreach (ClientId member in Members)
        {
            ServerChat.SendGroupMessage(member, GroupMessageType.MemberAdded, client);
        }
        foreach (ClientId member in Members)
        {
            ServerChat.SendGroupMessage(client, GroupMessageType.MemberAdded, member);
        }

        uint mission = 0;
        foreach (ClientId member in Members)
        {
            if (ServerModule.Current.Players[member].MissionId != 0)
            {
                mission = ServerModule.Current.Players[member].MissionId;
                break;
            }
        }
        ClientId setBy = ClientId.None;
        foreach (ClientId member in Members)
        {
            if (ServerModule.Current.Players[member].MissionSetBy != ClientId.None)
            {
                setBy = ServerModule.Current.Players[member].MissionSetBy;
                break;
            }
        }

        if (player.MissionId != 0 && mission == 0)
        {
            mission = player.MissionId;
            setBy = player.MissionSetBy;
            foreach (ClientId member in Members)
            {
                ServerModule.Current.Players[member].MissionId = mission;
                ServerModule.Current.Players[member].MissionSetBy = setBy;
                ServerModule.Current.Client.SendGroupMission(member, mission, setBy);
            }
        }
        else
        {
            player.MissionId = mission;
            player.MissionSetBy = setBy;
            ServerModule.Current.Client.SendGroupMission(client, mission, setBy);
        }

        Members.Add(client);
        ServerModule.Current.Players.SendGroupId(client, Id);
        player.Group = this;

        Controllers.SendToAll(new GroupMemberAddedMessage { Client = client });

        SetShipGroup(player, Id);
    }

    public void RemoveMember(ClientId client)
    {
        if (!Members.Contains(client))
        {
            return;
        }

        Controllers.SendToAll(new GroupMemberRemovedMessage { Client = client });
        Members.Remove(client);

        PlayerData player = ServerModule.Current.Players[client];
        foreach (ClientId member in Members)
        {
            ServerChat.SendGroupMessage(member, GroupMessageType.MemberLeft, client);
        }
        ServerChat.SendGroupMessage(client, GroupMessageType.YouLeft, client);

        player.MissionId = 0;
        player.MissionSetBy = ClientId.None;
        ServerModule.Current.Client.SendGroupMission(client, 0, ClientId.None);
        ServerMissionObjectives objectives = new ServerMissionObjectives();
        ServerModule.Current.Client.SendSetMissionObjectives(client, objectives);

        ServerModule.Current.Players.SendGroupId(client, 0);
        player.Group = null;

        SetShipGroup(player, 0);
    }

    public uint GetMemberCount()
    {
        return (uint)Members.Count;
    }

    public bool IsMember(ClientId client)
    {
        return Members.Contains(client);
    }

    public void AddInvite(ClientId client)
    {
        Invites.Add(client);
    }

    public void RemoveInvite(ClientId client)
    {
        Invites.Remove(client);
    }

    public bool IsInvited(ClientId client)
    {
        return Invites.Contains(client);
    }

    public void HandleClientLogout(ClientId client)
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
        foreach (ClientId member in Members)
        {
            ServerModule.Current.ChatClient.DispatchChat(member, ChatId.Group, size, rdl);
        }
    }

    public void SetMissionMessage(SetMissionMessage message)
    {
        foreach (ClientId member in Members)
        {
            ServerModule.Current.Client.SendSetMissionMessage(member, message);
        }
    }

    public void StoreMemberList(global::System.Collections.Generic.List<ClientId> members)
    {
        members.AddRange(Members);
    }

    public void RewardMembers(int money)
    {
        foreach (ClientId member in Members)
        {
            ServerModule.Current.Players[member].AdjustCash(money, true);
        }
    }

    public ClientId GetMember(int index)
    {
        if (index < 0 || (uint)index >= (uint)Members.Count)
        {
            return ClientId.None;
        }
        foreach (ClientId member in Members)
        {
            if (index == 0)
            {
                return member;
            }
            index--;
        }
        return ClientId.None;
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
        Ship? ship = found.GetCommonObject() as Ship;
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
