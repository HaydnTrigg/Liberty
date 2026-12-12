using System.Collections.Generic;

namespace Liberty.Game.Network;

public abstract class ClientStub : IClient, IChatClient
{
    public abstract void SendPacket(uint client, Packet? packet);

    public abstract bool Startup(uint maxPlayers, uint port);

    public abstract void Shutdown();

    public abstract void DispatchMessages();

    public abstract void DropClient(uint client);

    public abstract double GetLinkSaturation(uint client);

    public ClientStub()
    {
        Factory = null;
    }

    public PacketFactory? Factory;

    public IServer? GameServer;

    public IChatServer? GameChatServer;

    public void SendFireWeapon(uint client, FireWeaponRequest info)
    {
        if (PacketFactory.NewPacket<CommonFireWeaponPacket>(Factory, CommonPacketType.FireWeapon) is CommonFireWeaponPacket packet)
        {
            packet.Object = info.Object;
            packet.Target = new PacketVector(info.Target.X, info.Target.Y, info.Target.Z);
            packet.HardpointIds.AddRange(info.HardpointIds);
            SendPacket(client, packet);
        }
    }

    public void SendActivateEquipment(uint client, ActivateEquipmentRequest info)
    {
        if (PacketFactory.NewPacket<CommonActivateEquipmentPacket>(Factory, CommonPacketType.ActivateEquipment) is CommonActivateEquipmentPacket packet)
        {
            packet.Ship = info.Ship;
            packet.Id = info.Id;
            packet.Activate = info.Activate;
            SendPacket(client, packet);
        }
    }

    public void SendActivateCruise(uint client, ActivateCruiseRequest info)
    {
        if (PacketFactory.NewPacket<CommonActivateCruisePacket>(Factory, CommonPacketType.ActivateCruise) is CommonActivateCruisePacket packet)
        {
            packet.Ship = info.Ship;
            packet.Activate = info.Activate;
            packet.Disrupted = info.Disrupted;
            SendPacket(client, packet);
        }
    }

    public void SendActivateThrusters(uint client, ActivateThrustersRequest info)
    {
        if (PacketFactory.NewPacket<CommonActivateThrustersPacket>(Factory, CommonPacketType.ActivateThrusters) is CommonActivateThrustersPacket packet)
        {
            packet.Ship = info.Ship;
            packet.Activate = info.Activate;
            SendPacket(client, packet);
        }
    }

    public void SendSetTarget(uint client, SetTargetRequest info)
    {
        if (PacketFactory.NewPacket<CommonSetTargetPacket>(Factory, CommonPacketType.SetTarget) is CommonSetTargetPacket packet)
        {
            packet.Ship = info.Ship;
            packet.Target = info.Target;
            packet.Slot = info.Slot;
            packet.SubObjectId = info.SubObjectId;
            SendPacket(client, packet);
        }
    }

    public void SendTractorObjects(uint client, TractorRequest info)
    {
        if (PacketFactory.NewPacket<CommonTractorObjectsPacket>(Factory, CommonPacketType.TractorObjects) is CommonTractorObjectsPacket packet)
        {
            packet.Ship = info.Ship;
            packet.Tractor = info.Tractor;
            packet.Objects.AddRange(info.Objects);
            SendPacket(client, packet);
        }
    }

    public void SendGoTradelane(uint client, GoTradelaneRequest info)
    {
        if (PacketFactory.NewPacket<CommonGoTradelanePacket>(Factory, CommonPacketType.GoTradelane) is CommonGoTradelanePacket packet)
        {
            packet.Ship = info.Ship;
            packet.FirstRing = info.FirstRing;
            packet.SecondRing = info.SecondRing;
            packet.Instant = info.Instant;
            SendPacket(client, packet);
        }
    }

    public void SendStopTradelane(uint client, uint ship, uint firstRing)
    {
        if (PacketFactory.NewPacket<CommonStopTradelanePacket>(Factory, CommonPacketType.StopTradelane) is CommonStopTradelanePacket packet)
        {
            packet.Ship = ship;
            SendPacket(client, packet);
        }
    }

    public void SendJettisonCargo(uint client, JettisonCargoRequest info)
    {
        if (PacketFactory.NewPacket<CommonJettisonCargoPacket>(Factory, CommonPacketType.JettisonCargo) is CommonJettisonCargoPacket packet)
        {
            packet.Ship = info.Ship;
            packet.Slot = info.Slot;
            packet.Count = info.Count;
            SendPacket(client, packet);
        }
    }

    public void SendUpdateObject(uint client, SimpleObjectUpdateInfo info)
    {
        if (PacketFactory.NewPacket<CommonUpdateObjectPacket>(Factory, CommonPacketType.UpdateObject) is CommonUpdateObjectPacket packet)
        {
            packet.Data.Orientation = new PacketQuaternion(info.Direction.W, info.Direction.X, info.Direction.Y, info.Direction.Z);
            packet.Data.Position = new PacketVector(info.Position.X, info.Position.Y, info.Position.Z);
            packet.Data.Timestamp = info.Timestamp;
            packet.Data.ObjectId = info.ObjectId;
            packet.Data.State = info.State;
            packet.Data.Throttle = info.Throttle;
            SendPacket(client, packet);
        }
    }

    public void SendSetWeaponGroup(uint client, string groups)
    {
        if (PacketFactory.NewPacket<CommonSetWeaponGroupPacket>(Factory, CommonPacketType.SetWeaponGroup) is CommonSetWeaponGroupPacket packet)
        {
            packet.Groups = groups;
            SendPacket(client, packet);
        }
    }

    public void SendSetVisitedState(uint client, List<VisitEntry> visits)
    {
        if (PacketFactory.NewPacket<CommonSetVisitedStatePacket>(Factory, CommonPacketType.SetVisitedState) is CommonSetVisitedStatePacket packet)
        {
            packet.Visits.AddRange(visits);
            SendPacket(client, packet);
        }
    }

    public void SendRequestBestPath(uint client, BestPath path)
    {
        if (PacketFactory.NewPacket<CommonRequestBestPathPacket>(Factory, CommonPacketType.RequestBestPath) is CommonRequestBestPathPacket packet)
        {
            packet.Path.CopyFrom(path);
            SendPacket(client, packet);
        }
    }

    public void SendRequestPlayerStats(uint client, PlayerStats stats)
    {
        if (PacketFactory.NewPacket<CommonRequestPlayerStatsPacket>(Factory, CommonPacketType.RequestPlayerStats) is CommonRequestPlayerStatsPacket packet)
        {
            packet.IsAnswer = true;
            packet.Stats.CopyFrom(stats);
            SendPacket(client, packet);
        }
    }

    public void SendPopUpDialog(uint client, FormattedText title, FormattedText text, uint buttons)
    {
        if (PacketFactory.NewPacket<CommonPopUpDialogPacket>(Factory, CommonPacketType.PopUpDialog) is CommonPopUpDialogPacket packet)
        {
            packet.Title.CopyFrom(title);
            packet.Text.CopyFrom(text);
            packet.Button = buttons;
            SendPacket(client, packet);
        }
    }

    public void SendRequestGroupPositions(uint client, List<GroupPosition> positions)
    {
        if (PacketFactory.NewPacket<CommonRequestGroupPositionsPacket>(Factory, CommonPacketType.RequestGroupPositions) is CommonRequestGroupPositionsPacket packet)
        {
            packet.Positions.AddRange(positions);
            SendPacket(client, packet);
        }
    }

    public void SendSetMissionLog(uint client, MissionLogData log)
    {
        if (PacketFactory.NewPacket<CommonSetMissionLogPacket>(Factory, CommonPacketType.SetMissionLog) is CommonSetMissionLogPacket packet)
        {
            packet.Log.CopyFrom(log);
            SendPacket(client, packet);
        }
    }

    public void SendSetInterfaceState(uint client, int state)
    {
        if (PacketFactory.NewPacket<CommonSetInterfaceStatePacket>(Factory, CommonPacketType.SetInterfaceState) is CommonSetInterfaceStatePacket packet)
        {
            packet.State = state;
            SendPacket(client, packet);
        }
    }

    public void SendRequestRankLevel(uint client, int level)
    {
        if (PacketFactory.NewPacket<CommonRequestRankLevelPacket>(Factory, CommonPacketType.RequestRankLevel) is CommonRequestRankLevelPacket packet)
        {
            packet.Level = level;
            SendPacket(client, packet);
        }
    }

    public void PlayerInitiateTrade(uint client, uint target)
    {
        if (PacketFactory.NewPacket<CommonPlayerTradePacket>(Factory, CommonPacketType.PlayerTrade) is CommonPlayerTradePacket packet)
        {
            packet.Event = PlayerTradeEvent.Initiate;
            packet.Target = target;
            SendPacket(client, packet);
        }
    }

