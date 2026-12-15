using Liberty.Game.Content;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Server.Players;

public static class Player
{
    public class MissionObjective
    {
        public ObjectiveState State = new() { Kind = ObjectiveKind.Active };
        public FormattedText Text = new();

        protected virtual void Destruct()
        {
            Text.Delete();
        }

        public void Delete() => Destruct();

        public void CopyFrom(MissionObjective other)
        {
            State = other.State;
            Text.CopyFrom(other.Text);
        }
    }

    public static bool MarkObject(ClientId client, ObjectId @object, bool marked)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return false;
        }

        ServerObject? found = null;
        StarSystem? system = null;
        if (!ServerSpace.FindObject(@object, ref found, ref system) || found == null)
        {
            return false;
        }
        found.SetFlag(client, marked);
        ServerModule.Current.Client.SendMarkObject(client, @object, marked);
        return true;
    }

    public static void GetShip(ClientId client, ref ObjectId ship)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }
        ship = ServerModule.Current.Players[client].Ship;
    }

    public static void GetShipId(ClientId client, ref ArchetypeId archetypeId)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }
        archetypeId = ServerModule.Current.Players[client].ShipArchetype;
    }

    public static bool GetReputation(ClientId client, ref int vibe)
    {
        vibe = -1;
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return false;
        }
        vibe = ServerModule.Current.Players[client].ReputationId;
        return true;
    }

    public static void EnumerateCargo(ClientId client, GameApi.CargoEnumerator enumerator)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        foreach (EquipmentItem item in ServerModule.Current.Players[client].GetEquipmentDescriptionList().Equip)
        {
            if (!item.IsEquipped())
            {
                enumerator.Cargo(GoodList.GetGoodId(item.GetArchetypeId()), item.GetId());
            }
        }
    }

    public static void GetAssetValue(ClientId client, ref float value)
    {
        value = 0.0f;
        ArchetypeId archetypeId = ArchetypeId.None;
        GetShipId(client, ref archetypeId);
        if (!archetypeId.IsValid)
        {
            return;
        }
        GoodInfo? shipGood = GoodList.Get().FindByShipArchetype(archetypeId);
        if (shipGood == null)
        {
            return;
        }

        value = PlayerData.ShipValue * shipGood.Price;
        foreach (EquipmentItem item in ServerModule.Current.Players[client].GetEquipmentDescriptionList().Equip)
        {
            if (!item.GetArchetypeId().IsValid)
            {
                continue;
            }
            GoodInfo? good = GoodList.FindByArchetype(item.GetArchetypeId());
            if (good == null)
            {
                continue;
            }
            if (good.MultiCount)
            {
                value += item.GetCount() * good.Price;
            }
            else
            {
                value += FloatToInt(item.GetStatus() * good.Price) * item.GetCount() * PlayerData.CargoValue;
            }
        }
    }

    public static void InspectCash(ClientId client, ref int cash)
    {
        cash = 0;
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }
        cash = ServerModule.Current.Players[client].GetMoney();
    }

    public static void AdjustCash(ClientId client, int amount)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }
        ServerModule.Current.Players[client].AdjustCash(amount, true);
    }

    public static void GetRank(ClientId client, ref int rank)
    {
        rank = 0;
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }
        rank = ServerModule.Current.Players[client].GetRank();
    }

    public static void SetRank(ClientId client, int rank)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }
        ServerModule.Current.Players[client].Rank = rank;
        ServerModule.Current.Client.SendPlayerRank(client, client, (uint)rank);
    }

    public static void GetMoneyNeededToNextRank(ClientId client, ref int money)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }
        money = ServerModule.Current.Players[client].MoneyNeededToNextRank;
    }

    public static void SetMoneyNeededToNextRank(ClientId client, int money)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }
        ServerModule.Current.Players[client].MoneyNeededToNextRank = money;
    }

    public static void RemoveCargo(ClientId client, ushort id, uint count)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        PlayerData player = ServerModule.Current.Players[client];
        if (player.Ship != ObjectId.None)
        {
            ServerObject? @object = null;
            StarSystem? system = null;
            if (!ServerSpace.FindObject(player.Ship, ref @object, ref system))
            {
                return;
            }
            @object.RequiredSystem.RemoveCargo(@object, id, count);
            return;
        }
        player.RemoveItem(id, (int)count, true);
    }

    public static void SetShipAndLoadout(ClientId client, ArchetypeId ship, EquipmentItemVector equipment)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        PlayerData player = ServerModule.Current.Players[client];
        player.SetShipArchetype(ship);
        EquipmentItemList list = new EquipmentItemList();
        foreach (EquipmentItem item in equipment.Equip)
        {
            list.Equip.Add(item.Clone());
            list.Equip[^1].SetId(SubObjectIds.None);
        }
        player.SetEquipment(list);
    }

    public static bool SetInitialPosition(ClientId client, in Vector position)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return false;
        }
        ServerModule.Current.Players[client].Position = position;
        return true;
    }

    public static void SetInitialOrientation(ClientId client, in Matrix3 orientation)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }
        ServerModule.Current.Players[client].Orientation = orientation;
    }

    public static void ForceLand(ClientId client, BaseId @base)
    {
        ServerModule.Current.Server.Dock(@base, client);
    }

    public static void DisplayMissionMessage(ClientId client, FormattedText text, MissionMessageType type, bool toGroup)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        SetMissionMessage message = new SetMissionMessage();
        message.Text.CopyFrom(text);
        message.Type = type;

        PlayerData player = ServerModule.Current.Players[client];
        if (type == MissionMessageType.Failed)
        {
            player.SetSkipAutosave();
        }

        if (toGroup && player.Group != null)
        {
            player.Group.SetMissionMessage(message);
        }
        else
        {
            ServerModule.Current.Client.SendSetMissionMessage(client, message);
        }
    }

    public static void SetMissionObjectives(ClientId client, uint missionId, global::System.ReadOnlySpan<Player.MissionObjective> objectives, uint count, FormattedText title, MissionKind missionType, FormattedText text)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        SetMissionObjectivesPacket packet = new SetMissionObjectivesPacket();
        packet.MissionId = missionId;
        packet.ObjectiveCount = count;
        packet.Title.CopyFrom(title);
        packet.MissionType = missionType;
        packet.Text.CopyFrom(text);
        packet.Objectives = Arrays.New<MissionObjectiveText>((int)count);
        for (uint objectiveIndex = 0; objectiveIndex < count; objectiveIndex++)
        {
            packet.Objectives[objectiveIndex].Text.CopyFrom(objectives[(int)objectiveIndex].Text);
            packet.Objectives[objectiveIndex].State = objectives[(int)objectiveIndex].State;
        }

        ServerModule.Current.Client.SendSetMissionObjectives(client, packet);
        foreach (MissionObjectiveText objective in packet.Objectives)
        {
            objective.Delete();
        }
    }

    public static void SetMissionObjectiveState(ClientId client, uint missionId, int objective, ObjectiveState state)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        SetMissionObjectiveStatePacket packet = new SetMissionObjectiveStatePacket();
        packet.MissionId = missionId;
        packet.Objective = (byte)objective;
        packet.State = state;
        ServerModule.Current.Client.SendSetMissionObjectiveState(client, packet);
    }

    public static void SetMissionId(ClientId client, uint mission, ClientId setBy, bool notifySave, StringId saveStringId)
    {
        if (ServerModule.Current.Players.IsLoggedIn(client))
        {
            PlayerData player = ServerModule.Current.Players[client];
            player.MissionId = mission;
            player.MissionSetBy = setBy;
            if (notifySave)
            {
                ServerModule.Current.Client.SendMissionSaveA(player.Client, saveStringId);
            }
            ServerModule.Current.Client.SendGroupMission(client, mission, setBy);
        }
    }

    public static void SendNeuralNetMessage(ClientId client, uint message)
    {
        if (message == 0 || !ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }
        ServerModule.Current.Client.SendNeuralNetMessage(client, message);
    }

    public static void PopUpDialog(ClientId client, FormattedText title, FormattedText text, DialogButtons buttons)
    {
        ServerModule.Current.Client.SendPopUpDialog(client, title, text, buttons);
    }

    public static void ReturnBestPath(ClientId client, BestPath path)
    {
        ServerModule.Current.Client.SendRequestBestPath(client, path);
    }

    public static void ReturnPlayerStats(ClientId client, PlayerStats stats)
    {
        ServerModule.Current.Client.SendRequestPlayerStats(client, stats);
    }

    public static bool SetCamera(ClientId client, in Transform transform)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return false;
        }

        SetCameraPacket packet = new SetCameraPacket();
        packet.Position = transform.Translation;
        packet.Orientation = new Quaternion(transform.Orientation);
        ServerModule.Current.Client.SendSetCamera(client, packet);
        return true;
    }

    public static bool RevertCamera(ClientId client)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return false;
        }
        ServerModule.Current.Client.SendRevertCamera(client);
        return true;
    }

    public static void LoadHint(ClientId client, Costume costume)
    {
        ServerModule.Current.Client.SendLoadHint(client, costume);
    }

    public static void GetName(ClientId client, ref string name)
    {
        if (ServerModule.Current.Players.IsLoggedIn(client))
        {
            string? text = ServerModule.Current.Players.GetActiveCharacterName(client);
            name = text != null ? text : "<bad name>";
        }
    }

    public static void GetGroupMembers(ClientId client, global::System.Collections.Generic.List<ClientId> members)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }
        PlayerGroup? group = ServerModule.Current.Players[client].Group;
        if (group != null)
        {
            group.StoreMemberList(members);
        }
        else
        {
            members.Add(client);
        }
    }

    public static void GetGroupSize(ClientId client, ref uint size)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }
        PlayerGroup? group = ServerModule.Current.Players[client].Group;
        size = group != null ? group.GetMemberCount() : 1;
    }

    public static void IsGroupMember(ClientId client, ClientId other, ref bool member)
    {
        if (client == other)
        {
            member = true;
            return;
        }
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }
        PlayerGroup? group = ServerModule.Current.Players[client].Group;
        member = group != null && group.IsMember(other);
    }

    public static void RemoveFromGroup(ClientId client)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }
        PlayerGroup? group = ServerModule.Current.Players[client].Group;
        if (group == null)
        {
            return;
        }
        group.RemoveMember(client);
    }

    public static void RewardGroup(ClientId client, int money)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }
        PlayerGroup? group = ServerModule.Current.Players[client].Group;
        if (group != null)
        {
            group.RewardMembers(money);
        }
        else
        {
            AdjustCash(client, money);
        }
    }
}
