using System;
using System.Diagnostics.CodeAnalysis;
using System.Collections.Generic;
using Liberty.Game.Common;
using Liberty.Game.Common.Ai;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Network;

public abstract class ClientStub : IClient, IChatClient
{
    public abstract void SendPacket(ClientId client, Packet? packet);

    public abstract bool Startup(uint maxPlayers, uint port);

    public abstract void Shutdown();

    public abstract void DispatchMessages();

    public abstract void DropClient(ClientId client);

    public abstract double GetLinkSaturation(ClientId client);

    public ClientStub()
    {
        Factory = null;
    }

    public PacketFactory? Factory;

    [AllowNull]
    public IServer GameServer { get => field ?? throw new InvalidOperationException("The stub has no game server."); set; }

    [AllowNull]
    public IChatServer GameChatServer { get => field ?? throw new InvalidOperationException("The stub has no chat server."); set; }

    public void SendFireWeapon(ClientId client, FireWeaponRequest info)
    {
        if (PacketFactory.NewPacket<CommonFireWeaponPacket>(Factory, PacketType.FireWeapon) is CommonFireWeaponPacket packet)
        {
            packet.Object = info.Object;
            packet.Target = new PacketVector(info.Target.X, info.Target.Y, info.Target.Z);
            packet.HardpointIds.AddRange(info.HardpointIds);
            SendPacket(client, packet);
        }
    }

    public void SendActivateEquipment(ClientId client, ActivateEquipmentRequest info)
    {
        if (PacketFactory.NewPacket<CommonActivateEquipmentPacket>(Factory, PacketType.ActivateEquipment) is CommonActivateEquipmentPacket packet)
        {
            packet.Ship = info.Ship;
            packet.Id = info.Id;
            packet.Activate = info.Activate;
            SendPacket(client, packet);
        }
    }

    public void SendActivateCruise(ClientId client, ActivateCruiseRequest info)
    {
        if (PacketFactory.NewPacket<CommonActivateCruisePacket>(Factory, PacketType.ActivateCruise) is CommonActivateCruisePacket packet)
        {
            packet.Ship = info.Ship;
            packet.Activate = info.Activate;
            packet.Disrupted = info.Disrupted;
            SendPacket(client, packet);
        }
    }

    public void SendActivateThrusters(ClientId client, ActivateThrustersRequest info)
    {
        if (PacketFactory.NewPacket<CommonActivateThrustersPacket>(Factory, PacketType.ActivateThrusters) is CommonActivateThrustersPacket packet)
        {
            packet.Ship = info.Ship;
            packet.Activate = info.Activate;
            SendPacket(client, packet);
        }
    }

    public void SendSetTarget(ClientId client, SetTargetRequest info)
    {
        if (PacketFactory.NewPacket<CommonSetTargetPacket>(Factory, PacketType.SetTarget) is CommonSetTargetPacket packet)
        {
            packet.Ship = info.Ship;
            packet.Target = info.Target;
            packet.Slot = info.Slot;
            packet.SubObjectId = info.SubObjectId;
            SendPacket(client, packet);
        }
    }

    public void SendTractorObjects(ClientId client, TractorRequest info)
    {
        if (PacketFactory.NewPacket<CommonTractorObjectsPacket>(Factory, PacketType.TractorObjects) is CommonTractorObjectsPacket packet)
        {
            packet.Ship = info.Ship;
            packet.Tractor = info.Tractor;
            packet.Objects.AddRange(info.Objects);
            SendPacket(client, packet);
        }
    }

    public void SendGoTradelane(ClientId client, GoTradelaneRequest info)
    {
        if (PacketFactory.NewPacket<CommonGoTradelanePacket>(Factory, PacketType.GoTradelane) is CommonGoTradelanePacket packet)
        {
            packet.Ship = info.Ship;
            packet.FirstRing = info.FirstRing;
            packet.SecondRing = info.SecondRing;
            packet.Instant = info.Instant;
            SendPacket(client, packet);
        }
    }

    public void SendStopTradelane(ClientId client, ObjectId ship, ObjectId firstRing)
    {
        if (PacketFactory.NewPacket<CommonStopTradelanePacket>(Factory, PacketType.StopTradelane) is CommonStopTradelanePacket packet)
        {
            packet.Ship = ship;
            SendPacket(client, packet);
        }
    }

    public void SendJettisonCargo(ClientId client, JettisonCargoRequest info)
    {
        if (PacketFactory.NewPacket<CommonJettisonCargoPacket>(Factory, PacketType.JettisonCargo) is CommonJettisonCargoPacket packet)
        {
            packet.Ship = info.Ship;
            packet.Slot = info.Slot;
            packet.Count = info.Count;
            SendPacket(client, packet);
        }
    }