    public void PlayerTerminateTrade(uint client, TradeResult result)
    {
        if (PacketFactory.NewPacket<CommonPlayerTradePacket>(Factory, CommonPacketType.PlayerTrade) is CommonPlayerTradePacket packet)
        {
            packet.Event = PlayerTradeEvent.Terminate;
            packet.Reason = (uint)result;
            SendPacket(client, packet);
        }
    }

    public void PlayerAcceptTrade(uint client, uint target, bool accept)
    {
        if (PacketFactory.NewPacket<CommonPlayerTradePacket>(Factory, CommonPacketType.PlayerTrade) is CommonPlayerTradePacket packet)
        {
            packet.Event = PlayerTradeEvent.Accept;
            packet.Target = target;
            packet.Accept = accept;
            SendPacket(client, packet);
        }
    }

    public void PlayerSetTradeMoney(uint client, uint target, uint money)
    {
        if (PacketFactory.NewPacket<CommonPlayerTradePacket>(Factory, CommonPacketType.PlayerTrade) is CommonPlayerTradePacket packet)
        {
            packet.Event = PlayerTradeEvent.SetMoney;
            packet.Money = money;
            packet.Target = target;
            SendPacket(client, packet);
        }
    }

    public void PlayerAddTradeEquipment(uint client, uint target, EquipmentItem item)
    {
        if (PacketFactory.NewPacket<CommonPlayerTradePacket>(Factory, CommonPacketType.PlayerTrade) is CommonPlayerTradePacket packet)
        {
            packet.Event = PlayerTradeEvent.AddEquipment;
            packet.ArchetypeId = item.GetArchetypeId();
            packet.Count = (uint)item.GetCount();
            packet.Status = item.Status;
            packet.Target = target;
            packet.Id = item.GetId();
            SendPacket(client, packet);
        }
    }

    public void PlayerRemoveTradeEquipment(uint client, uint target, EquipmentItem item)
    {
        if (PacketFactory.NewPacket<CommonPlayerTradePacket>(Factory, CommonPacketType.PlayerTrade) is CommonPlayerTradePacket packet)
        {
            packet.Event = PlayerTradeEvent.RemoveEquipment;
            packet.ArchetypeId = item.GetArchetypeId();
            packet.Count = (uint)item.GetCount();
            packet.Target = target;
            packet.Id = item.GetId();
            SendPacket(client, packet);
        }
    }

    public void PlayerRequestTrade(uint client, uint target)
    {
        if (PacketFactory.NewPacket<CommonPlayerTradePacket>(Factory, CommonPacketType.PlayerTrade) is CommonPlayerTradePacket packet)
        {
            packet.Event = PlayerTradeEvent.Request;
            packet.Target = target;
            SendPacket(client, packet);
        }
    }

    public void PlayerStopTradeRequest(uint client, uint target)
    {
        if (PacketFactory.NewPacket<CommonPlayerTradePacket>(Factory, CommonPacketType.PlayerTrade) is CommonPlayerTradePacket packet)
        {
            packet.Event = PlayerTradeEvent.StopRequest;
            packet.Target = target;
            SendPacket(client, packet);
        }
    }

    public void ConnectResponse(uint client)
    {
    }

    public void SendLoginResponse(uint client, LoginResponsePacket info)
    {
        if (PacketFactory.NewPacket<ServerLoginResponsePacket>(Factory, ServerPacketType.LoginResponse) is ServerLoginResponsePacket packet)
        {
            packet.Response = info.Result;
            SendPacket(client, packet);
        }
    }

    public void SendCharacterInfo(uint client, CharacterListPacket info)
    {
        ServerCharacterInfoPacket? packet = PacketFactory.NewPacket<ServerCharacterInfoPacket>(Factory, ServerPacketType.CharacterInfo);
        if (packet == null)
        {
            return;
        }

        List<ServerCharacterInfoPacket.Character?> characters = new();
        MetaNode<CharacterSet.CharacterInfo>? node = null;

        while (info.Characters.Traverse(ref node, true))
        {
            CharacterSet.CharacterInfo? from = node.Data;
            if (from == null)
            {
                continue;
            }

            ServerCharacterInfoPacket.Character copy = new ServerCharacterInfoPacket.Character();

            copy.Id = from.Id;
            copy.IsNewGame = from.IsRestart;
            copy.IsAutoSave = from.IsAutoSave;
            copy.InUse = from.InUse;
            copy.Name = from.Name;
            copy.Description = from.Description;
            copy.DescriptionStringId = from.DescriptionIds;
            copy.TimeLow = from.FileTimeLow;
            copy.TimeHigh = from.FileTimeHigh;
            copy.Ship = from.ShipArchetype;
            copy.Money = from.Money;
            copy.System = from.System;
            copy.Base = from.Base;
            copy.Room = from.Room;
            copy.Voice = from.Voice;
            copy.Rank = from.Rank;
            copy.HullStatus = from.HullStatus;

            copy.CommCostume = new PacketCostume();
            copy.CommCostume.CopyFrom(from.CommCostume);
            copy.BaseCostume = new PacketCostume();
            copy.BaseCostume.CopyFrom(from.BaseCostume);

            foreach (EquipmentItem equipmentItem in from.Equipment.Equip)
            {
                PacketEquipItem item = PacketEquipItem.FromEquipmentItem(equipmentItem);

                item.Temporary = equipmentItem.GetTemporary();
                if (item.Hardpoint == null)
                {
                    PacketEquipItem.SetHardpoint(item, equipmentItem.GetHardpoint().Value);
                }
                copy.Equipment.Add(item);
            }

            copy.CollisionGroups.AddRange(from.CollisionGroups);
            characters.Add(copy);
        }

        packet.SetCharacters(characters);
        packet.FailedSaves = info.FailedSaves;
        SendPacket(client, packet);
    }

    public void SendCharacterSelectVerified(uint client, CharacterSelectVerifiedPacket info)
    {
        if (PacketFactory.NewPacket<ServerCharacterSelectVerifiedPacket>(Factory, ServerPacketType.CharacterSelectVerified) is ServerCharacterSelectVerifiedPacket packet)
        {
            packet.Reputation = info.Vibe;
            packet.Accepted = info.Accepted;
            SendPacket(client, packet);
        }
    }

    public void SendSetStartRoom(uint client, uint baseId, uint room)
    {
        if (PacketFactory.NewPacket<ServerSetStartRoomPacket>(Factory, ServerPacketType.SetStartRoom) is ServerSetStartRoomPacket packet)
        {
            packet.First = baseId;
            packet.Second = room;
            SendPacket(client, packet);
        }
    }

    public void SendDestroyCharacter(uint client, uint room, uint id)
    {
        if (PacketFactory.NewPacket<ServerGameflowDestroyCharacterPacket>(Factory, ServerPacketType.GameflowDestroyCharacter) is ServerGameflowDestroyCharacterPacket packet)
        {
            packet.First = room;
            packet.Second = id;
            SendPacket(client, packet);
        }
    }

    public void SendUpdateCharacter(uint client, CharacterProperties character)
    {
        if (PacketFactory.NewPacket<ServerGameflowUpdateCharacterPacket>(Factory, ServerPacketType.GameflowUpdateCharacter) is ServerGameflowUpdateCharacterPacket packet)
        {
            packet.Character.CopyFrom(character);
            SendPacket(client, packet);
        }
    }

    public void SendCompleteCharacterList(uint client, uint room)
    {
        if (PacketFactory.NewPacket<ServerGameflowCompleteCharacterListPacket>(Factory, ServerPacketType.GameflowCompleteCharacterList) is ServerGameflowCompleteCharacterListPacket packet)
        {
            packet.Value = room;
            SendPacket(client, packet);
        }
    }

    public void SendScriptBehavior(uint client, ScriptBehavior behavior)
    {
        if (PacketFactory.NewPacket<ServerGameflowScriptBehaviorPacket>(Factory, ServerPacketType.GameflowScriptBehavior) is ServerGameflowScriptBehaviorPacket packet)
        {
            packet.Behavior.CopyFrom(behavior);
            SendPacket(client, packet);
        }
    }

    public void SendDestroyScriptBehavior(uint client, uint room, uint id)
    {
        if (PacketFactory.NewPacket<ServerGameflowDestroyScriptBehaviorPacket>(Factory, ServerPacketType.GameflowDestroyScriptBehavior) is ServerGameflowDestroyScriptBehaviorPacket packet)
        {
            packet.First = room;
            packet.Second = id;
            SendPacket(client, packet);
        }
    }

    public void SendCompleteScriptBehaviorList(uint client, uint room)
    {
        if (PacketFactory.NewPacket<ServerGameflowCompleteScriptBehaviorListPacket>(Factory, ServerPacketType.GameflowCompleteScriptBehaviorList) is ServerGameflowCompleteScriptBehaviorListPacket packet)
        {
            packet.Value = room;
            SendPacket(client, packet);
        }
    }

