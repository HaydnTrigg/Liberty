using Liberty.Game.Server.Space;

namespace Liberty.Game.Server.Players;

public static class Player
{
    public enum ObjectiveKind : uint
    {
        Done = 3,
        Hidden = 9,
        Step = 10,
    }

    [global::System.Flags]
    public enum ObjectiveChanges : uint
    {
        None = 0,
        Queued = 0x10,
        Logged = 0x20,
        QueueAgain = 0x40,
        Reset = 0x80,
        RepeatChanges = 0x100,
    }

    public class MissionObjective
    {
        public const uint KindMask = 0x0F;

        public ObjectiveKind Kind = (ObjectiveKind)1;
        public ObjectiveChanges Changes;
        public FormattedText Text = new();

        public uint State
        {
            get => (uint)Kind | (uint)Changes;
            set
            {
                Kind = (ObjectiveKind)(value & KindMask);
                Changes = (ObjectiveChanges)(value & ~KindMask);
            }
        }

        protected virtual void Destruct()
        {
            Text.Delete();
        }

        public void Delete() => Destruct();

        public void CopyFrom(MissionObjective other)
        {
            Kind = other.Kind;
            Changes = other.Changes;
            Text.CopyFrom(other.Text);
        }
    }

    public static bool MarkObject(uint client, uint @object, int mark)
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
        found.SetFlag(client, mark);
        ServerModule.Current._client.SendMarkObject(client, @object, (uint)mark);
        return true;
    }

    public static void GetShip(uint client, ref uint ship)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }
        ship = ServerModule.Current.Players[client].Ship;
    }

    public static void GetShipId(uint client, ref uint archetypeId)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }
        archetypeId = ServerModule.Current.Players[client].ShipArchetype;
    }

    public static bool GetReputation(uint client, ref int vibe)
    {
        vibe = -1;
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return false;
        }
        vibe = ServerModule.Current.Players[client].ReputationId;
        return true;
    }

    public static void EnumerateCargo(uint client, GameApi.CargoEnumerator enumerator)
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

    public static void GetAssetValue(uint client, ref float value)
    {
        value = 0.0f;
        uint archetypeId = 0;
        GetShipId(client, ref archetypeId);
        if ((archetypeId & ServerSpace.IdMask) == 0)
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
            if ((item.GetArchetypeId() & ServerSpace.IdMask) == 0)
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

    public static void InspectCash(uint client, ref int cash)
    {
        cash = 0;
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }
        cash = ServerModule.Current.Players[client].GetMoney();
    }

    public static void AdjustCash(uint client, int amount)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }
        ServerModule.Current.Players[client].AdjustCash(amount, true);
    }

    public static void GetRank(uint client, ref int rank)
    {
        rank = 0;
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }
        rank = ServerModule.Current.Players[client].GetRank();
    }

    public static void SetRank(uint client, int rank)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }
        ServerModule.Current.Players[client].Rank = rank;
        ServerModule.Current._client.SendPlayerRank(client, client, (uint)rank);
    }

    public static void GetMoneyNeededToNextRank(uint client, ref int money)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }
        money = ServerModule.Current.Players[client].MoneyNeededToNextRank;
    }

    public static void SetMoneyNeededToNextRank(uint client, int money)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }
        ServerModule.Current.Players[client].MoneyNeededToNextRank = money;
    }

    public static void RemoveCargo(uint client, ushort id, uint count)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        PlayerData player = ServerModule.Current.Players[client];
        if (player.Ship != 0)
        {
            ServerObject? @object = null;
            StarSystem? system = null;
            if (!ServerSpace.FindObject(player.Ship, ref @object, ref system))
            {
                return;
            }
            system.RemoveCargo(@object, id, count);
            return;
        }
        player.RemoveItem(id, (int)count, true);
    }

    public static void SetShipAndLoadout(uint client, uint ship, EquipmentItemVector equipment)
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

    public static bool SetInitialPosition(uint client, in Vector position)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return false;
        }
        ServerModule.Current.Players[client].Position = position;
        return true;
    }

    public static void SetInitialOrientation(uint client, in Matrix3 orientation)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }
        ServerModule.Current.Players[client].Orientation = orientation;
    }

    public static void ForceLand(uint client, uint @base)
    {
        ServerModule.Current.Server.Dock(@base, client);
    }

    public static void DisplayMissionMessage(uint client, FormattedText text, MissionMessageType type, bool toGroup)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        SetMissionMessage message = new SetMissionMessage();
        message.Text.CopyFrom(text);
        message.Type = (uint)type;

        PlayerData player = ServerModule.Current.Players[client];
        if ((int)type == 0)
        {
            player.SetSkipAutosave();
        }

        if (toGroup && player.Group != null)
        {
            player.Group.SetMissionMessage(message);
        }
        else
        {
            ServerModule.Current._client.SendSetMissionMessage(client, message);
        }
    }

    public static void SetMissionObjectives(uint client, uint missionId, global::System.ReadOnlySpan<Player.MissionObjective> objectives, uint count, FormattedText title, byte missionType, FormattedText text)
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
        packet.Objectives = count != 0 ? Arrays.New<MissionObjectiveText>((int)count) : null;
        for (uint objectiveIndex = 0; objectiveIndex < count; objectiveIndex++)
        {
            packet.Objectives[objectiveIndex].Text.CopyFrom(objectives[(int)objectiveIndex].Text);
            packet.Objectives[objectiveIndex].State = objectives[(int)objectiveIndex].State;
        }

        ServerModule.Current._client.SendSetMissionObjectives(client, packet);
        if (packet.Objectives != null)
        {
            foreach (MissionObjectiveText objective in packet.Objectives)
            {
                objective.Delete();
            }
        }
    }

    public static void SetMissionObjectiveState(uint client, uint missionId, int objective, uint state)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        SetMissionObjectiveStatePacket packet = new SetMissionObjectiveStatePacket();
        packet.MissionId = missionId;
        packet.Objective = (byte)objective;
        packet.State = state;
        ServerModule.Current._client.SendSetMissionObjectiveState(client, packet);
    }

    public static void SetMissionId(uint client, uint mission, uint setBy, bool notifySave, uint saveStringId)
    {
        if (ServerModule.Current.Players.IsLoggedIn(client))
        {
            PlayerData player = ServerModule.Current.Players[client];
            player.MissionId = mission;
            player.MissionSetBy = setBy;
            if (notifySave)
            {
                ServerModule.Current._client.SendMissionSaveA(player.Client, saveStringId);
            }
            ServerModule.Current._client.SendGroupMission(client, mission, setBy);
        }
    }

    public static void SendNeuralNetMessage(uint client, uint message)
    {
        if (message == 0 || !ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }
        ServerModule.Current._client.SendNeuralNetMessage(client, message);
    }

    public static void PopUpDialog(uint client, FormattedText title, FormattedText text, uint buttons)
    {
        ServerModule.Current._client.SendPopUpDialog(client, title, text, buttons);
    }

    public static void ReturnBestPath(uint client, BestPath path)
    {
        ServerModule.Current._client.SendRequestBestPath(client, path);
    }

    public static void ReturnPlayerStats(uint client, PlayerStats stats)
    {
        ServerModule.Current._client.SendRequestPlayerStats(client, stats);
    }

    public static bool SetCamera(uint client, in Transform transform)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return false;
        }

        SetCameraPacket packet = new SetCameraPacket();
        packet.Position = transform.Translation;
        packet.Orientation = new Quaternion(transform.Orientation);
        ServerModule.Current._client.SendSetCamera(client, packet);
        return true;
    }

    public static bool RevertCamera(uint client)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return false;
        }
        ServerModule.Current._client.SendRevertCamera(client);
        return true;
    }

    public static void LoadHint(uint client, CostumeHint hint)
    {
        ServerModule.Current._client.SendLoadHint(client, hint);
    }

    public static void GetName(uint client, ref string name)
    {
        if (ServerModule.Current.Players.IsLoggedIn(client))
        {
            string? text = ServerModule.Current.Players.GetActiveCharacterName(client);
            name = text != null ? text : "<bad name>";
        }
    }

    public static void GetGroupMembers(uint client, global::System.Collections.Generic.List<uint> members)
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

    public static void GetGroupSize(uint client, ref uint size)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }
        PlayerGroup? group = ServerModule.Current.Players[client].Group;
        size = group != null ? group.GetMemberCount() : 1;
    }

    public static void IsGroupMember(uint client, uint other, ref bool member)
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

    public static void RemoveFromGroup(uint client)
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

    public static void RewardGroup(uint client, int money)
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