    public void SendUpdateObject(ClientId client, SimpleObjectUpdateInfo info)
    {
        if (PacketFactory.NewPacket<CommonUpdateObjectPacket>(Factory, PacketType.UpdateObject) is CommonUpdateObjectPacket packet)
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

    public void SendSetWeaponGroup(ClientId client, string groups)
    {
        if (PacketFactory.NewPacket<CommonSetWeaponGroupPacket>(Factory, PacketType.SetWeaponGroup) is CommonSetWeaponGroupPacket packet)
        {
            packet.Groups = groups;
            SendPacket(client, packet);
        }
    }

    public void SendSetVisitedState(ClientId client, List<VisitEntry> visits)
    {
        if (PacketFactory.NewPacket<CommonSetVisitedStatePacket>(Factory, PacketType.SetVisitedState) is CommonSetVisitedStatePacket packet)
        {
            packet.Visits.AddRange(visits);
            SendPacket(client, packet);
        }
    }

    public void SendRequestBestPath(ClientId client, BestPath path)
    {
        if (PacketFactory.NewPacket<CommonRequestBestPathPacket>(Factory, PacketType.RequestBestPath) is CommonRequestBestPathPacket packet)
        {
            packet.Path.CopyFrom(path);
            SendPacket(client, packet);
        }
    }

    public void SendRequestPlayerStats(ClientId client, PlayerStats stats)
    {
        if (PacketFactory.NewPacket<CommonRequestPlayerStatsPacket>(Factory, PacketType.RequestPlayerStats) is CommonRequestPlayerStatsPacket packet)
        {
            packet.IsAnswer = true;
            packet.Stats.CopyFrom(stats);
            SendPacket(client, packet);
        }
    }

    public void SendPopUpDialog(ClientId client, FormattedText title, FormattedText text, DialogButtons buttons)
    {
        if (PacketFactory.NewPacket<CommonPopUpDialogPacket>(Factory, PacketType.PopUpDialog) is CommonPopUpDialogPacket packet)
        {
            packet.Title.CopyFrom(title);
            packet.Text.CopyFrom(text);
            packet.Buttons = buttons;
            SendPacket(client, packet);
        }
    }

    public void SendRequestGroupPositions(ClientId client, List<GroupPosition> positions)
    {
        if (PacketFactory.NewPacket<CommonRequestGroupPositionsPacket>(Factory, PacketType.RequestGroupPositions) is CommonRequestGroupPositionsPacket packet)
        {
            packet.Positions.AddRange(positions);
            SendPacket(client, packet);
        }
    }

    public void SendSetMissionLog(ClientId client, MissionLogData log)
    {
        if (PacketFactory.NewPacket<CommonSetMissionLogPacket>(Factory, PacketType.SetMissionLog) is CommonSetMissionLogPacket packet)
        {
            packet.Log.CopyFrom(log);
            SendPacket(client, packet);
        }
    }

    public void SendSetInterfaceState(ClientId client, InterfaceState state)
    {
        if (PacketFactory.NewPacket<CommonSetInterfaceStatePacket>(Factory, PacketType.SetInterfaceState) is CommonSetInterfaceStatePacket packet)
        {
            packet.State = state;
            SendPacket(client, packet);
        }
    }

    public void SendRequestRankLevel(ClientId client, int level)
    {
        if (PacketFactory.NewPacket<CommonRequestRankLevelPacket>(Factory, PacketType.RequestRankLevel) is CommonRequestRankLevelPacket packet)
        {
            packet.Level = level;
            SendPacket(client, packet);
        }
    }

    public void PlayerInitiateTrade(ClientId client, ObjectId target)
    {
        if (PacketFactory.NewPacket<CommonPlayerTradePacket>(Factory, PacketType.PlayerTrade) is CommonPlayerTradePacket packet)
        {
            packet.Event = PlayerTradeEvent.Initiate;
            packet.Target = target.Value;
            SendPacket(client, packet);
        }
    }

    public void PlayerTerminateTrade(ClientId client, TradeResult result)
    {
        if (PacketFactory.NewPacket<CommonPlayerTradePacket>(Factory, PacketType.PlayerTrade) is CommonPlayerTradePacket packet)
        {
            packet.Event = PlayerTradeEvent.Terminate;
            packet.Reason = result;
            SendPacket(client, packet);
        }
    }

    public void PlayerAcceptTrade(ClientId client, ObjectId target, bool accept)
    {
        if (PacketFactory.NewPacket<CommonPlayerTradePacket>(Factory, PacketType.PlayerTrade) is CommonPlayerTradePacket packet)
        {
            packet.Event = PlayerTradeEvent.Accept;
            packet.Target = target.Value;
            packet.Accept = accept;
            SendPacket(client, packet);
        }
    }

    public void PlayerSetTradeMoney(ClientId client, ObjectId target, uint money)
    {
        if (PacketFactory.NewPacket<CommonPlayerTradePacket>(Factory, PacketType.PlayerTrade) is CommonPlayerTradePacket packet)
        {
            packet.Event = PlayerTradeEvent.SetMoney;
            packet.Money = money;
            packet.Target = target.Value;
            SendPacket(client, packet);
        }
    }

    public void PlayerAddTradeEquipment(ClientId client, ObjectId target, EquipmentItem item)
    {
        if (PacketFactory.NewPacket<CommonPlayerTradePacket>(Factory, PacketType.PlayerTrade) is CommonPlayerTradePacket packet)
        {
            packet.Event = PlayerTradeEvent.AddEquipment;
            packet.ArchetypeId = item.GetArchetypeId();
            packet.Count = (uint)item.GetCount();
            packet.Status = item.Status;
            packet.Target = target.Value;
            packet.Id = item.GetId();
            SendPacket(client, packet);
        }
    }

    public void PlayerRemoveTradeEquipment(ClientId client, ObjectId target, EquipmentItem item)
    {
        if (PacketFactory.NewPacket<CommonPlayerTradePacket>(Factory, PacketType.PlayerTrade) is CommonPlayerTradePacket packet)
        {
            packet.Event = PlayerTradeEvent.RemoveEquipment;
            packet.ArchetypeId = item.GetArchetypeId();
            packet.Count = (uint)item.GetCount();
            packet.Target = target.Value;
            packet.Id = item.GetId();
            SendPacket(client, packet);
        }
    }

    public void PlayerRequestTrade(ClientId client, ObjectId target)
    {
        if (PacketFactory.NewPacket<CommonPlayerTradePacket>(Factory, PacketType.PlayerTrade) is CommonPlayerTradePacket packet)
        {
            packet.Event = PlayerTradeEvent.Request;
            packet.Target = target.Value;
            SendPacket(client, packet);
        }
    }

    public void PlayerStopTradeRequest(ClientId client, ObjectId target)
    {
        if (PacketFactory.NewPacket<CommonPlayerTradePacket>(Factory, PacketType.PlayerTrade) is CommonPlayerTradePacket packet)
        {
            packet.Event = PlayerTradeEvent.StopRequest;
            packet.Target = target.Value;
            SendPacket(client, packet);
        }
    }

    public void ConnectResponse(ClientId client)
    {
    }

    public void SendLoginResponse(ClientId client, LoginResponsePacket info)
    {
        if (PacketFactory.NewPacket<ServerLoginResponsePacket>(Factory, PacketType.LoginResponse) is ServerLoginResponsePacket packet)
        {
            packet.Response = info.Result;
            SendPacket(client, packet);
        }
    }

    public void SendCharacterInfo(ClientId client, CharacterListPacket info)
    {
        ServerCharacterInfoPacket? packet = PacketFactory.NewPacket<ServerCharacterInfoPacket>(Factory, PacketType.CharacterInfo);
        if (packet == null)
        {
            return;
        }

        List<ServerCharacterInfoPacket.Character> characters = new();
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

    public void SendCharacterSelectVerified(ClientId client, CharacterSelectVerifiedPacket info)
    {
        if (PacketFactory.NewPacket<ServerCharacterSelectVerifiedPacket>(Factory, PacketType.CharacterSelectVerified) is ServerCharacterSelectVerifiedPacket packet)
        {
            packet.Reputation = info.Vibe;
            packet.Accepted = info.Accepted;
            SendPacket(client, packet);
        }
    }

    public void SendSetStartRoom(ClientId client, BaseId baseId, RoomId room)
    {
        if (PacketFactory.NewPacket<ServerSetStartRoomPacket>(Factory, PacketType.SetStartRoom) is ServerSetStartRoomPacket packet)
        {
            packet.First = baseId.Value;
            packet.Second = room.Value;
            SendPacket(client, packet);
        }
    }

    public void SendDestroyCharacter(ClientId client, RoomId room, uint id)
    {
        if (PacketFactory.NewPacket<ServerGameflowDestroyCharacterPacket>(Factory, PacketType.GameflowDestroyCharacter) is ServerGameflowDestroyCharacterPacket packet)
        {
            packet.First = room.Value;
            packet.Second = id;
            SendPacket(client, packet);
        }
    }

    public void SendUpdateCharacter(ClientId client, CharacterProperties character)
    {
        if (PacketFactory.NewPacket<ServerGameflowUpdateCharacterPacket>(Factory, PacketType.GameflowUpdateCharacter) is ServerGameflowUpdateCharacterPacket packet)
        {
            packet.Character.CopyFrom(character);
            SendPacket(client, packet);
        }
    }

    public void SendCompleteCharacterList(ClientId client, RoomId room)
    {
        if (PacketFactory.NewPacket<ServerGameflowCompleteCharacterListPacket>(Factory, PacketType.GameflowCompleteCharacterList) is ServerGameflowCompleteCharacterListPacket packet)
        {
            packet.Value = room.Value;
            SendPacket(client, packet);
        }
    }

    public void SendScriptBehavior(ClientId client, ScriptBehavior behavior)
    {
        if (PacketFactory.NewPacket<ServerGameflowScriptBehaviorPacket>(Factory, PacketType.GameflowScriptBehavior) is ServerGameflowScriptBehaviorPacket packet)
        {
            packet.Behavior.CopyFrom(behavior);
            SendPacket(client, packet);
        }
    }

    public void SendDestroyScriptBehavior(ClientId client, RoomId room, uint id)
    {
        if (PacketFactory.NewPacket<ServerGameflowDestroyScriptBehaviorPacket>(Factory, PacketType.GameflowDestroyScriptBehavior) is ServerGameflowDestroyScriptBehaviorPacket packet)
        {
            packet.First = room.Value;
            packet.Second = id;
            SendPacket(client, packet);
        }
    }

    public void SendCompleteScriptBehaviorList(ClientId client, RoomId room)
    {
        if (PacketFactory.NewPacket<ServerGameflowCompleteScriptBehaviorListPacket>(Factory, PacketType.GameflowCompleteScriptBehaviorList) is ServerGameflowCompleteScriptBehaviorListPacket packet)
        {
            packet.Value = room.Value;
            SendPacket(client, packet);
        }
    }

    public void SendUpdateAmbientScript(ClientId client, AmbientScriptProperties script)
    {
        if (PacketFactory.NewPacket<ServerGameflowUpdateAmbientScriptPacket>(Factory, PacketType.GameflowUpdateAmbientScript) is ServerGameflowUpdateAmbientScriptPacket packet)
        {
            packet.Script.CopyFrom(script);
            SendPacket(client, packet);
        }
    }

    public void SendDestroyAmbientScript(ClientId client, RoomId room, uint id)
    {
        if (PacketFactory.NewPacket<ServerGameflowDestroyAmbientScriptPacket>(Factory, PacketType.GameflowDestroyAmbientScript) is ServerGameflowDestroyAmbientScriptPacket packet)
        {
            packet.First = room.Value;
            packet.Second = id;
            SendPacket(client, packet);
        }
    }

    public void SendCompleteAmbientScriptList(ClientId client, RoomId room)
    {
        if (PacketFactory.NewPacket<ServerGameflowCompleteAmbientScriptListPacket>(Factory, PacketType.GameflowCompleteAmbientScriptList) is ServerGameflowCompleteAmbientScriptListPacket packet)
        {
            packet.Value = room.Value;
            SendPacket(client, packet);
        }
    }

    public void SendDestroyMissionComputer(ClientId client, BaseId baseId, uint id)
    {
        if (PacketFactory.NewPacket<ServerGameflowDestroyMissionComputerPacket>(Factory, PacketType.GameflowDestroyMissionComputer) is ServerGameflowDestroyMissionComputerPacket packet)
        {
            packet.First = baseId.Value;
            packet.Second = id;
            SendPacket(client, packet);
        }
    }

    public void SendUpdateMissionComputer(ClientId client, MissionVendorProperties mission)
    {
        if (PacketFactory.NewPacket<ServerGameflowUpdateMissionComputerPacket>(Factory, PacketType.GameflowUpdateMissionComputer) is ServerGameflowUpdateMissionComputerPacket packet)
        {
            packet.Mission.CopyFrom(mission);
            SendPacket(client, packet);
        }
    }

    public void SendCompleteMissionComputerList(ClientId client, BaseId baseId)
    {
        if (PacketFactory.NewPacket<ServerGameflowCompleteMissionComputerListPacket>(Factory, PacketType.GameflowCompleteMissionComputerList) is ServerGameflowCompleteMissionComputerListPacket packet)
        {
            packet.Value = baseId.Value;
            SendPacket(client, packet);
        }
    }

    public void SendMissionVendorAcceptance(ClientId client, MissionVendorAcceptance acceptance)
    {
        if (PacketFactory.NewPacket<ServerGameflowMissionVendorAcceptancePacket>(Factory, PacketType.GameflowMissionVendorAcceptance) is ServerGameflowMissionVendorAcceptancePacket packet)
        {
            packet.Acceptance.CopyFrom(acceptance);
            SendPacket(client, packet);
        }
    }

    public void SendMissionVendorWhyEmpty(ClientId client, MissionVendorEmptyReason reason)
    {
        if (PacketFactory.NewPacket<ServerGameflowMissionVendorWhyEmptyPacket>(Factory, PacketType.GameflowMissionVendorWhyEmpty) is ServerGameflowMissionVendorWhyEmptyPacket packet)
        {
            packet.Reason = reason;
            SendPacket(client, packet);
        }
    }

    public void SendDestroyNewsBroadcast(ClientId client, BaseId baseId, uint id)
    {
        if (PacketFactory.NewPacket<ServerGameflowDestroyNewsBroadcastPacket>(Factory, PacketType.GameflowDestroyNewsBroadcast) is ServerGameflowDestroyNewsBroadcastPacket packet)
        {
            packet.First = baseId.Value;
            packet.Second = id;
            SendPacket(client, packet);
        }
    }

    public void SendUpdateNewsBroadcast(ClientId client, NewsBroadcastProperties news)
    {
        if (PacketFactory.NewPacket<ServerGameflowUpdateNewsBroadcastPacket>(Factory, PacketType.GameflowUpdateNewsBroadcast) is ServerGameflowUpdateNewsBroadcastPacket packet)
        {
            packet.News.CopyFrom(news);
            SendPacket(client, packet);
        }
    }

    public void SendCompleteNewsBroadcastList(ClientId client, BaseId baseId)
    {
        if (PacketFactory.NewPacket<ServerGameflowCompleteNewsBroadcastListPacket>(Factory, PacketType.GameflowCompleteNewsBroadcastList) is ServerGameflowCompleteNewsBroadcastListPacket packet)
        {
            packet.Value = baseId.Value;
            SendPacket(client, packet);
        }
    }

    public void SendCreateSolar(ClientId client, SolarCreateInfo info)
    {
        ServerCreateSolarPacket? packet = PacketFactory.NewPacket<ServerCreateSolarPacket>(Factory, PacketType.CreateSolar);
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

    public void SendCreateShip(ClientId client, ShipCreateInfo info)
    {
        ServerCreateShipPacket? packet = PacketFactory.NewPacket<ServerCreateShipPacket>(Factory, PacketType.CreateShip);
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

    public void SendCreateLoot(ClientId client, CreateLootPacket info)
    {
        ServerCreateLootPacket? packet = PacketFactory.NewPacket<ServerCreateLootPacket>(Factory, PacketType.CreateLoot);
        if (packet == null)
        {
            return;
        }

        packet.OwnerId = info.OwnerId;
        packet.Reason = info.Kind;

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

    public void SendCreateMine(ClientId client, CreateMinePacket info)
    {
        if (PacketFactory.NewPacket<ServerCreateMinePacket>(Factory, PacketType.CreateMine) is ServerCreateMinePacket packet)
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

    public void SendCreateGuided(ClientId client, CreateGuidedPacket info)
    {
        if (PacketFactory.NewPacket<ServerCreateGuidedPacket>(Factory, PacketType.CreateGuided) is ServerCreateGuidedPacket packet)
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

    public void SendCreateCounterMeasure(ClientId client, CreateMinePacket info)
    {
        if (PacketFactory.NewPacket<ServerCreateCountermeasurePacket>(Factory, PacketType.CreateCountermeasure) is ServerCreateCountermeasurePacket packet)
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

    public void SendExplodeAsteroidMine(ClientId client, ExplodeAsteroidMinePacket info)
    {
        if (PacketFactory.NewPacket<ServerExplodeAsteroidMinePacket>(Factory, PacketType.ExplodeAsteroidMine) is ServerExplodeAsteroidMinePacket packet)
        {
            packet.Asteroid = info.AsteroidId;
            packet.Position = new PacketVector(info.Position.X, info.Position.Y, info.Position.Z);
            SendPacket(client, packet);
        }
    }

    public void SendDestroyObject(ClientId client, DestroyObjectPacket info)
    {
        if (PacketFactory.NewPacket<ServerDestroyObjectPacket>(Factory, PacketType.DestroyObject) is ServerDestroyObjectPacket packet)
        {
            packet.Object = info.Id;
            packet.DestroyType = info.Type;
            SendPacket(client, packet);
        }
    }

    public void SendActivateObject(ClientId client, ActivateObjectPacket info)
    {
        if (PacketFactory.NewPacket<ServerActivateObjectPacket>(Factory, PacketType.ActivateObject) is ServerActivateObjectPacket packet)
        {
            packet.Id = info.Id;
            packet.DockPointOrShip = info.DockPointOrShip;
            packet.Active = info.Active;
            SendPacket(client, packet);
        }
    }

    public void SendDamageObject(ClientId client, ObjectId objectId, DamageList damage)
    {
        if (PacketFactory.NewPacket<ServerDamageObjectPacket>(Factory, PacketType.DamageObject) is ServerDamageObjectPacket packet)
        {
            packet.Object = objectId;
            packet.SetDamage(damage);
            SendPacket(client, packet);
        }
    }

    public void SendItemTractored(ClientId client, ItemTractoredPacket info)
    {
        if (PacketFactory.NewPacket<ServerItemTractoredPacket>(Factory, PacketType.ItemTractored) is ServerItemTractoredPacket packet)
        {
            packet.Loot = info.Loot;
            packet.Ship = info.Ship;
            packet.Tractor = info.Tractor;
            packet.Count = info.Count;
            SendPacket(client, packet);
        }
    }

    public void SendUseItem(ClientId client, UseItemPacket info)
    {
        if (PacketFactory.NewPacket<ServerUseItemPacket>(Factory, PacketType.UseItem) is ServerUseItemPacket packet)
        {
            packet.Ship = info.Ship;
            packet.Id = info.Id;
            packet.Count = info.Count;
            SendPacket(client, packet);
        }
    }

    public void SendSetHullStatus(ClientId client, float status)
    {
        if (PacketFactory.NewPacket<ServerSetHullStatusPacket>(Factory, PacketType.SetHullStatus) is ServerSetHullStatusPacket packet)
        {
            packet.Value = status;
            SendPacket(client, packet);
        }
    }

    public void SendSetCollisionGroups(ClientId client, List<CollisionGroupState> groups)
    {
        if (PacketFactory.NewPacket<ServerSetCollisionGroupsPacket>(Factory, PacketType.SetCollisionGroups) is ServerSetCollisionGroupsPacket packet)
        {
            packet.Groups.AddRange(groups);
            SendPacket(client, packet);
        }
    }

    public void SendBurnFuse(ClientId client, BurnFusePacket info)
    {
        if (PacketFactory.NewPacket<ServerBurnFusePacket>(Factory, PacketType.BurnFuse) is ServerBurnFusePacket packet)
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

    public void SendFormationUpdate(ClientId client, ObjectId ship, ref Vector offset)
    {
        if (PacketFactory.NewPacket<ServerFormationUpdatePacket>(Factory, PacketType.FormationUpdate) is ServerFormationUpdatePacket packet)
        {
            packet.Ship = ship;
            packet.Offset = new PacketVector(offset.X, offset.Y, offset.Z);
            SendPacket(client, packet);
        }
    }

    public void SendSetDirective(ClientId client, in SetDirectivePacket info)
    {
        if (PacketFactory.NewPacket<ServerSetDirectivePacket>(Factory, PacketType.SetDirective) is ServerSetDirectivePacket packet)
        {
            packet.Directive = info;
            SendPacket(client, packet);
        }
    }

    public void SendMarkObject(ClientId client, ObjectId objectId, bool marked)
    {
        if (PacketFactory.NewPacket<ServerMarkObjectPacket>(Factory, PacketType.MarkObject) is ServerMarkObjectPacket packet)
        {
            packet.Object = objectId;
            packet.Marked = marked;
            SendPacket(client, packet);
        }
    }

    public void SendRemoteObjectCargoUpdate(ClientId client, ObjectId shipId, EquipmentItemVector cargo)
    {
        if (PacketFactory.NewPacket<ServerRemoteObjectCargoUpdatePacket>(Factory, PacketType.RemoteObjectCargoUpdate) is ServerRemoteObjectCargoUpdatePacket packet)
        {
            packet.Ship = shipId;
            AddEquipment(packet.Equipment, cargo, false);
            SendPacket(client, packet);
        }
    }

    public void SendObjectCargoUpdate(ClientId client, ObjectId objectId, EquipmentItem item)
    {
        if (PacketFactory.NewPacket<ServerObjectCargoUpdatePacket>(Factory, PacketType.ObjectCargoUpdate) is ServerObjectCargoUpdatePacket packet)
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

    public void SendScanNotify(ClientId client, ObjectId scanner, GoodId good)
    {
        if (PacketFactory.NewPacket<ServerScanNotifyPacket>(Factory, PacketType.ScanNotify) is ServerScanNotifyPacket packet)
        {
            packet.First = scanner.Value;
            packet.Second = good.Value;
            SendPacket(client, packet);
        }
    }

    public void SendSystemSwitchOut(ClientId client, SystemSwitchOutPacket info)
    {
        if (PacketFactory.NewPacket<ServerSystemSwitchOutPacket>(Factory, PacketType.SystemSwitchOut) is ServerSystemSwitchOutPacket packet)
        {
            packet.First = info.Ship.Value;
            packet.Second = info.Gate.Value;
            SendPacket(client, packet);
        }
    }

    public void SendSystemSwitchIn(ClientId client, SystemSwitchInPacket info)
    {
        if (PacketFactory.NewPacket<ServerSystemSwitchInPacket>(Factory, PacketType.SystemSwitchIn) is ServerSystemSwitchInPacket packet)
        {
            packet.Ship = info.Ship;
            packet.GateType = info.GateType;
            packet.Position = new PacketVector(info.Position.X, info.Position.Y, info.Position.Z);
            packet.Orientation = new PacketQuaternion(info.Orientation.W, info.Orientation.X, info.Orientation.Y, info.Orientation.Z);
            SendPacket(client, packet);
        }
    }

    public void SendLand(ClientId client, LandPacket info)
    {
        if (PacketFactory.NewPacket<ServerLandPacket>(Factory, PacketType.Land) is ServerLandPacket packet)
        {
            packet.First = info.Ship.Value;
            packet.Third = info.Base.Value;
            packet.Second = info.DockObject.Value;
            SendPacket(client, packet);
        }
    }

    public void SendLaunch(ClientId client, LaunchPacket info)
    {
        if (PacketFactory.NewPacket<ServerLaunchPacket>(Factory, PacketType.Launch) is ServerLaunchPacket packet)
        {
            packet.Ship = info.Ship;
            packet.DockObject = info.DockObject;
            packet.DockIndex = info.DockIndex;
            packet.Position = new PacketVector(info.Position.X, info.Position.Y, info.Position.Z);
            packet.Orientation = new PacketQuaternion(info.Orientation.W, info.Orientation.X, info.Orientation.Y, info.Orientation.Z);
            SendPacket(client, packet);
        }
    }

    public void SendRequestCreateShipResponse(ClientId client, bool response, ObjectId ship)
    {
        if (PacketFactory.NewPacket<ServerRequestCreateShipResponsePacket>(Factory, PacketType.RequestCreateShipResponse) is ServerRequestCreateShipResponsePacket packet)
        {
            packet.Ship = ship;
            packet.Response = response;
            SendPacket(client, packet);
        }
    }

    public void SendSetShipArchetype(ClientId client, ArchetypeId archetypeId)
    {
        if (PacketFactory.NewPacket<ServerSetShipArchetypePacket>(Factory, PacketType.SetShipArchetype) is ServerSetShipArchetypePacket packet)
        {
            packet.Value = archetypeId.Value;
            SendPacket(client, packet);
        }
    }

    public void SendSetEquipment(ClientId client, EquipmentItemVector equipment)
    {
        if (PacketFactory.NewPacket<ServerSetEquipmentPacket>(Factory, PacketType.SetEquipment) is ServerSetEquipmentPacket packet)
        {
            AddEquipment(packet.Equipment, equipment, true);
            SendPacket(client, packet);
        }
    }

    public void SendAddItem(ClientId client, bool combined, EquipmentItem item)
    {
        if (PacketFactory.NewPacket<ServerSetAddItemPacket>(Factory, PacketType.SetAddItem) is ServerSetAddItemPacket packet)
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

    public void SendRemoveItem(ClientId client, ItemRemoval result, ushort id, uint count)
    {
        if (PacketFactory.NewPacket<ServerSetRemoveItemPacket>(Factory, PacketType.SetRemoveItem) is ServerSetRemoveItemPacket packet)
        {
            packet.Third = (uint)result;
            packet.First = id;
            packet.Second = count;
            SendPacket(client, packet);
        }
    }

    public void SendSetCash(ClientId client, uint cash)
    {
        if (PacketFactory.NewPacket<ServerSetCashPacket>(Factory, PacketType.SetCash) is ServerSetCashPacket packet)
        {
            packet.Value = cash;
            SendPacket(client, packet);
        }
    }

    public void SendSetReputation(ClientId client, SetReputationPacket info)
    {
        if (PacketFactory.NewPacket<ServerSetReputationPacket>(Factory, PacketType.SetReputation) is ServerSetReputationPacket packet)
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

    public void SendRequestSpaceScript(ClientId client, RequestSpaceScriptPacket info)
    {
        if (PacketFactory.NewPacket<ServerRequestSpaceScriptPacket>(Factory, PacketType.RequestSpaceScript) is ServerRequestSpaceScriptPacket packet)
        {
            packet.Object = info.Object;
            packet.Offset = info.Position;
            if (info.Kind == SpaceScriptKind.AtObject)
            {
                packet.WithoutOffset = true;
            }
            else if (info.Kind == SpaceScriptKind.Offset)
            {
                packet.WithoutOffset = false;
            }
            packet.SetScript(info.Script);
            SendPacket(client, packet);
        }
    }

    public void SendComm(ClientId client, ObjectId sender, ObjectId receiver, uint voice, Costume costume, StringId name, global::System.ReadOnlySpan<uint> lines, int lineCount, StringId type, float radioSilence, bool hasCostume)
    {
        if (PacketFactory.NewPacket<ServerSendCommPacket>(Factory, PacketType.SendComm) is ServerSendCommPacket packet)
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

    public void SendNeuralNetMessage(ClientId client, uint message)
    {
        if (PacketFactory.NewPacket<ServerSendNeuroNetMessagePacket>(Factory, PacketType.SendNeuroNetMessage) is ServerSendNeuroNetMessagePacket packet)
        {
            packet.Value = message;
            SendPacket(client, packet);
        }
    }

    public void SendSetMissionMessage(ClientId client, SetMissionMessagePacket info)
    {
        if (PacketFactory.NewPacket<ServerSetMissionMessagePacket>(Factory, PacketType.SetMissionMessage) is ServerSetMissionMessagePacket packet)
        {
            packet.Text.CopyFrom(info.Text);
            packet.Kind = info.Type;
            SendPacket(client, packet);
        }
    }

    public void SendSetMissionObjectives(ClientId client, SetMissionObjectivesPacket info)
    {
        ServerSetMissionObjectivesPacket? packet = PacketFactory.NewPacket<ServerSetMissionObjectivesPacket>(Factory, PacketType.SetMissionObjectives);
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

            objective.State = info.Objectives[objectiveIndex].State;
            objective.Text.CopyFrom(info.Objectives[objectiveIndex].Text);
            packet.Objectives.Add(objective);
        }

        SendPacket(client, packet);
    }

    public void SendSetMissionObjectiveState(ClientId client, SetMissionObjectiveStatePacket info)
    {
        if (PacketFactory.NewPacket<ServerSetMissionObjectiveStatePacket>(Factory, PacketType.SetMissionObjectiveState) is ServerSetMissionObjectiveStatePacket packet)
        {
            packet.Mission = info.MissionId;
            packet.Index = info.Objective;
            packet.State = info.State;
            SendPacket(client, packet);
        }
    }

    public void SendMissionSaveA(ClientId client, StringId saveStringId)
    {
        if (PacketFactory.NewPacket<ServerMissionSaveAPacket>(Factory, PacketType.MissionSaveA) is ServerMissionSaveAPacket packet)
        {
            packet.Value = (uint)saveStringId;
            SendPacket(client, packet);
        }
    }

    public void SendLoadHint(ClientId client, Costume costume)
    {
        if (PacketFactory.NewPacket<ServerLoadHintPacket>(Factory, PacketType.LoadHint) is ServerLoadHintPacket packet)
        {
            packet.Costume = costume;
            SendPacket(client, packet);
        }
    }

    public void SendDockResponse(ClientId client, ObjectId ship, ShipRequest type, DockHostResponse response, int port) =>
        SendRequestReturned(client, ship, type, (sbyte)response, (sbyte)port);

    public void SendFormationResponse(ClientId client, ObjectId ship, FormationRequestResult response) =>
        SendRequestReturned(client, ship, ShipRequest.Formation, (sbyte)response, 0);

    private void SendRequestReturned(ClientId client, ObjectId ship, ShipRequest type, sbyte response, sbyte port)
    {
        if (PacketFactory.NewPacket<ServerRequestReturnedPacket>(Factory, PacketType.RequestReturned) is ServerRequestReturnedPacket packet)
        {
            packet.Ship = ship;
            packet.RequestType = type;
            packet.Response = response;
            packet.Port = port;
            SendPacket(client, packet);
        }
    }

    public void SendSetCamera(ClientId client, SetCameraPacket info)
    {
        if (PacketFactory.NewPacket<ServerSetCameraPacket>(Factory, PacketType.SetCamera) is ServerSetCameraPacket packet)
        {
            packet.Position = new PacketVector(info.Position.X, info.Position.Y, info.Position.Z);
            packet.Orientation = new PacketQuaternion(info.Orientation.W, info.Orientation.X, info.Orientation.Y, info.Orientation.Z);
            SendPacket(client, packet);
        }
    }

    public void SendRevertCamera(ClientId client)
    {
        if (PacketFactory.NewPacket<ServerRevertCameraPacket>(Factory, PacketType.RevertCamera) is ServerRevertCameraPacket packet)
        {
            SendPacket(client, packet);
        }
    }

    public void SendSetMusic(ClientId client, uint spaceMusic, uint dangerMusic, uint battleMusic, uint overrideMusic, bool playOnce, float crossFadeDuration)
    {
        if (PacketFactory.NewPacket<ServerSetMusicPacket>(Factory, PacketType.SetMusic) is ServerSetMusicPacket packet)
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

    public void SendCancelMusic(ClientId client)
    {
        if (PacketFactory.NewPacket<ServerCancelMusicPacket>(Factory, PacketType.CancelMusic) is ServerCancelMusicPacket packet)
        {
            SendPacket(client, packet);
        }
    }

    public void SendPlaySoundEffect(ClientId client, uint sound)
    {
        if (PacketFactory.NewPacket<ServerPlaySoundEffectPacket>(Factory, PacketType.PlaySoundEffect) is ServerPlaySoundEffectPacket packet)
        {
            packet.Value = sound;
            SendPacket(client, packet);
        }
    }

    public void SendPlayerList(ClientId client, string? name, ClientId player, bool quiet)
    {
        if (PacketFactory.NewPacket<ServerPlayerListPacket>(Factory, PacketType.PlayerList) is ServerPlayerListPacket packet)
        {
            packet.Action = PlayerListAction.Joined;
            packet.Quiet = quiet;
            packet.SetName(name, player);
            SendPacket(client, packet);
        }
    }

    public void PlayerIsLeavingServer(ClientId client, ClientId player)
    {
        if (PacketFactory.NewPacket<ServerPlayerListPacket>(Factory, PacketType.PlayerList) is ServerPlayerListPacket packet)
        {
            packet.Action = PlayerListAction.Left;
            packet.SetName(null, player);
            SendPacket(client, packet);
        }
    }

    public void SendShipGroup(ClientId client, ObjectId shipId, uint groupId)
    {
        if (PacketFactory.NewPacket<ServerMiscellaneousObjectUpdatePacket>(Factory, PacketType.MiscellaneousObjectUpdate) is ServerMiscellaneousObjectUpdatePacket packet)
        {
            packet.Ship = shipId;
            packet.Group = groupId;
            SendPacket(client, packet);
        }
    }

    public void SendGroupMission(ClientId client, uint mission, ClientId setBy)
    {
        if (PacketFactory.NewPacket<ServerMiscellaneousObjectUpdatePacket>(Factory, PacketType.MiscellaneousObjectUpdate) is ServerMiscellaneousObjectUpdatePacket packet)
        {
            packet.Mission = (mission, setBy);
            SendPacket(client, packet);
        }
    }

    public void SendMessageOfTheDay(ClientId client, string text)
    {
        if (PacketFactory.NewPacket<ServerMiscellaneousObjectUpdatePacket>(Factory, PacketType.MiscellaneousObjectUpdate) is ServerMiscellaneousObjectUpdatePacket packet)
        {
            packet.MessageOfTheDay = text;
            SendPacket(client, packet);
        }
    }

    public void SendShipAffiliation(ClientId client, ObjectId shipId, ReputationGroupId affiliation)
    {
        if (PacketFactory.NewPacket<ServerMiscellaneousObjectUpdatePacket>(Factory, PacketType.MiscellaneousObjectUpdate) is ServerMiscellaneousObjectUpdatePacket packet)
        {
            packet.Ship = shipId;
            packet.Affiliation = affiliation;
            SendPacket(client, packet);
        }
    }

    public void SendPlayerRank(ClientId client, ClientId player, uint rank)
    {
        if (PacketFactory.NewPacket<ServerMiscellaneousObjectUpdatePacket>(Factory, PacketType.MiscellaneousObjectUpdate) is ServerMiscellaneousObjectUpdatePacket packet)
        {
            packet.Player = player;
            packet.Rank = (ushort)rank;
            SendPacket(client, packet);
        }
    }

    public void SendPlayerGroup(ClientId client, ClientId player, uint groupId)
    {
        if (PacketFactory.NewPacket<ServerMiscellaneousObjectUpdatePacket>(Factory, PacketType.MiscellaneousObjectUpdate) is ServerMiscellaneousObjectUpdatePacket packet)
        {
            packet.Player = player;
            packet.Group = groupId;
            SendPacket(client, packet);
        }
    }

    public void SendPlayerSystem(ClientId client, ClientId player, SystemId system)
    {
        if (PacketFactory.NewPacket<ServerMiscellaneousObjectUpdatePacket>(Factory, PacketType.MiscellaneousObjectUpdate) is ServerMiscellaneousObjectUpdatePacket packet)
        {
            packet.Player = player;
            packet.System = system;
            SendPacket(client, packet);
        }
    }

    public void SendFormationMembers(ClientId client, List<ObjectId> members)
    {
        if (PacketFactory.NewPacket<ServerMiscellaneousObjectUpdatePacket>(Factory, PacketType.MiscellaneousObjectUpdate) is ServerMiscellaneousObjectUpdatePacket packet)
        {
            if (members.Count > 0)
            {
                packet.Formation = new(members);
            }
            SendPacket(client, packet);
        }
    }

    public virtual void DispatchChat(ChatId recipient, ChatId from, uint size, byte[]? rdl)
    {
        if (PacketFactory.NewPacket<CommonChatMessagePacket>(Factory, PacketType.ChatMessage) is CommonChatMessagePacket packet)
        {
            packet.SetMessage(rdl, size);
            packet.To = recipient;
            packet.From = from;
            SendPacket(recipient.Client, packet);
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

    internal static void SetCreateObject(CreateObjectPacket packet, EquippedObjectCreateInfo info)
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

    internal static void AddRelations(List<ReputationRelation> list, ReputationRelation[] relations, uint count)
    {
        for (uint relationIndex = 0; relationIndex < count; relationIndex++)
        {
            list.Add(relations[relationIndex]);
        }
    }

    internal static void GetEquipment(EquipmentItemList list, EquipmentListPacket packet)
    {
        foreach (PacketEquipItem item in packet.Equipment.GetItems())
        {
            list.Equip.Add(new EquipmentItem());
            PacketEquipItem.ToEquipmentItem(list.Equip[^1], item);
        }
    }

    internal static EquipmentItem GetTradeItem(CommonPlayerTradePacket packet, bool withStatus)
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

    public void HandlePacket(ClientId client, Packet packet)
    {
        switch ((PacketDirection)((uint)packet.Type >> Packet.DirectionShift))
        {
        case PacketDirection.Common:
            HandleCommonPacket(packet, client);
            break;

        case PacketDirection.Client:
            HandleClientPacket(packet, client);
            break;
        }
    }

    private void HandlePlayerTrade(CommonPlayerTradePacket packet, ClientId client)
    {
        switch (packet.Event)
        {
        case PlayerTradeEvent.Initiate:
            GameServer.InitiateTrade(client, new ClientId(packet.Target));
            break;

        case PlayerTradeEvent.Terminate:
            GameServer.TerminateTrade(client, packet.Reason);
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
            GameServer.RequestTrade(client, new ClientId(packet.Target));
            break;

        case PlayerTradeEvent.StopRequest:
            GameServer.StopTradeRequest(new ClientId(packet.Target));
            break;
        }
    }

    private void HandleCommonPacket(Packet packet, ClientId client)
    {
        switch (packet.Type)
        {
        case PacketType.TractorObjects:
            {
                CommonTractorObjectsPacket received = (CommonTractorObjectsPacket)packet;
                TractorRequest info = new TractorRequest();

                info.Ship = received.Ship;
                info.Tractor = received.Tractor;
                info.Objects = received.Objects;
                GameServer.TractorObjects(client, info);
            }
            break;

        case PacketType.FireWeapon:
            {
                CommonFireWeaponPacket received = (CommonFireWeaponPacket)packet;
                FireWeaponRequest info = new FireWeaponRequest();

                info.Object = received.Object;
                info.Target = new Vector(received.Target.X, received.Target.Y, received.Target.Z);
                info.HardpointIds = received.HardpointIds;
                GameServer.FireWeapon(client, info);
            }
            break;

        case PacketType.SetWeaponGroup:
            GameServer.SetWeaponGroup(client, ((CommonSetWeaponGroupPacket)packet).Groups);
            break;

        case PacketType.SetVisitedState:
            GameServer.SetVisitedState(client, ((CommonSetVisitedStatePacket)packet).Visits);
            break;

        case PacketType.RequestBestPath:
            GameServer.RequestBestPath(client, ((CommonRequestBestPathPacket)packet).Path);
            break;

        case PacketType.RequestPlayerStats:
            GameServer.RequestPlayerStats(client);
            break;

        case PacketType.PopUpDialog:
            GameServer.PopUpDialog(client, ((CommonPopUpDialogPacket)packet).Button);
            break;

        case PacketType.RequestGroupPositions:
            GameServer.RequestGroupPositions(client);
            break;

        case PacketType.SetMissionLog:
            GameServer.SetMissionLog(client, ((CommonSetMissionLogPacket)packet).Log);
            break;

        case PacketType.SetInterfaceState:
            GameServer.SetInterfaceState(client, ((CommonSetInterfaceStatePacket)packet).State);
            break;

        case PacketType.RequestRankLevel:
            GameServer.RequestRankLevel(client);
            break;

        case PacketType.PlayerTrade:
            HandlePlayerTrade((CommonPlayerTradePacket)packet, client);
            break;

        case PacketType.SetTarget:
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

        case PacketType.ChatMessage:
            {
                CommonChatMessagePacket received = (CommonChatMessagePacket)packet;
                GameChatServer.SubmitChat(new ChatId(client), received.MessageSize, received.Message, received.To, null);
            }
            break;

        case PacketType.ActivateEquipment:
            {
                CommonActivateEquipmentPacket received = (CommonActivateEquipmentPacket)packet;
                ActivateEquipmentRequest info = new ActivateEquipmentRequest();

                info.Ship = received.Ship;
                info.Activate = received.Activate;
                info.Id = received.Id;
                GameServer.ActivateEquipment(client, info);
            }
            break;

        case PacketType.ActivateCruise:
            {
                CommonActivateCruisePacket received = (CommonActivateCruisePacket)packet;
                ActivateCruiseRequest info = new ActivateCruiseRequest();

                info.Ship = received.Ship;
                info.Activate = received.Activate;
                info.Disrupted = received.Disrupted;
                GameServer.ActivateCruise(client, info);
            }
            break;

        case PacketType.ActivateThrusters:
            {
                CommonActivateThrustersPacket received = (CommonActivateThrustersPacket)packet;
                ActivateThrustersRequest info = new ActivateThrustersRequest();

                info.Ship = received.Ship;
                info.Activate = received.Activate;
                GameServer.ActivateThrusters(client, info);
            }
            break;

        case PacketType.GoTradelane:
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

        case PacketType.StopTradelane:
            {
                CommonStopTradelanePacket received = (CommonStopTradelanePacket)packet;
                GameServer.StopTradelane(client, received.Ship, received.FirstRing, received.SecondRing);
            }
            break;

        case PacketType.JettisonCargo:
            {
                CommonJettisonCargoPacket received = (CommonJettisonCargoPacket)packet;
                JettisonCargoRequest info = new JettisonCargoRequest();

                info.Ship = received.Ship;
                info.Slot = received.Slot;
                info.Count = received.Count;
                GameServer.JettisonCargo(client, info);
            }
            break;

        case PacketType.UpdateObject:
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

    private void HandleClientPacket(Packet packet, ClientId client)
    {
        switch (packet.Type)
        {
        case PacketType.CommComplete:
            {
                ClientCommCompletePacket received = (ClientCommCompletePacket)packet;
                GameServer.CommComplete(received.Sender, received.Receiver, received.Line, received.Result);
            }
            break;

        case PacketType.Dock:
            GameServer.Dock(new BaseId(((ClientDockPacket)packet).Value), client);
            break;

        case PacketType.MineAsteroid:
            {
                ClientMineAsteroidPacket received = (ClientMineAsteroidPacket)packet;
                GameServer.MineAsteroid(received.SystemId, new Vector(received.Position.X, received.Position.Y, received.Position.Z), received.CrateId, received.LootId, received.Count);
            }
            break;

        case PacketType.SetManeuver:
            {
                ClientSetManeuverPacket received = (ClientSetManeuverPacket)packet;
                SetManeuverRequest info = default;

                info.Target = new ObjectId(received.First);
                info.Ship = new ObjectId(received.Second);
                info.Maneuver = (BehaviorType)received.Third;
                GameServer.SetManeuver(client, info);
            }
            break;

        case PacketType.RequestShipArchetype:
            GameServer.RequestShipArchetype(new ArchetypeId(((ClientRequestShipArchetypePacket)packet).Value), client);
            break;

        case PacketType.RequestEquipment:
            {
                EquipmentItemList equipment = new EquipmentItemList();

                GetEquipment(equipment, (ClientRequestEquipmentPacket)packet);
                GameServer.RequestEquipment(equipment, client);
            }
            break;

        case PacketType.RequestAddItem:
            {
                ClientRequestAddItemPacket received = (ClientRequestAddItemPacket)packet;
                GameServer.RequestAddItem(received.ArchetypeId, received.Hardpoint, received.Count, received.Status, received.Mounted, client);
            }
            break;

        case PacketType.RequestRemoveItem:
            {
                ClientRequestRemoveItemPacket received = (ClientRequestRemoveItemPacket)packet;
                GameServer.RequestRemoveItem((ushort)received.First, (int)received.Second, client);
            }
            break;

        case PacketType.RequestModifyItem:
            {
                ClientRequestModifyItemPacket received = (ClientRequestModifyItemPacket)packet;
                GameServer.RequestModifyItem((ushort)received.SlotId, received.Hardpoint, received.Count, received.Status, received.Mounted, client);
            }
            break;

        case PacketType.RequestSetCash:
            GameServer.RequestSetCash((int)((ClientRequestSetCashPacket)packet).Value, client);
            break;

        case PacketType.SaveGame:
            {
                ClientSaveGamePacket received = (ClientSaveGamePacket)packet;
                GameServer.SaveGame(received.Id, received.Description, client);
            }
            break;

        case PacketType.MissionSaveB:
            GameServer.MissionSaveB(client, (StringId)((ClientMissionSaveBPacket)packet).Value);
            break;

        case PacketType.RequestChangeCash:
            GameServer.RequestChangeCash((int)((ClientRequestChangeCashPacket)packet).Value, client);
            break;

        case PacketType.Login:
            {
                LoginRequest data = ((ClientLoginPacket)packet).Data;
                GameServer.Login(new LoginRequest { Account = FixedField.Text(data.Account, LoginRequest.MaxAccountLength), NewAccount = data.NewAccount }, client);
            }
            break;

        case PacketType.RequestCharacterInfo:
            GameServer.RequestCharacterInfo(client, false);
            break;

        case PacketType.SkipAutosave:
            GameServer.CharacterSkipAutosave(client);
            break;

        case PacketType.SelectCharacter:
            GameServer.CharacterSelect(((ClientSelectCharacterPacket)packet).Id, client);
            break;

        case PacketType.CreateNewCharacter:
            GameServer.CreateNewCharacter(((ClientCreateNewCharacterPacket)packet).Data, client);
            break;

        case PacketType.DestroyCharacter:
            GameServer.DestroyCharacter(((ClientDestroyCharacterPacket)packet).Id, client);
            break;

        case PacketType.EnterBase:
            GameServer.BaseEnter(new BaseId(((ClientEnterBasePacket)packet).Value), client);
            break;

        case PacketType.MunitionCollision:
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

        case PacketType.MissionResponse:
            {
                ClientMissionResponsePacket received = (ClientMissionResponsePacket)packet;
                GameServer.MissionResponse(received.Id, received.Kind, received.Accepted, client);
            }
            break;

        case PacketType.GameflowSelectObject:
            GameServer.SelectGameflowObject(((ClientGameflowSelectObjectPacket)packet).Value, client);
            break;

        case PacketType.BadlandsObjectCollision:
            {
                ClientBadlandsObjectCollisionPacket received = (ClientBadlandsObjectCollisionPacket)packet;
                BadlandsCollisionInfo info = default;

                info.Mine = received.Mine;
                info.Object = received.Object;
                GameServer.BadlandsCollision(info);
            }
            break;

        case PacketType.ObjectCollision:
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

        case PacketType.ExitBase:
            GameServer.BaseExit(new BaseId(((ClientExitBasePacket)packet).Value), client);
            break;

        case PacketType.EnterLocation:
            GameServer.LocationEnter(new RoomId(((ClientEnterLocationPacket)packet).Value), client);
            break;

        case PacketType.ExitLocation:
            GameServer.LocationExit(new RoomId(((ClientExitLocationPacket)packet).Value), client);
            break;

        case PacketType.RequestBaseInfo:
            {
                ClientRequestBaseInfoPacket received = (ClientRequestBaseInfoPacket)packet;
                GameServer.BaseInfoRequest(new BaseId(received.Id), client, received.Enter);
            }
            break;

        case PacketType.RequestLocationInfo:
            {
                ClientRequestLocationInfoPacket received = (ClientRequestLocationInfoPacket)packet;
                GameServer.LocationInfoRequest(new RoomId(received.Id), client, received.Enter);
            }
            break;

        case PacketType.RequestEvent:
            {
                ClientRequestEventPacket received = (ClientRequestEventPacket)packet;
                GameServer.RequestEvent(received.RequestType, received.Ship, received.Target, received.NextRing, received.NoTimeout);
            }
            break;

        case PacketType.RequestCancel:
            {
                ClientRequestCancelPacket received = (ClientRequestCancelPacket)packet;
                GameServer.RequestCancel(received.RequestType, received.Ship, received.Target);
            }
            break;

        case PacketType.RequestUseItem:
            {
                ClientRequestUseItemPacket received = (ClientRequestUseItemPacket)packet;
                UseItemRequest info = default;

                info.Ship = received.Ship;
                info.Id = received.Id;
                info.Count = received.Count;
                GameServer.RequestUseItem(info, client);
            }
            break;

        case PacketType.RequestInvincibility:
            {
                ClientRequestInvincibilityPacket received = (ClientRequestInvincibilityPacket)packet;
                GameServer.RequestInvincibility(received.Ship, received.Enable, received.Reason, client);
            }
            break;

        case PacketType.CargoScan:
            {
                ClientCargoScanPacket received = (ClientCargoScanPacket)packet;
                GameServer.ScanCargo(new ObjectId(received.First), new ObjectId(received.Second));
            }
            break;

        case PacketType.SystemSwitchOutComplete:
            GameServer.SystemSwitchOutComplete(new ObjectId(((ClientSystemSwitchOutCompletePacket)packet).Value), client);
            break;

        case PacketType.RequestLaunch:
            GameServer.PlayerLaunch(new ObjectId(((ClientRequestLaunchPacket)packet).Value), client);
            break;

        case PacketType.RequestCreateShip:
            GameServer.RequestCreateShip(client);
            break;

        case PacketType.RtcDone:
            GameServer.RtcDone(((ClientRtcDonePacket)packet).Value);
            break;

        case PacketType.AbortMission:
            GameServer.AbortMission(client);
            break;

        case PacketType.LaunchComplete:
            {
                ClientLaunchCompletePacket received = (ClientLaunchCompletePacket)packet;
                GameServer.LaunchComplete(new ObjectId(received.First), new ObjectId(received.Second));
            }
            break;

        case PacketType.JumpInComplete:
            {
                ClientJumpInCompletePacket received = (ClientJumpInCompletePacket)packet;
                GameServer.JumpInComplete(new SystemId(received.First), new ObjectId(received.Second));
            }
            break;

        case PacketType.Hail:
            {
                ClientHailPacket received = (ClientHailPacket)packet;
                GameServer.Hail(new ObjectId(received.First), new ObjectId(received.Second), new SystemId(received.Third));
            }
            break;

        case PacketType.RequestCollisionGroups:
            GameServer.RequestCollisionGroups(((ClientRequestCollisionGroupsPacket)packet).Groups, client);
            break;

        case PacketType.RequestHullStatus:
            GameServer.RequestHullStatus(((ClientRequestHullStatusPacket)packet).Value, client);
            break;

        case PacketType.RequestDifficultyScale:
            GameServer.RequestDifficultyScale(((ClientRequestDifficultyScalePacket)packet).Value, client);
            break;
        }
    }
}