    public void SendUpdateAmbientScript(uint client, AmbientScriptProperties script)
    {
        if (PacketFactory.NewPacket<ServerGameflowUpdateAmbientScriptPacket>(Factory, ServerPacketType.GameflowUpdateAmbientScript) is ServerGameflowUpdateAmbientScriptPacket packet)
        {
            packet.Script.CopyFrom(script);
            SendPacket(client, packet);
        }
    }

    public void SendDestroyAmbientScript(uint client, uint room, uint id)
    {
        if (PacketFactory.NewPacket<ServerGameflowDestroyAmbientScriptPacket>(Factory, ServerPacketType.GameflowDestroyAmbientScript) is ServerGameflowDestroyAmbientScriptPacket packet)
        {
            packet.First = room;
            packet.Second = id;
            SendPacket(client, packet);
        }
    }

    public void SendCompleteAmbientScriptList(uint client, uint room)
    {
        if (PacketFactory.NewPacket<ServerGameflowCompleteAmbientScriptListPacket>(Factory, ServerPacketType.GameflowCompleteAmbientScriptList) is ServerGameflowCompleteAmbientScriptListPacket packet)
        {
            packet.Value = room;
            SendPacket(client, packet);
        }
    }

    public void SendDestroyMissionComputer(uint client, uint baseId, uint id)
    {
        if (PacketFactory.NewPacket<ServerGameflowDestroyMissionComputerPacket>(Factory, ServerPacketType.GameflowDestroyMissionComputer) is ServerGameflowDestroyMissionComputerPacket packet)
        {
            packet.First = baseId;
            packet.Second = id;
            SendPacket(client, packet);
        }
    }

    public void SendUpdateMissionComputer(uint client, MissionVendorProperties mission)
    {
        if (PacketFactory.NewPacket<ServerGameflowUpdateMissionComputerPacket>(Factory, ServerPacketType.GameflowUpdateMissionComputer) is ServerGameflowUpdateMissionComputerPacket packet)
        {
            packet.Mission.CopyFrom(mission);
            SendPacket(client, packet);
        }
    }

    public void SendCompleteMissionComputerList(uint client, uint baseId)
    {
        if (PacketFactory.NewPacket<ServerGameflowCompleteMissionComputerListPacket>(Factory, ServerPacketType.GameflowCompleteMissionComputerList) is ServerGameflowCompleteMissionComputerListPacket packet)
        {
            packet.Value = baseId;
            SendPacket(client, packet);
        }
    }

    public void SendMissionVendorAcceptance(uint client, MissionVendorAcceptance acceptance)
    {
        if (PacketFactory.NewPacket<ServerGameflowMissionVendorAcceptancePacket>(Factory, ServerPacketType.GameflowMissionVendorAcceptance) is ServerGameflowMissionVendorAcceptancePacket packet)
        {
            packet.Acceptance.CopyFrom(acceptance);
            SendPacket(client, packet);
        }
    }

    public void SendMissionVendorWhyEmpty(uint client, uint reason)
    {
        if (PacketFactory.NewPacket<ServerGameflowMissionVendorWhyEmptyPacket>(Factory, ServerPacketType.GameflowMissionVendorWhyEmpty) is ServerGameflowMissionVendorWhyEmptyPacket packet)
        {
            packet.Reason = (byte)reason;
            SendPacket(client, packet);
        }
    }

    public void SendDestroyNewsBroadcast(uint client, uint baseId, uint id)
    {
        if (PacketFactory.NewPacket<ServerGameflowDestroyNewsBroadcastPacket>(Factory, ServerPacketType.GameflowDestroyNewsBroadcast) is ServerGameflowDestroyNewsBroadcastPacket packet)
        {
            packet.First = baseId;
            packet.Second = id;
            SendPacket(client, packet);
        }
    }

    public void SendUpdateNewsBroadcast(uint client, NewsBroadcastProperties news)
    {
        if (PacketFactory.NewPacket<ServerGameflowUpdateNewsBroadcastPacket>(Factory, ServerPacketType.GameflowUpdateNewsBroadcast) is ServerGameflowUpdateNewsBroadcastPacket packet)
        {
            packet.News.CopyFrom(news);
            SendPacket(client, packet);
        }
    }

    public void SendCompleteNewsBroadcastList(uint client, uint baseId)
    {
        if (PacketFactory.NewPacket<ServerGameflowCompleteNewsBroadcastListPacket>(Factory, ServerPacketType.GameflowCompleteNewsBroadcastList) is ServerGameflowCompleteNewsBroadcastListPacket packet)
        {
            packet.Value = baseId;
            SendPacket(client, packet);
        }
    }

    public void SendCreateSolar(uint client, SolarCreateInfo info)
    {
        ServerCreateSolarPacket? packet = PacketFactory.NewPacket<ServerCreateSolarPacket>(Factory, ServerPacketType.CreateSolar);
        if (packet == null)
        {
            return;
        }

        SetCreateObject(packet, info);
        packet.Flagged = info.Flagged;

        if (!GameMode.IsSinglePlayer())
        {
            Reputation.Vibe.GetAffiliation(packet.Reputation, ref packet.Affiliation, false);
            Reputation.Vibe.AttitudeTowards(packet.Reputation, info.ObserverReputation, ref packet.Attitude);

            string? name = null;
            Reputation.Vibe.GetName(packet.Reputation, packet.FirstName, packet.SecondName, ref name);
        }

        SendPacket(client, packet);
    }

    public void SendCreateShip(uint client, ShipCreateInfo info)
    {
        ServerCreateShipPacket? packet = PacketFactory.NewPacket<ServerCreateShipPacket>(Factory, ServerPacketType.CreateShip);
        if (packet == null)
        {
            return;
        }

        SetCreateObject(packet, info);
        packet.UsingTradelane = info.UsingTradelane;
        packet.OwnerPlayer = info.OwnerPlayer;
        packet.Rank = (byte)info.Rank;
        packet.Velocity = new PacketVector(info.Velocity.X, info.Velocity.Y, info.Velocity.Z);
        packet.Flagged = info.Flagged;
        packet.GroupId = (ushort)info.GroupId;

        if (!GameMode.IsSinglePlayer())
        {
            FormattedText firstName = new FormattedText();
            FormattedText secondName = new FormattedText();
            string? name = null;

            Reputation.Vibe.GetName(packet.Reputation, firstName, secondName, ref name);
            if (!string.IsNullOrEmpty(name))
            {
                packet.SetName(name);
            }
            else
            {
                packet.FirstName.CopyFrom(firstName);
                packet.SecondName.CopyFrom(secondName);
            }

            Reputation.Vibe.GetAffiliation(packet.Reputation, ref packet.Affiliation, false);
            Reputation.Vibe.AttitudeTowards(packet.Reputation, info.PlayerVibe, ref packet.Attitude);
        }

        SendPacket(client, packet);
    }

    public void SendCreateLoot(uint client, CreateLootPacket info)
    {
        ServerCreateLootPacket? packet = PacketFactory.NewPacket<ServerCreateLootPacket>(Factory, ServerPacketType.CreateLoot);
        if (packet == null)
        {
            return;
        }

        packet.OwnerId = info.OwnerId;
        packet.Reason = (byte)info.Kind;

        for (uint itemIndex = 0; itemIndex < info.Count; itemIndex++)
        {
            CreateLootItem from = info.Items[itemIndex];
            ServerCreateLootPacket.Item item = new ServerCreateLootPacket.Item();

            item.Id = from.Id;
            item.ContentsArchetypeId = from.ContentsArchetypeId;
            item.ContentsHitPoints = from.ContentsHitPoints;
            item.Units = (ushort)from.Units;
            item.ArchetypeId = from.ArchetypeId;
            item.HitPoints = from.HitPoints;
            item.Name = from.Name;
            item.Position = new PacketVector(from.Position.X, from.Position.Y, from.Position.Z);
            item.Velocity = new PacketVector(from.Velocity.X, from.Velocity.Y, from.Velocity.Z);
            item.Orientation = new PacketQuaternion(from.Orientation.W, from.Orientation.Y, from.Orientation.X, from.Orientation.Z);
            item.Flagged = from.Flagged;
            item.Temporary = from.Temporary;
            packet.AddItem(item);
        }

        SendPacket(client, packet);
    }

    public void SendCreateMine(uint client, CreateMinePacket info)
    {
        if (PacketFactory.NewPacket<ServerCreateMinePacket>(Factory, ServerPacketType.CreateMine) is ServerCreateMinePacket packet)
        {
            packet.Id = info.Id;
            packet.ArchetypeId = info.ArchetypeId;
            packet.OwnerId = info.OwnerId;
            packet.LauncherId = info.LauncherId;
            packet.Position = new PacketVector(info.Position.X, info.Position.Y, info.Position.Z);
            packet.Orientation = new PacketQuaternion(info.Orientation.W, info.Orientation.X, info.Orientation.Y, info.Orientation.Z);
            packet.Velocity = new PacketVector(info.Velocity.X, info.Velocity.Y, info.Velocity.Z);
            packet.AngularVelocity = new PacketVector(info.AngularVelocity.X, info.AngularVelocity.Y, info.AngularVelocity.Z);
            SendPacket(client, packet);
        }
    }

    public void SendCreateGuided(uint client, CreateGuidedPacket info)
    {
        if (PacketFactory.NewPacket<ServerCreateGuidedPacket>(Factory, ServerPacketType.CreateGuided) is ServerCreateGuidedPacket packet)
        {
            packet.ArchetypeId = info.ArchetypeId;
            packet.OwnerId = info.OwnerId;
            packet.LauncherId = info.LauncherId;
            packet.TargetId = info.TargetId;
            packet.TargetSubObject = info.TargetSubObject;
            packet.Id = info.Id;
            packet.Position = new PacketVector(info.Position.X, info.Position.Y, info.Position.Z);
            packet.Orientation = new PacketQuaternion(info.Orientation.W, info.Orientation.X, info.Orientation.Y, info.Orientation.Z);
            SendPacket(client, packet);
        }
    }

    public void SendCreateCounterMeasure(uint client, CreateMinePacket info)
    {
        if (PacketFactory.NewPacket<ServerCreateCountermeasurePacket>(Factory, ServerPacketType.CreateCountermeasure) is ServerCreateCountermeasurePacket packet)
        {
            packet.ArchetypeId = info.ArchetypeId;
            packet.Id = info.Id;
            packet.OwnerId = info.OwnerId;
            packet.LauncherId = info.LauncherId;
            packet.Position = new PacketVector(info.Position.X, info.Position.Y, info.Position.Z);
            packet.Orientation = new PacketQuaternion(info.Orientation.W, info.Orientation.X, info.Orientation.Y, info.Orientation.Z);
            packet.Velocity = new PacketVector(info.Velocity.X, info.Velocity.Y, info.Velocity.Z);
            packet.AngularVelocity = new PacketVector(info.AngularVelocity.X, info.AngularVelocity.Y, info.AngularVelocity.Z);
            SendPacket(client, packet);
        }
    }

    public void SendExplodeAsteroidMine(uint client, ExplodeAsteroidMinePacket info)
    {
        if (PacketFactory.NewPacket<ServerExplodeAsteroidMinePacket>(Factory, ServerPacketType.ExplodeAsteroidMine) is ServerExplodeAsteroidMinePacket packet)
        {
            packet.Asteroid = info.AsteroidId;
            packet.Position = new PacketVector(info.Position.X, info.Position.Y, info.Position.Z);
            SendPacket(client, packet);
        }
    }

    public void SendDestroyObject(uint client, DestroyObjectPacket info)
    {
        if (PacketFactory.NewPacket<ServerDestroyObjectPacket>(Factory, ServerPacketType.DestroyObject) is ServerDestroyObjectPacket packet)
        {
            packet.Object = info.Id;
            packet.DestroyType = (byte)info.Type;
            SendPacket(client, packet);
        }
    }

    public void SendActivateObject(uint client, ActivateObjectPacket info)
    {
        if (PacketFactory.NewPacket<ServerActivateObjectPacket>(Factory, ServerPacketType.ActivateObject) is ServerActivateObjectPacket packet)
        {
            packet.Id = info.Id;
            packet.Index = info.Index;
            packet.Active = info.Active;
            SendPacket(client, packet);
        }
    }

    public void SendDamageObject(uint client, uint objectId, DamageList damage)
    {
        if (PacketFactory.NewPacket<ServerDamageObjectPacket>(Factory, ServerPacketType.DamageObject) is ServerDamageObjectPacket packet)
        {
            packet.Object = objectId;
            packet.SetDamage(damage);
            SendPacket(client, packet);
        }
    }

    public void SendItemTractored(uint client, ItemTractoredPacket info)
    {
        if (PacketFactory.NewPacket<ServerItemTractoredPacket>(Factory, ServerPacketType.ItemTractored) is ServerItemTractoredPacket packet)
        {
            packet.Loot = info.Loot;
            packet.Ship = info.Ship;
            packet.Tractor = info.Tractor;
            packet.Count = info.Count;
            SendPacket(client, packet);
        }
    }

    public void SendUseItem(uint client, UseItemPacket info)
    {
        if (PacketFactory.NewPacket<ServerUseItemPacket>(Factory, ServerPacketType.UseItem) is ServerUseItemPacket packet)
        {
            packet.Ship = info.Ship;
            packet.Id = info.Id;
            packet.Count = info.Count;
            SendPacket(client, packet);
        }
    }

    public void SendSetHullStatus(uint client, float status)
    {
        if (PacketFactory.NewPacket<ServerSetHullStatusPacket>(Factory, ServerPacketType.SetHullStatus) is ServerSetHullStatusPacket packet)
        {
            packet.Value = status;
            SendPacket(client, packet);
        }
    }

    public void SendSetCollisionGroups(uint client, List<CollisionGroupState> groups)
    {
        if (PacketFactory.NewPacket<ServerSetCollisionGroupsPacket>(Factory, ServerPacketType.SetCollisionGroups) is ServerSetCollisionGroupsPacket packet)
        {
            packet.Groups.AddRange(groups);
            SendPacket(client, packet);
        }
    }

    public void SendBurnFuse(uint client, BurnFusePacket info)
    {
        if (PacketFactory.NewPacket<ServerBurnFusePacket>(Factory, ServerPacketType.BurnFuse) is ServerBurnFusePacket packet)
        {
            packet.Inflictor = info.Inflictor;
            packet.Object = info.Object;
            packet.Fuse = info.FuseId;
            packet.SubObject = info.SubObject;
            packet.FuseTime = info.Time;
            packet.Lifetime = info.Lifetime;
            packet.Lit = info.Ignite;
            SendPacket(client, packet);
        }
    }

    public void SendFormationUpdate(uint client, uint ship, ref Vector offset)
    {
        if (PacketFactory.NewPacket<ServerFormationUpdatePacket>(Factory, ServerPacketType.FormationUpdate) is ServerFormationUpdatePacket packet)
        {
            packet.Ship = ship;
            packet.Offset = new PacketVector(offset.X, offset.Y, offset.Z);
            SendPacket(client, packet);
        }
    }

    public void SendSetDirective(uint client, in SetDirectivePacket info)
    {
        if (PacketFactory.NewPacket<ServerSetDirectivePacket>(Factory, ServerPacketType.SetDirective) is ServerSetDirectivePacket packet)
        {
            packet.Directive = info;
            SendPacket(client, packet);
        }
    }

    public void SendMarkObject(uint client, uint objectId, uint mark)
    {
        if (PacketFactory.NewPacket<ServerMarkObjectPacket>(Factory, ServerPacketType.MarkObject) is ServerMarkObjectPacket packet)
        {
            packet.Object = objectId;
            packet.Mark = (byte)mark;
            SendPacket(client, packet);
        }
    }

    public void SendRemoteObjectCargoUpdate(uint client, uint shipId, EquipmentItemVector cargo)
    {
        if (PacketFactory.NewPacket<ServerRemoteObjectCargoUpdatePacket>(Factory, ServerPacketType.RemoteObjectCargoUpdate) is ServerRemoteObjectCargoUpdatePacket packet)
        {
            packet.Ship = shipId;
            AddEquipment(packet.Equipment, cargo, false);
            SendPacket(client, packet);
        }
    }

    public void SendObjectCargoUpdate(uint client, uint objectId, EquipmentItem item)
    {
        if (PacketFactory.NewPacket<ServerObjectCargoUpdatePacket>(Factory, ServerPacketType.ObjectCargoUpdate) is ServerObjectCargoUpdatePacket packet)
        {
            packet.Object = objectId;
            packet.Id = item.GetId();
            packet.ArchetypeId = item.GetArchetypeId();
            packet.Count = (ushort)item.GetCount();
            packet.Status = item.Status;
            packet.Temporary = item.GetTemporary();
            SendPacket(client, packet);
        }
    }

    public void SendScanNotify(uint client, uint scanner, uint good)
    {
        if (PacketFactory.NewPacket<ServerScanNotifyPacket>(Factory, ServerPacketType.ScanNotify) is ServerScanNotifyPacket packet)
        {
            packet.First = scanner;
            packet.Second = good;
            SendPacket(client, packet);
        }
    }

    public void SendSystemSwitchOut(uint client, SystemSwitchOutPacket info)
    {
        if (PacketFactory.NewPacket<ServerSystemSwitchOutPacket>(Factory, ServerPacketType.SystemSwitchOut) is ServerSystemSwitchOutPacket packet)
        {
            packet.First = info.Ship;
            packet.Second = info.Gate;
            SendPacket(client, packet);
        }
    }

    public void SendSystemSwitchIn(uint client, SystemSwitchInPacket info)
    {
        if (PacketFactory.NewPacket<ServerSystemSwitchInPacket>(Factory, ServerPacketType.SystemSwitchIn) is ServerSystemSwitchInPacket packet)
        {
            packet.Ship = info.Ship;
            packet.GateType = (uint)info.GateType;
            packet.Position = new PacketVector(info.Position.X, info.Position.Y, info.Position.Z);
            packet.Orientation = new PacketQuaternion(info.Orientation.W, info.Orientation.X, info.Orientation.Y, info.Orientation.Z);
            SendPacket(client, packet);
        }
    }

    public void SendLand(uint client, LandPacket info)
    {
        if (PacketFactory.NewPacket<ServerLandPacket>(Factory, ServerPacketType.Land) is ServerLandPacket packet)
        {
            packet.First = info.Ship;
            packet.Third = info.Base;
            packet.Second = info.DockObject;
            SendPacket(client, packet);
        }
    }

    public void SendLaunch(uint client, LaunchPacket info)
    {
        if (PacketFactory.NewPacket<ServerLaunchPacket>(Factory, ServerPacketType.Launch) is ServerLaunchPacket packet)
        {
            packet.Ship = info.Ship;
            packet.DockObject = info.DockObject;
            packet.DockIndex = info.DockIndex;
            packet.Position = new PacketVector(info.Position.X, info.Position.Y, info.Position.Z);
            packet.Orientation = new PacketQuaternion(info.Orientation.W, info.Orientation.X, info.Orientation.Y, info.Orientation.Z);
            SendPacket(client, packet);
        }
    }

    public void SendRequestCreateShipResponse(uint client, bool response, uint ship)
    {
        if (PacketFactory.NewPacket<ServerRequestCreateShipResponsePacket>(Factory, ServerPacketType.RequestCreateShipResponse) is ServerRequestCreateShipResponsePacket packet)
        {
            packet.Ship = ship;
            packet.Response = response;
            SendPacket(client, packet);
        }
    }

    public void SendSetShipArchetype(uint client, uint archetypeId)
    {
        if (PacketFactory.NewPacket<ServerSetShipArchetypePacket>(Factory, ServerPacketType.SetShipArchetype) is ServerSetShipArchetypePacket packet)
        {
            packet.Value = archetypeId;
            SendPacket(client, packet);
        }
    }

    public void SendSetEquipment(uint client, EquipmentItemVector equipment)
    {
        if (PacketFactory.NewPacket<ServerSetEquipmentPacket>(Factory, ServerPacketType.SetEquipment) is ServerSetEquipmentPacket packet)
        {
            AddEquipment(packet.Equipment, equipment, true);
            SendPacket(client, packet);
        }
    }

    public void SendAddItem(uint client, uint combined, EquipmentItem item)
    {
        if (PacketFactory.NewPacket<ServerSetAddItemPacket>(Factory, ServerPacketType.SetAddItem) is ServerSetAddItemPacket packet)
        {
            packet.ArchetypeId = item.GetArchetypeId();
            packet.Id = item.GetId();
            packet.Status = item.Status;
            packet.Count = (uint)item.GetCount();
            packet.Equipped = item.IsEquipped();
            packet.Temporary = item.GetTemporary();
            packet.Combined = combined;
            if (!item.IsInternal())
            {
                packet.SetHardpoint(item.GetHardpoint().Value);
            }
            SendPacket(client, packet);
        }
    }

    public void SendRemoveItem(uint client, uint result, ushort id, uint count)
    {
        if (PacketFactory.NewPacket<ServerSetRemoveItemPacket>(Factory, ServerPacketType.SetRemoveItem) is ServerSetRemoveItemPacket packet)
        {
            packet.Third = result;
            packet.First = id;
            packet.Second = count;
            SendPacket(client, packet);
        }
    }

    public void SendSetCash(uint client, uint cash)
    {
        if (PacketFactory.NewPacket<ServerSetCashPacket>(Factory, ServerPacketType.SetCash) is ServerSetCashPacket packet)
        {
            packet.Value = cash;
            SendPacket(client, packet);
        }
    }

    public void SendSetReputation(uint client, SetReputationPacket info)
    {
        if (PacketFactory.NewPacket<ServerSetReputationPacket>(Factory, ServerPacketType.SetReputation) is ServerSetReputationPacket packet)
        {
            packet.Reputation = (uint)info.Vibe;
            packet.Affiliation = info.Affiliation;
            packet.FirstName.CopyFrom(info.FirstName);
            packet.SecondName.CopyFrom(info.SecondName);
            packet.SetName(info.Name);
            AddRelations(packet.Relations, info.Relations, info.RelationCount);
            packet.Attitude = info.Attitude;
            SendPacket(client, packet);
        }
    }

    public void SendRequestSpaceScript(uint client, RequestSpaceScriptPacket info)
    {
        if (PacketFactory.NewPacket<ServerRequestSpaceScriptPacket>(Factory, ServerPacketType.RequestSpaceScript) is ServerRequestSpaceScriptPacket packet)
        {
            packet.Object = info.Object;
            packet.Offset = info.Position;
            if (info.Kind == 1)
            {
                packet.WithoutOffset = true;
            }
            else if (info.Kind == 2)
            {
                packet.WithoutOffset = false;
            }
            packet.SetScript(info.Script);
            SendPacket(client, packet);
        }
    }

    public void SendComm(uint client, uint sender, uint receiver, uint voice, Costume costume, uint name, global::System.ReadOnlySpan<uint> lines, int lineCount, uint type, float radioSilence, bool hasCostume)
    {
        if (PacketFactory.NewPacket<ServerSendCommPacket>(Factory, ServerPacketType.SendComm) is ServerSendCommPacket packet)
        {
            packet.Sender = sender;
            packet.Receiver = receiver;
            packet.Voice = voice;
            packet.Costume = costume;
            packet.Name = name;
            packet.SetLines(lines, lineCount);
            packet.Kind = type;
            packet.RadioSilence = radioSilence;
            packet.HasCostume = hasCostume;
            SendPacket(client, packet);
        }
    }

    public void SendNeuralNetMessage(uint client, uint message)
    {
        if (PacketFactory.NewPacket<ServerSendNeuroNetMessagePacket>(Factory, ServerPacketType.SendNeuroNetMessage) is ServerSendNeuroNetMessagePacket packet)
        {
            packet.Value = message;
            SendPacket(client, packet);
        }
    }

    public void SendSetMissionMessage(uint client, SetMissionMessagePacket info)
    {
        if (PacketFactory.NewPacket<ServerSetMissionMessagePacket>(Factory, ServerPacketType.SetMissionMessage) is ServerSetMissionMessagePacket packet)
        {
            packet.Text.CopyFrom(info.Text);
            packet.Kind = info.Type;
            SendPacket(client, packet);
        }
    }

    public void SendSetMissionObjectives(uint client, SetMissionObjectivesPacket info)
    {
        ServerSetMissionObjectivesPacket? packet = PacketFactory.NewPacket<ServerSetMissionObjectivesPacket>(Factory, ServerPacketType.SetMissionObjectives);
        if (packet == null)
        {
            return;
        }

        packet.Mission = info.MissionId;
        packet.MissionType = info.MissionType;
        packet.Title.CopyFrom(info.Title);
        packet.Text.CopyFrom(info.Text);

        for (uint objectiveIndex = 0; objectiveIndex < info.ObjectiveCount; objectiveIndex++)
        {
            ServerSetMissionObjectivesPacket.Objective objective = new ServerSetMissionObjectivesPacket.Objective();

            objective.State = (byte)info.Objectives[objectiveIndex].State;
            objective.Text.CopyFrom(info.Objectives[objectiveIndex].Text);
            packet.AddObjective(objective);
        }

        SendPacket(client, packet);
    }

    public void SendSetMissionObjectiveState(uint client, SetMissionObjectiveStatePacket info)
    {
        if (PacketFactory.NewPacket<ServerSetMissionObjectiveStatePacket>(Factory, ServerPacketType.SetMissionObjectiveState) is ServerSetMissionObjectiveStatePacket packet)
        {
            packet.Mission = info.MissionId;
            packet.Index = info.Objective;
            packet.State = (ushort)info.State;
            SendPacket(client, packet);
        }
    }

    public void SendMissionSaveA(uint client, uint saveStringId)
    {
        if (PacketFactory.NewPacket<ServerMissionSaveAPacket>(Factory, ServerPacketType.MissionSaveA) is ServerMissionSaveAPacket packet)
        {
            packet.Value = saveStringId;
            SendPacket(client, packet);
        }
    }

    public void SendLoadHint(uint client, CostumeHint hint)
    {
        if (PacketFactory.NewPacket<ServerLoadHintPacket>(Factory, ServerPacketType.LoadHint) is ServerLoadHintPacket packet)
        {
            packet.Hint.CopyFrom(hint);
            SendPacket(client, packet);
        }
    }

    public void SendRequestReturned(uint client, uint ship, uint type, int response, int parameter)
    {
        if (PacketFactory.NewPacket<ServerRequestReturnedPacket>(Factory, ServerPacketType.RequestReturned) is ServerRequestReturnedPacket packet)
        {
            packet.Ship = ship;
            packet.RequestType = (byte)type;
            packet.Response = (sbyte)response;
            packet.Parameter = (sbyte)parameter;
            SendPacket(client, packet);
        }
    }

    public void SendSetCamera(uint client, SetCameraPacket info)
    {
        if (PacketFactory.NewPacket<ServerSetCameraPacket>(Factory, ServerPacketType.SetCamera) is ServerSetCameraPacket packet)
        {
            packet.Position = new PacketVector(info.Position.X, info.Position.Y, info.Position.Z);
            packet.Orientation = new PacketQuaternion(info.Orientation.W, info.Orientation.X, info.Orientation.Y, info.Orientation.Z);
            SendPacket(client, packet);
        }
    }

    public void SendRevertCamera(uint client)
    {
        if (PacketFactory.NewPacket<ServerRevertCameraPacket>(Factory, ServerPacketType.RevertCamera) is ServerRevertCameraPacket packet)
        {
            SendPacket(client, packet);
        }
    }

    public void SendSetMusic(uint client, uint spaceMusic, uint dangerMusic, uint battleMusic, uint overrideMusic, bool playOnce, float crossFadeDuration)
    {
        if (PacketFactory.NewPacket<ServerSetMusicPacket>(Factory, ServerPacketType.SetMusic) is ServerSetMusicPacket packet)
        {
            packet.SpaceMusic = spaceMusic;
            packet.DangerMusic = dangerMusic;
            packet.BattleMusic = battleMusic;
            packet.OverrideMusic = overrideMusic;
            packet.PlayOnce = playOnce;
            packet.CrossFadeDuration = crossFadeDuration;
            SendPacket(client, packet);
        }
    }

    public void SendCancelMusic(uint client)
    {
        if (PacketFactory.NewPacket<ServerCancelMusicPacket>(Factory, ServerPacketType.CancelMusic) is ServerCancelMusicPacket packet)
        {
            SendPacket(client, packet);
        }
    }

    public void SendPlaySoundEffect(uint client, uint sound)
    {
        if (PacketFactory.NewPacket<ServerPlaySoundEffectPacket>(Factory, ServerPacketType.PlaySoundEffect) is ServerPlaySoundEffectPacket packet)
        {
            packet.Value = sound;
            SendPacket(client, packet);
        }
    }

    public void SendPlayerList(uint client, string? name, uint player, bool quiet)
    {
        if (PacketFactory.NewPacket<ServerPlayerListPacket>(Factory, ServerPacketType.PlayerList) is ServerPlayerListPacket packet)
        {
            packet.Action = 1;
            packet.Quiet = quiet;
            packet.SetName(name, player);
            SendPacket(client, packet);
        }
    }

    public void PlayerIsLeavingServer(uint client, uint player)
    {
        if (PacketFactory.NewPacket<ServerPlayerListPacket>(Factory, ServerPacketType.PlayerList) is ServerPlayerListPacket packet)
        {
            packet.Action = 2;
            packet.SetName(null, player);
            SendPacket(client, packet);
        }
    }

    public void SendShipGroup(uint client, uint shipId, uint groupId)
    {
        if (PacketFactory.NewPacket<ServerMiscellaneousObjectUpdatePacket>(Factory, ServerPacketType.MiscellaneousObjectUpdate) is ServerMiscellaneousObjectUpdatePacket packet)
        {
            packet.SetShip(shipId);
            packet.SetGroup(groupId);
            SendPacket(client, packet);
        }
    }

    public void SendGroupMission(uint client, uint mission, uint setBy)
    {
        if (PacketFactory.NewPacket<ServerMiscellaneousObjectUpdatePacket>(Factory, ServerPacketType.MiscellaneousObjectUpdate) is ServerMiscellaneousObjectUpdatePacket packet)
        {
            packet.SetMission(mission, setBy);
            SendPacket(client, packet);
        }
    }

    public void SendMessageOfTheDay(uint client, string text)
    {
        if (PacketFactory.NewPacket<ServerMiscellaneousObjectUpdatePacket>(Factory, ServerPacketType.MiscellaneousObjectUpdate) is ServerMiscellaneousObjectUpdatePacket packet)
        {
            packet.SetMessageOfTheDay(text);
            SendPacket(client, packet);
        }
    }

    public void SendShipAffiliation(uint client, uint shipId, uint affiliation)
    {
        if (PacketFactory.NewPacket<ServerMiscellaneousObjectUpdatePacket>(Factory, ServerPacketType.MiscellaneousObjectUpdate) is ServerMiscellaneousObjectUpdatePacket packet)
        {
            packet.SetShip(shipId);
            packet.SetAffiliation(affiliation);
            SendPacket(client, packet);
        }
    }

    public void SendPlayerRank(uint client, uint player, uint rank)
    {
        if (PacketFactory.NewPacket<ServerMiscellaneousObjectUpdatePacket>(Factory, ServerPacketType.MiscellaneousObjectUpdate) is ServerMiscellaneousObjectUpdatePacket packet)
        {
            packet.SetPlayer(player);
            packet.SetRank((ushort)rank);
            SendPacket(client, packet);
        }
    }

    public void SendPlayerGroup(uint client, uint player, uint groupId)
    {
        if (PacketFactory.NewPacket<ServerMiscellaneousObjectUpdatePacket>(Factory, ServerPacketType.MiscellaneousObjectUpdate) is ServerMiscellaneousObjectUpdatePacket packet)
        {
            packet.SetPlayer(player);
            packet.SetGroup(groupId);
            SendPacket(client, packet);
        }
    }

    public void SendPlayerSystem(uint client, uint player, uint system)
    {
        if (PacketFactory.NewPacket<ServerMiscellaneousObjectUpdatePacket>(Factory, ServerPacketType.MiscellaneousObjectUpdate) is ServerMiscellaneousObjectUpdatePacket packet)
        {
            packet.SetPlayer(player);
            packet.SetSystem(system);
            SendPacket(client, packet);
        }
    }

    public void SendFormationMembers(uint client, List<uint> members)
    {
        if (PacketFactory.NewPacket<ServerMiscellaneousObjectUpdatePacket>(Factory, ServerPacketType.MiscellaneousObjectUpdate) is ServerMiscellaneousObjectUpdatePacket packet)
        {
            foreach (uint formationShip in members)
            {
                packet.AddFormationShip(formationShip);
            }
            SendPacket(client, packet);
        }
    }

    public virtual void DispatchChat(ChatId recipient, ChatId from, uint size, byte[]? rdl)
    {
        if (PacketFactory.NewPacket<CommonChatMessagePacket>(Factory, CommonPacketType.ChatMessage) is CommonChatMessagePacket packet)
        {
            packet.SetMessage(rdl, size);
            packet.To = recipient;
            packet.From = from;
            SendPacket(recipient.Id, packet);
        }
    }

    internal static void AddEquipment(PacketEquipList list, EquipmentItemVector equipment, bool includeMounted)
    {
        foreach (EquipmentItem equipmentItem in equipment.Equip)
        {
            if (includeMounted || !equipmentItem.IsEquipped())
            {
                list.Add(PacketEquipItem.FromEquipmentItem(equipmentItem));
            }
        }
    }

    internal static void SetCreateObject(CreateObjectPacket? packet, EquippedObjectCreateInfo info)
    {
        packet.Id = info.Id;
        packet.ArchetypeId = info.ArchetypeId;
        packet.Base = info.Base;
        packet.Reputation = info.Vibe;
        packet.VoiceId = info.VoiceId;
        packet.HitPoints = info.HitPoints;
        packet.Loadout = info.Loadout;
        packet.Costume.CopyFrom(info.Costume);
        packet.Position = new PacketVector(info.Position.X, info.Position.Y, info.Position.Z);
        packet.Orientation = new PacketQuaternion(info.Orientation.W, info.Orientation.X, info.Orientation.Y, info.Orientation.Z);
        AddEquipment(packet.Equipment, info.Equipment, true);
        packet.Groups.AddRange(info.CollisionGroups);
    }

    internal static void AddRelations(List<ReputationRelation> list, ReputationRelation[]? relations, uint count)
    {
        for (uint relationIndex = 0; relationIndex < count; relationIndex++)
        {
            list.Add(relations[relationIndex]);
        }
    }

    internal static void GetEquipment(EquipmentItemList list, EquipmentListPacket? packet)
    {
        foreach (PacketEquipItem? item in packet.Equipment.GetItems())
        {
            list.Equip.Add(new EquipmentItem());
            PacketEquipItem.ToEquipmentItem(list.Equip[^1], item);
        }
    }

    internal static EquipmentItem GetTradeItem(CommonPlayerTradePacket? packet, bool withStatus)
    {
        EquipmentItem item = new EquipmentItem();

        item.SetArchetypeId(packet.ArchetypeId);
        item.SetCount((int)packet.Count);
        if (withStatus)
        {
            item.SetStatus(packet.Status);
        }
        item.SetId(packet.Id);
        return item;
    }

    public void HandlePacket(uint client, Packet? packet)
    {
        switch (packet.Type >> 16)
        {
        case PacketDirection.Common:
            HandleCommonPacket(packet, client);
            break;

        case PacketDirection.Client:
            HandleClientPacket(packet, client);
            break;
        }
    }

    private void HandlePlayerTrade(CommonPlayerTradePacket? packet, uint client)
    {
        switch (packet.Event)
        {
        case PlayerTradeEvent.Initiate:
            GameServer.InitiateTrade(client, packet.Target);
            break;

        case PlayerTradeEvent.Terminate:
            GameServer.TerminateTrade(client, (TradeResult)packet.Reason);
            break;

        case PlayerTradeEvent.Accept:
            GameServer.AcceptTrade(client, packet.Accept);
            break;

        case PlayerTradeEvent.SetMoney:
            GameServer.SetTradeMoney(client, packet.Money);
            break;

        case PlayerTradeEvent.AddEquipment:
            GameServer.AddTradeEquipment(client, GetTradeItem(packet, true));
            break;

        case PlayerTradeEvent.RemoveEquipment:
            GameServer.RemoveTradeEquipment(client, GetTradeItem(packet, false));
            break;

        case PlayerTradeEvent.Request:
            GameServer.RequestTrade(client, packet.Target);
            break;

        case PlayerTradeEvent.StopRequest:
            GameServer.StopTradeRequest(packet.Target);
            break;
        }
    }

    private void HandleCommonPacket(Packet? packet, uint client)
    {
        switch (packet.Type)
        {
        case CommonPacketType.TractorObjects:
            {
                CommonTractorObjectsPacket received = (CommonTractorObjectsPacket)packet;
                TractorRequest info = new TractorRequest();

                info.Ship = received.Ship;
                info.Tractor = received.Tractor;
                info.Objects = received.Objects;
                GameServer.TractorObjects(client, info);
            }
            break;

        case CommonPacketType.FireWeapon:
            {
                CommonFireWeaponPacket received = (CommonFireWeaponPacket)packet;
                FireWeaponRequest info = new FireWeaponRequest();

                info.Object = received.Object;
                info.Target = new Vector(received.Target.X, received.Target.Y, received.Target.Z);
                info.HardpointIds = received.HardpointIds;
                GameServer.FireWeapon(client, info);
            }
            break;

        case CommonPacketType.SetWeaponGroup:
            GameServer.SetWeaponGroup(client, ((CommonSetWeaponGroupPacket)packet).Groups);
            break;

        case CommonPacketType.SetVisitedState:
            GameServer.SetVisitedState(client, ((CommonSetVisitedStatePacket)packet).Visits);
            break;

        case CommonPacketType.RequestBestPath:
            GameServer.RequestBestPath(client, ((CommonRequestBestPathPacket)packet).Path);
            break;

        case CommonPacketType.RequestPlayerStats:
            GameServer.RequestPlayerStats(client);
            break;

        case CommonPacketType.PopUpDialog:
            GameServer.PopUpDialog(client, ((CommonPopUpDialogPacket)packet).Button);
            break;

        case CommonPacketType.RequestGroupPositions:
            GameServer.RequestGroupPositions(client);
            break;

        case CommonPacketType.SetMissionLog:
            GameServer.SetMissionLog(client, ((CommonSetMissionLogPacket)packet).Log);
            break;

        case CommonPacketType.SetInterfaceState:
            GameServer.SetInterfaceState(client, ((CommonSetInterfaceStatePacket)packet).State);
            break;

        case CommonPacketType.RequestRankLevel:
            GameServer.RequestRankLevel(client);
            break;

        case CommonPacketType.PlayerTrade:
            HandlePlayerTrade((CommonPlayerTradePacket)packet, client);
            break;

        case CommonPacketType.SetTarget:
            {
                CommonSetTargetPacket received = (CommonSetTargetPacket)packet;
                SetTargetRequest info = new SetTargetRequest();

                info.Ship = received.Ship;
                info.Target = received.Target;
                info.Slot = received.Slot;
                info.SubObjectId = received.SubObjectId;
                GameServer.SetTarget(client, info);
            }
            break;

        case CommonPacketType.ChatMessage:
            {
                CommonChatMessagePacket received = (CommonChatMessagePacket)packet;
                GameChatServer.SubmitChat(new ChatId(client), received.MessageSize, received.Message, received.To, -1);
            }
            break;

        case CommonPacketType.ActivateEquipment:
            {
                CommonActivateEquipmentPacket received = (CommonActivateEquipmentPacket)packet;
                ActivateEquipmentRequest info = new ActivateEquipmentRequest();

                info.Ship = received.Ship;
                info.Activate = received.Activate;
                info.Id = received.Id;
                GameServer.ActivateEquipment(client, info);
            }
            break;

        case CommonPacketType.ActivateCruise:
            {
                CommonActivateCruisePacket received = (CommonActivateCruisePacket)packet;
                ActivateCruiseRequest info = new ActivateCruiseRequest();

                info.Ship = received.Ship;
                info.Activate = received.Activate;
                info.Disrupted = received.Disrupted;
                GameServer.ActivateCruise(client, info);
            }
            break;

        case CommonPacketType.ActivateThrusters:
            {
                CommonActivateThrustersPacket received = (CommonActivateThrustersPacket)packet;
                ActivateThrustersRequest info = new ActivateThrustersRequest();

                info.Ship = received.Ship;
                info.Activate = received.Activate;
                GameServer.ActivateThrusters(client, info);
            }
            break;

        case CommonPacketType.GoTradelane:
            {
                CommonGoTradelanePacket received = (CommonGoTradelanePacket)packet;
                GoTradelaneRequest info = new GoTradelaneRequest();

                info.Ship = received.Ship;
                info.FirstRing = received.FirstRing;
                info.SecondRing = received.SecondRing;
                info.Instant = received.Instant;
                GameServer.GoTradelane(client, info);
            }
            break;

        case CommonPacketType.StopTradelane:
            {
                CommonStopTradelanePacket received = (CommonStopTradelanePacket)packet;
                GameServer.StopTradelane(client, received.Ship, received.FirstRing, received.SecondRing);
            }
            break;

        case CommonPacketType.JettisonCargo:
            {
                CommonJettisonCargoPacket received = (CommonJettisonCargoPacket)packet;
                JettisonCargoRequest info = new JettisonCargoRequest();

                info.Ship = received.Ship;
                info.Slot = received.Slot;
                info.Count = received.Count;
                GameServer.JettisonCargo(client, info);
            }
            break;

        case CommonPacketType.UpdateObject:
            {
                ref readonly UpdateObjectData data = ref ((CommonUpdateObjectPacket)packet).Data;
                ObjectUpdateInfo info = new ObjectUpdateInfo();

                info.Position = new Vector(data.Position.X, data.Position.Y, data.Position.Z);
                info.Direction.W = data.Orientation.W;
                info.Direction.X = data.Orientation.X;
                info.Direction.Y = data.Orientation.Y;
                info.Direction.Z = data.Orientation.Z;
                info.ObjectId = data.ObjectId;
                info.State = data.State;
                info.Timestamp = data.Timestamp;
                info.Throttle = data.Throttle;
                GameServer.UpdateObject(info, client);
            }
            break;
        }
    }

    private void HandleClientPacket(Packet? packet, uint client)
    {
        switch (packet.Type)
        {
        case ClientPacketType.CommComplete:
            {
                ClientCommCompletePacket received = (ClientCommCompletePacket)packet;
                GameServer.CommComplete(received.Sender, received.Receiver, received.Line, (CommResult)received.Result);
            }
            break;

        case ClientPacketType.Dock:
            GameServer.Dock(((ClientDockPacket)packet).Value, client);
            break;

        case ClientPacketType.MineAsteroid:
            {
                ClientMineAsteroidPacket received = (ClientMineAsteroidPacket)packet;
                GameServer.MineAsteroid(received.SystemId, new Vector(received.Position.X, received.Position.Y, received.Position.Z), received.CrateId, received.LootId, received.Count);
            }
            break;

        case ClientPacketType.SetManeuver:
            {
                ClientSetManeuverPacket received = (ClientSetManeuverPacket)packet;
                SetManeuverRequest info = default;

                info.Target = received.First;
                info.Ship = received.Second;
                info.Maneuver = received.Third;
                GameServer.SetManeuver(client, info);
            }
            break;

        case ClientPacketType.RequestShipArchetype:
            GameServer.RequestShipArchetype(((ClientRequestShipArchetypePacket)packet).Value, client);
            break;

        case ClientPacketType.RequestEquipment:
            {
                EquipmentItemList equipment = new EquipmentItemList();

                GetEquipment(equipment, (ClientRequestEquipmentPacket)packet);
                GameServer.RequestEquipment(equipment, client);
            }
            break;

        case ClientPacketType.RequestAddItem:
            {
                ClientRequestAddItemPacket received = (ClientRequestAddItemPacket)packet;
                GameServer.RequestAddItem(received.GoodId, received.Hardpoint, received.Count, received.Status, received.Mounted, client);
            }
            break;

        case ClientPacketType.RequestRemoveItem:
            {
                ClientRequestRemoveItemPacket received = (ClientRequestRemoveItemPacket)packet;
                GameServer.RequestRemoveItem((ushort)received.First, (int)received.Second, client);
            }
            break;

        case ClientPacketType.RequestModifyItem:
            {
                ClientRequestModifyItemPacket received = (ClientRequestModifyItemPacket)packet;
                GameServer.RequestModifyItem((ushort)received.SlotId, received.Hardpoint, received.Count, received.Status, received.Mounted, client);
            }
            break;

        case ClientPacketType.RequestSetCash:
            GameServer.RequestSetCash((int)((ClientRequestSetCashPacket)packet).Value, client);
            break;

        case ClientPacketType.SaveGame:
            {
                ClientSaveGamePacket received = (ClientSaveGamePacket)packet;
                GameServer.SaveGame(received.Id, received.Description, client);
            }
            break;

        case ClientPacketType.MissionSaveB:
            GameServer.MissionSaveB(client, ((ClientMissionSaveBPacket)packet).Value);
            break;

        case ClientPacketType.RequestChangeCash:
            GameServer.RequestChangeCash((int)((ClientRequestChangeCashPacket)packet).Value, client);
            break;

        case ClientPacketType.Login:
            {
                LoginRequest data = ((ClientLoginPacket)packet).Data;
                GameServer.Login(new LoginRequest { Account = FixedField.Text(data.Account, LoginRequest.MaxAccountLength), NewAccount = data.NewAccount }, client);
            }
            break;

        case ClientPacketType.RequestCharacterInfo:
            GameServer.RequestCharacterInfo(client, false);
            break;

        case ClientPacketType.SkipAutosave:
            GameServer.CharacterSkipAutosave(client);
            break;

        case ClientPacketType.SelectCharacter:
            GameServer.CharacterSelect(((ClientSelectCharacterPacket)packet).Id, client);
            break;

        case ClientPacketType.CreateNewCharacter:
            GameServer.CreateNewCharacter(((ClientCreateNewCharacterPacket)packet).Data, client);
            break;

        case ClientPacketType.DestroyCharacter:
            GameServer.DestroyCharacter(((ClientDestroyCharacterPacket)packet).Id, client);
            break;

        case ClientPacketType.EnterBase:
            GameServer.BaseEnter(((ClientEnterBasePacket)packet).Value, client);
            break;

        case ClientPacketType.MunitionCollision:
            {
                ClientMunitionCollisionPacket received = (ClientMunitionCollisionPacket)packet;
                MunitionCollisionInfo info = new MunitionCollisionInfo();

                info.Munition = received.Munition;
                info.Attacker = received.Attacker;
                info.Target = received.Target;
                info.TargetSubObject = received.SubObject;
                GameServer.MunitionCollision(info, client);
            }
            break;

        case ClientPacketType.MissionResponse:
            {
                ClientMissionResponsePacket received = (ClientMissionResponsePacket)packet;
                GameServer.MissionResponse(received.Id, received.Kind, received.Accepted, client);
            }
            break;

        case ClientPacketType.GameflowSelectObject:
            GameServer.SelectGameflowObject(((ClientGameflowSelectObjectPacket)packet).Value, client);
            break;

        case ClientPacketType.BadlandsObjectCollision:
            {
                ClientBadlandsObjectCollisionPacket received = (ClientBadlandsObjectCollisionPacket)packet;
                BadlandsCollisionInfo info = default;

                info.Mine = received.Mine;
                info.Object = received.Object;
                GameServer.BadlandsCollision(info);
            }
            break;

        case ClientPacketType.ObjectCollision:
            {
                ClientObjectCollisionPacket received = (ClientObjectCollisionPacket)packet;
                ObjectCollisionInfo info = default;

                info.Attacker = received.Attacker;
                info.Target = received.Target;
                info.TargetSubObject = received.SubObject;
                info.Damage = received.Damage;
                GameServer.ObjectCollision(info);
            }
            break;

        case ClientPacketType.ExitBase:
            GameServer.BaseExit(((ClientExitBasePacket)packet).Value, client);
            break;

        case ClientPacketType.EnterLocation:
            GameServer.LocationEnter(((ClientEnterLocationPacket)packet).Value, client);
            break;

        case ClientPacketType.ExitLocation:
            GameServer.LocationExit(((ClientExitLocationPacket)packet).Value, client);
            break;

        case ClientPacketType.RequestBaseInfo:
            {
                ClientRequestBaseInfoPacket received = (ClientRequestBaseInfoPacket)packet;
                GameServer.BaseInfoRequest(received.Id, client, received.Enter);
            }
            break;

        case ClientPacketType.RequestLocationInfo:
            {
                ClientRequestLocationInfoPacket received = (ClientRequestLocationInfoPacket)packet;
                GameServer.LocationInfoRequest(received.Id, client, received.Enter);
            }
            break;

        case ClientPacketType.RequestEvent:
            {
                ClientRequestEventPacket received = (ClientRequestEventPacket)packet;
                GameServer.RequestEvent(received.RequestType, received.Ship, received.Target, received.Parameter, received.NoTimeout);
            }
            break;

        case ClientPacketType.RequestCancel:
            {
                ClientRequestCancelPacket received = (ClientRequestCancelPacket)packet;
                GameServer.RequestCancel(received.RequestType, received.Ship, received.Target, (uint)received.Parameter);
            }
            break;

        case ClientPacketType.RequestUseItem:
            {
                ClientRequestUseItemPacket received = (ClientRequestUseItemPacket)packet;
                UseItemRequest info = default;

                info.Ship = received.Ship;
                info.Id = received.Id;
                info.Count = received.Count;
                GameServer.RequestUseItem(info, client);
            }
            break;

        case ClientPacketType.RequestInvincibility:
            {
                ClientRequestInvincibilityPacket received = (ClientRequestInvincibilityPacket)packet;
                GameServer.RequestInvincibility(received.Ship, received.Enable, (InvincibilityReason)received.Reason, client);
            }
            break;

        case ClientPacketType.CargoScan:
            {
                ClientCargoScanPacket received = (ClientCargoScanPacket)packet;
                GameServer.ScanCargo(received.First, received.Second);
            }
            break;

        case ClientPacketType.SystemSwitchOutComplete:
            GameServer.SystemSwitchOutComplete(((ClientSystemSwitchOutCompletePacket)packet).Value, client);
            break;

        case ClientPacketType.RequestLaunch:
            GameServer.PlayerLaunch(((ClientRequestLaunchPacket)packet).Value, client);
            break;

        case ClientPacketType.RequestCreateShip:
            GameServer.RequestCreateShip(client);
            break;

        case ClientPacketType.RtcDone:
            GameServer.RtcDone(((ClientRtcDonePacket)packet).Value);
            break;

        case ClientPacketType.AbortMission:
            GameServer.AbortMission(client);
            break;

        case ClientPacketType.LaunchComplete:
            {
                ClientLaunchCompletePacket received = (ClientLaunchCompletePacket)packet;
                GameServer.LaunchComplete(received.First, received.Second);
            }
            break;

        case ClientPacketType.JumpInComplete:
            {
                ClientJumpInCompletePacket received = (ClientJumpInCompletePacket)packet;
                GameServer.JumpInComplete(received.First, received.Second);
            }
            break;

        case ClientPacketType.Hail:
            {
                ClientHailPacket received = (ClientHailPacket)packet;
                GameServer.Hail(received.First, received.Second, received.Third);
            }
            break;

        case ClientPacketType.RequestCollisionGroups:
            GameServer.RequestCollisionGroups(((ClientRequestCollisionGroupsPacket)packet).Groups, client);
            break;

        case ClientPacketType.RequestHullStatus:
            GameServer.RequestHullStatus(((ClientRequestHullStatusPacket)packet).Value, client);
            break;

        case ClientPacketType.RequestDifficultyScale:
            GameServer.RequestDifficultyScale(((ClientRequestDifficultyScalePacket)packet).Value, client);
            break;
        }
    }
}
