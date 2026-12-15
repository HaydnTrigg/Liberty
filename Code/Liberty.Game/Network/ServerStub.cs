using System;
using System.Diagnostics.CodeAnalysis;
using Liberty.Game.Common;
using Liberty.Game.Server.Space;
using System.Collections.Generic;

namespace Liberty.Game.Network;

public abstract class ServerStub : IServer, IChatServer
{
    public abstract bool Startup(ServerStartupInfo startup);

    public abstract void Shutdown();

    public abstract void Update();

    public abstract void ElapseTime(float seconds);

    public abstract void Connect(string address, string? password);

    public abstract void Disconnect(ClientId client);

    public abstract void OnConnect(ClientId client);

    public ServerStub()
    {
        Factory = null;
    }

    public abstract void PushToServer(Packet packet);

    public PacketFactory? Factory;

    [AllowNull]
    public IClient GameClient { get => field ?? throw new InvalidOperationException("The stub has no game client."); set; }

    [AllowNull]
    public IChatClient GameChatClient { get => field ?? throw new InvalidOperationException("The stub has no chat client."); set; }

    private static ClientId PlayerClientId => ClientId.SinglePlayer;

    public uint GetServerId()
    {
        return 0;
    }

    public string? GetServerSignature()
    {
        return "";
    }

    public void FireWeapon(ClientId client, FireWeaponRequest info)
    {
        if (PacketFactory.NewPacket<CommonFireWeaponPacket>(Factory, PacketType.FireWeapon) is CommonFireWeaponPacket packet)
        {
            packet.Object = info.Object;
            packet.Target = new PacketVector(info.Target.X, info.Target.Y, info.Target.Z);
            packet.HardpointIds.AddRange(info.HardpointIds);
            PushToServer(packet);
        }
    }

    public void ActivateEquipment(ClientId client, ActivateEquipmentRequest info)
    {
        if (PacketFactory.NewPacket<CommonActivateEquipmentPacket>(Factory, PacketType.ActivateEquipment) is CommonActivateEquipmentPacket packet)
        {
            packet.Ship = info.Ship;
            packet.Id = info.Id;
            packet.Activate = info.Activate;
            PushToServer(packet);
        }
    }

    public void ActivateCruise(ClientId client, ActivateCruiseRequest info)
    {
        if (PacketFactory.NewPacket<CommonActivateCruisePacket>(Factory, PacketType.ActivateCruise) is CommonActivateCruisePacket packet)
        {
            packet.Ship = info.Ship;
            packet.Activate = info.Activate;
            packet.Disrupted = info.Disrupted;
            PushToServer(packet);
        }
    }

    public void ActivateThrusters(ClientId client, ActivateThrustersRequest info)
    {
        if (PacketFactory.NewPacket<CommonActivateThrustersPacket>(Factory, PacketType.ActivateThrusters) is CommonActivateThrustersPacket packet)
        {
            packet.Ship = info.Ship;
            packet.Activate = info.Activate;
            PushToServer(packet);
        }
    }

    public void SetTarget(ClientId client, SetTargetRequest info)
    {
        if (PacketFactory.NewPacket<CommonSetTargetPacket>(Factory, PacketType.SetTarget) is CommonSetTargetPacket packet)
        {
            packet.Ship = info.Ship;
            packet.Target = info.Target;
            packet.Slot = info.Slot;
            packet.SubObjectId = info.SubObjectId;
            PushToServer(packet);
        }
    }

    public void TractorObjects(ClientId client, TractorRequest info)
    {
        if (PacketFactory.NewPacket<CommonTractorObjectsPacket>(Factory, PacketType.TractorObjects) is CommonTractorObjectsPacket packet)
        {
            packet.Ship = info.Ship;
            packet.Tractor = info.Tractor;
            packet.Objects.AddRange(info.Objects);
            PushToServer(packet);
        }
    }

    public void GoTradelane(ClientId client, GoTradelaneRequest info)
    {
        if (PacketFactory.NewPacket<CommonGoTradelanePacket>(Factory, PacketType.GoTradelane) is CommonGoTradelanePacket packet)
        {
            packet.Ship = info.Ship;
            packet.FirstRing = info.FirstRing;
            packet.SecondRing = info.SecondRing;
            packet.Instant = info.Instant;
            PushToServer(packet);
        }
    }

    public void StopTradelane(ClientId client, ObjectId ship, ObjectId firstRing, ObjectId secondRing)
    {
        if (PacketFactory.NewPacket<CommonStopTradelanePacket>(Factory, PacketType.StopTradelane) is CommonStopTradelanePacket packet)
        {
            packet.Ship = ship;
            packet.FirstRing = firstRing;
            packet.SecondRing = secondRing;
            PushToServer(packet);
        }
    }

    public void JettisonCargo(ClientId client, JettisonCargoRequest info)
    {
        if (PacketFactory.NewPacket<CommonJettisonCargoPacket>(Factory, PacketType.JettisonCargo) is CommonJettisonCargoPacket packet)
        {
            packet.Ship = info.Ship;
            packet.Slot = info.Slot;
            packet.Count = info.Count;
            PushToServer(packet);
        }
    }

    public void SetManeuver(ClientId client, in SetManeuverRequest info)
    {
        if (PacketFactory.NewPacket<ClientSetManeuverPacket>(Factory, PacketType.SetManeuver) is ClientSetManeuverPacket packet)
        {
            packet.First = info.Target.Value;
            packet.Second = info.Ship.Value;
            packet.Third = (uint)info.Maneuver;
            PushToServer(packet);
        }
    }

    public void UpdateObject(ObjectUpdateInfo info, ClientId client)
    {
        if (PacketFactory.NewPacket<CommonUpdateObjectPacket>(Factory, PacketType.UpdateObject) is CommonUpdateObjectPacket packet)
        {
            packet.Data.State = info.State;
            packet.Data.ObjectId = info.ObjectId;
            packet.Data.Position = new PacketVector(info.Position.X, info.Position.Y, info.Position.Z);
            packet.Data.Orientation = new PacketQuaternion(info.Direction.W, info.Direction.X, info.Direction.Y, info.Direction.Z);
            packet.Data.Timestamp = (float)info.Timestamp;
            packet.Data.Throttle = info.Throttle;
            PushToServer(packet);
        }
    }

    public void MunitionCollision(MunitionCollisionInfo info, ClientId client)
    {
        if (PacketFactory.NewPacket<ClientMunitionCollisionPacket>(Factory, PacketType.MunitionCollision) is ClientMunitionCollisionPacket packet)
        {
            packet.Munition = info.Munition;
            packet.Attacker = info.Attacker;
            packet.Target = info.Target;
            packet.SubObject = info.TargetSubObject;
            PushToServer(packet);
        }
    }

    public void BadlandsCollision(in BadlandsCollisionInfo info)
    {
        if (PacketFactory.NewPacket<ClientBadlandsObjectCollisionPacket>(Factory, PacketType.BadlandsObjectCollision) is ClientBadlandsObjectCollisionPacket packet)
        {
            packet.Mine = info.Mine;
            packet.Object = info.Object;
            PushToServer(packet);
        }
    }

    public void ObjectCollision(in ObjectCollisionInfo info)
    {
        if (PacketFactory.NewPacket<ClientObjectCollisionPacket>(Factory, PacketType.ObjectCollision) is ClientObjectCollisionPacket packet)
        {
            packet.Attacker = info.Attacker;
            packet.Target = info.Target;
            packet.SubObject = info.TargetSubObject;
            packet.Damage = info.Damage;
            PushToServer(packet);
        }
    }

    public void RequestUseItem(in UseItemRequest info, ClientId client)
    {
        if (PacketFactory.NewPacket<ClientRequestUseItemPacket>(Factory, PacketType.RequestUseItem) is ClientRequestUseItemPacket packet)
        {
            packet.Ship = info.Ship;
            packet.Id = info.Id;
            packet.Count = info.Count;
            PushToServer(packet);
        }
    }

    public void RequestInvincibility(ObjectId ship, bool enable, InvincibilityReason reason, ClientId client)
    {
        if (PacketFactory.NewPacket<ClientRequestInvincibilityPacket>(Factory, PacketType.RequestInvincibility) is ClientRequestInvincibilityPacket packet)
        {
            packet.Ship = ship;
            packet.Reason = reason;
            packet.Enable = enable;
            PushToServer(packet);
        }
    }

    public void ScanCargo(ObjectId scanner, ObjectId target)
    {
        if (PacketFactory.NewPacket<ClientCargoScanPacket>(Factory, PacketType.CargoScan) is ClientCargoScanPacket packet)
        {
            packet.First = scanner.Value;
            packet.Second = target.Value;
            PushToServer(packet);
        }
    }

    public void MineAsteroid(SystemId systemId, in Vector position, ArchetypeId crateId, ArchetypeId lootId, uint count)
    {
        if (PacketFactory.NewPacket<ClientMineAsteroidPacket>(Factory, PacketType.MineAsteroid) is ClientMineAsteroidPacket packet)
        {
            packet.SystemId = systemId;
            packet.Position = new PacketVector(position.X, position.Y, position.Z);
            packet.CrateId = crateId;
            packet.LootId = lootId;
            packet.Count = count;
            PushToServer(packet);
        }
    }

    public void RequestHullStatus(float status, ClientId client)
    {
        if (PacketFactory.NewPacket<ClientRequestHullStatusPacket>(Factory, PacketType.RequestHullStatus) is ClientRequestHullStatusPacket packet)
        {
            packet.Value = status;
            PushToServer(packet);
        }
    }

    public void RequestCollisionGroups(List<CollisionGroupState> groups, ClientId client)
    {
        if (PacketFactory.NewPacket<ClientRequestCollisionGroupsPacket>(Factory, PacketType.RequestCollisionGroups) is ClientRequestCollisionGroupsPacket packet)
        {
            packet.Groups.AddRange(groups);
            PushToServer(packet);
        }
    }

    public void RequestDifficultyScale(float scale, ClientId client)
    {
        if (PacketFactory.NewPacket<ClientRequestDifficultyScalePacket>(Factory, PacketType.RequestDifficultyScale) is ClientRequestDifficultyScalePacket packet)
        {
            packet.Value = scale;
            PushToServer(packet);
        }
    }

    public void Login(LoginRequest info, ClientId client)
    {
        if (PacketFactory.NewPacket<ClientLoginPacket>(Factory, PacketType.Login) is ClientLoginPacket packet)
        {
            packet.Data.Account = info.Account;
            packet.Data.NewAccount = info.NewAccount;
            PushToServer(packet);
        }
    }

    public void RequestCharacterInfo(ClientId client, bool noCharacters)
    {
        if (PacketFactory.NewPacket<ClientRequestCharacterInfoPacket>(Factory, PacketType.RequestCharacterInfo) is ClientRequestCharacterInfoPacket packet)
        {
            PushToServer(packet);
        }
    }

    public void CharacterSelect(in CharacterId id, ClientId client)
    {
        if (PacketFactory.NewPacket<ClientSelectCharacterPacket>(Factory, PacketType.SelectCharacter) is ClientSelectCharacterPacket packet)
        {
            packet.Id = id;
            PushToServer(packet);
        }
    }

    public void CreateNewCharacter(NewCharacterRequest info, ClientId client)
    {
        if (PacketFactory.NewPacket<ClientCreateNewCharacterPacket>(Factory, PacketType.CreateNewCharacter) is ClientCreateNewCharacterPacket packet)
        {
            packet.Data.Nickname = info.Nickname;
            packet.Data.Base = info.Base;
            packet.Data.Package = info.Package;
            packet.Data.Pilot = info.Pilot;
            packet.Data.Name = FixedField.Text(info.Name, NewCharacterRequest.MaxNameLength);
            PushToServer(packet);
        }
    }

    public void DestroyCharacter(in CharacterId id, ClientId client)
    {
        if (PacketFactory.NewPacket<ClientDestroyCharacterPacket>(Factory, PacketType.DestroyCharacter) is ClientDestroyCharacterPacket packet)
        {
            packet.Id = id;
            PushToServer(packet);
        }
    }

    public void CharacterSkipAutosave(ClientId client)
    {
        if (PacketFactory.NewPacket<ClientSkipAutosavePacket>(Factory, PacketType.SkipAutosave) is ClientSkipAutosavePacket packet)
        {
            PushToServer(packet);
        }
    }

    public void SaveGame(in CharacterId id, string? description, ClientId client)
    {
        if (PacketFactory.NewPacket<ClientSaveGamePacket>(Factory, PacketType.SaveGame) is ClientSaveGamePacket packet)
        {
            packet.Id = id;
            if (description != null)
            {
                packet.SetDescription(description);
            }
            PushToServer(packet);
        }
    }

    public void MissionSaveB(ClientId client, StringId saveStringId)
    {
        if (PacketFactory.NewPacket<ClientMissionSaveBPacket>(Factory, PacketType.MissionSaveB) is ClientMissionSaveBPacket packet)
        {
            packet.Value = (uint)saveStringId;
            PushToServer(packet);
        }
    }

    public void RequestShipArchetype(ArchetypeId archetypeId, ClientId client)
    {
        if (PacketFactory.NewPacket<ClientRequestShipArchetypePacket>(Factory, PacketType.RequestShipArchetype) is ClientRequestShipArchetypePacket packet)
        {
            packet.Value = archetypeId.Value;
            PushToServer(packet);
        }
    }

    public void RequestEquipment(EquipmentItemList equipment, ClientId client)
    {
        if (PacketFactory.NewPacket<ClientRequestEquipmentPacket>(Factory, PacketType.RequestEquipment) is ClientRequestEquipmentPacket packet)
        {
            GetPacketItems(equipment, packet.Equipment);
            PushToServer(packet);
        }
    }

    public void RequestAddItem(ArchetypeId archetypeId, string? hardpoint, int count, float status, bool mounted, ClientId client)
    {
        if (PacketFactory.NewPacket<ClientRequestAddItemPacket>(Factory, PacketType.RequestAddItem) is ClientRequestAddItemPacket packet)
        {
            packet.ArchetypeId = archetypeId;
            packet.Count = count;
            packet.Status = status;
            packet.Mounted = mounted;
            if (hardpoint != null)
            {
                packet.SetHardpoint(hardpoint);
            }
            PushToServer(packet);
        }
    }

    public void RequestRemoveItem(ushort slotId, int count, ClientId client)
    {
        if (PacketFactory.NewPacket<ClientRequestRemoveItemPacket>(Factory, PacketType.RequestRemoveItem) is ClientRequestRemoveItemPacket packet)
        {
            packet.First = slotId;
            packet.Second = (uint)count;
            PushToServer(packet);
        }
    }

    public void RequestModifyItem(ushort slotId, string? hardpoint, int count, float status, bool mounted, ClientId client)
    {
        if (PacketFactory.NewPacket<ClientRequestModifyItemPacket>(Factory, PacketType.RequestModifyItem) is ClientRequestModifyItemPacket packet)
        {
            packet.SlotId = slotId;
            packet.Count = count;
            packet.Status = status;
            packet.Mounted = mounted;
            if (hardpoint != null)
            {
                packet.SetHardpoint(hardpoint);
            }
            PushToServer(packet);
        }
    }

    public void RequestSetCash(int cash, ClientId client)
    {
        if (PacketFactory.NewPacket<ClientRequestSetCashPacket>(Factory, PacketType.RequestSetCash) is ClientRequestSetCashPacket packet)
        {
            packet.Value = (uint)cash;
            PushToServer(packet);
        }
    }

    public void RequestChangeCash(int delta, ClientId client)
    {
        if (PacketFactory.NewPacket<ClientRequestChangeCashPacket>(Factory, PacketType.RequestChangeCash) is ClientRequestChangeCashPacket packet)
        {
            packet.Value = (uint)delta;
            PushToServer(packet);
        }
    }

    public void BaseEnter(BaseId baseId, ClientId client)
    {
        if (PacketFactory.NewPacket<ClientEnterBasePacket>(Factory, PacketType.EnterBase) is ClientEnterBasePacket packet)
        {
            packet.Value = baseId.Value;
            PushToServer(packet);
        }
    }

    public void BaseExit(BaseId baseId, ClientId client)
    {
        if (PacketFactory.NewPacket<ClientExitBasePacket>(Factory, PacketType.ExitBase) is ClientExitBasePacket packet)
        {
            packet.Value = baseId.Value;
            PushToServer(packet);
        }
    }

    public void LocationEnter(RoomId locationId, ClientId client)
    {
        if (PacketFactory.NewPacket<ClientEnterLocationPacket>(Factory, PacketType.EnterLocation) is ClientEnterLocationPacket packet)
        {
            packet.Value = locationId.Value;
            PushToServer(packet);
        }
    }

    public void LocationExit(RoomId locationId, ClientId client)
    {
        if (PacketFactory.NewPacket<ClientExitLocationPacket>(Factory, PacketType.ExitLocation) is ClientExitLocationPacket packet)
        {
            packet.Value = locationId.Value;
            PushToServer(packet);
        }
    }

    public void BaseInfoRequest(BaseId baseId, ClientId client, bool enter)
    {
        if (PacketFactory.NewPacket<ClientRequestBaseInfoPacket>(Factory, PacketType.RequestBaseInfo) is ClientRequestBaseInfoPacket packet)
        {
            packet.Id = baseId.Value;
            packet.Enter = enter;
            PushToServer(packet);
        }
    }

    public void LocationInfoRequest(RoomId locationId, ClientId client, bool enter)
    {
        if (PacketFactory.NewPacket<ClientRequestLocationInfoPacket>(Factory, PacketType.RequestLocationInfo) is ClientRequestLocationInfoPacket packet)
        {
            packet.Id = locationId.Value;
            packet.Enter = enter;
            PushToServer(packet);
        }
    }

    public void Dock(BaseId baseId, ClientId client)
    {
        if (PacketFactory.NewPacket<ClientDockPacket>(Factory, PacketType.Dock) is ClientDockPacket packet)
        {
            packet.Value = baseId.Value;
            PushToServer(packet);
        }
    }

    public void RequestCreateShip(ClientId client)
    {
        if (PacketFactory.NewPacket<ClientRequestCreateShipPacket>(Factory, PacketType.RequestCreateShip) is ClientRequestCreateShipPacket packet)
        {
            PushToServer(packet);
        }
    }

    public void PlayerLaunch(ObjectId ship, ClientId client)
    {
        if (PacketFactory.NewPacket<ClientRequestLaunchPacket>(Factory, PacketType.RequestLaunch) is ClientRequestLaunchPacket packet)
        {
            packet.Value = ship.Value;
            PushToServer(packet);
        }
    }

    public void LaunchComplete(ObjectId from, ObjectId ship)
    {
        if (PacketFactory.NewPacket<ClientLaunchCompletePacket>(Factory, PacketType.LaunchComplete) is ClientLaunchCompletePacket packet)
        {
            packet.First = from.Value;
            packet.Second = ship.Value;
            PushToServer(packet);
        }
    }

    public void SystemSwitchOutComplete(ObjectId ship, ClientId client)
    {
        if (PacketFactory.NewPacket<ClientSystemSwitchOutCompletePacket>(Factory, PacketType.SystemSwitchOutComplete) is ClientSystemSwitchOutCompletePacket packet)
        {
            packet.Value = ship.Value;
            PushToServer(packet);
        }
    }

    public void JumpInComplete(SystemId systemId, ObjectId ship)
    {
        if (PacketFactory.NewPacket<ClientJumpInCompletePacket>(Factory, PacketType.JumpInComplete) is ClientJumpInCompletePacket packet)
        {
            packet.First = systemId.Value;
            packet.Second = ship.Value;
            PushToServer(packet);
        }
    }

    public void SelectGameflowObject(uint objectId, ClientId client)
    {
        if (PacketFactory.NewPacket<ClientGameflowSelectObjectPacket>(Factory, PacketType.GameflowSelectObject) is ClientGameflowSelectObjectPacket packet)
        {
            packet.Value = objectId;
            PushToServer(packet);
        }
    }

    public void MissionResponse(uint id, OfferResponseType type, bool accepted, ClientId client)
    {
        if (PacketFactory.NewPacket<ClientMissionResponsePacket>(Factory, PacketType.MissionResponse) is ClientMissionResponsePacket packet)
        {
            packet.Id = id;
            packet.Kind = type;
            packet.Accepted = accepted;
            PushToServer(packet);
        }
    }

    public void AbortMission(ClientId client)
    {
        if (PacketFactory.NewPacket<ClientAbortMissionPacket>(Factory, PacketType.AbortMission) is ClientAbortMissionPacket packet)
        {
            PushToServer(packet);
        }
    }

    public void RequestEvent(ShipRequest type, ObjectId ship, ObjectId target, ObjectId nextRing, bool noTimeout)
    {
        if (PacketFactory.NewPacket<ClientRequestEventPacket>(Factory, PacketType.RequestEvent) is ClientRequestEventPacket packet)
        {
            packet.RequestType = type;
            packet.Ship = ship;
            packet.Target = target;
            packet.NextRing = nextRing;
            packet.NoTimeout = noTimeout;
            PushToServer(packet);
        }
    }

    public void RequestCancel(ShipRequest type, ObjectId ship, ObjectId target)
    {
        if (PacketFactory.NewPacket<ClientRequestCancelPacket>(Factory, PacketType.RequestCancel) is ClientRequestCancelPacket packet)
        {
            packet.RequestType = type;
            packet.Ship = ship;
            packet.Target = target;
            PushToServer(packet);
        }
    }

    public void Hail(ObjectId ship, ObjectId target, SystemId system)
    {
        if (PacketFactory.NewPacket<ClientHailPacket>(Factory, PacketType.Hail) is ClientHailPacket packet)
        {
            packet.First = ship.Value;
            packet.Second = target.Value;
            packet.Third = system.Value;
            PushToServer(packet);
        }
    }

    public void CommComplete(ObjectId sender, ObjectId receiver, uint line, CommResult result)
    {
        if (PacketFactory.NewPacket<ClientCommCompletePacket>(Factory, PacketType.CommComplete) is ClientCommCompletePacket packet)
        {
            packet.Sender = sender;
            packet.Receiver = receiver;
            packet.Line = line;
            packet.Result = result;
            PushToServer(packet);
        }
    }

    public void RtcDone(uint rtc)
    {
        if (PacketFactory.NewPacket<ClientRtcDonePacket>(Factory, PacketType.RtcDone) is ClientRtcDonePacket packet)
        {
            packet.Value = rtc;
            PushToServer(packet);
        }
    }

    public void PopUpDialog(ClientId client, DialogButton button)
    {
        if (PacketFactory.NewPacket<CommonPopUpDialogPacket>(Factory, PacketType.PopUpDialog) is CommonPopUpDialogPacket packet)
        {
            packet.Button = button;
            PushToServer(packet);
        }
    }

    public void SetWeaponGroup(ClientId client, string groups)
    {
        if (PacketFactory.NewPacket<CommonSetWeaponGroupPacket>(Factory, PacketType.SetWeaponGroup) is CommonSetWeaponGroupPacket packet)
        {
            packet.Groups = groups;
            PushToServer(packet);
        }
    }

    public void SetVisitedState(ClientId client, global::System.Collections.Generic.List<VisitEntry> visits)
    {
        if (PacketFactory.NewPacket<CommonSetVisitedStatePacket>(Factory, PacketType.SetVisitedState) is CommonSetVisitedStatePacket packet)
        {
            packet.Visits.AddRange(visits);
            PushToServer(packet);
        }
    }

    public void RequestBestPath(ClientId client, BestPath request)
    {
        if (PacketFactory.NewPacket<CommonRequestBestPathPacket>(Factory, PacketType.RequestBestPath) is CommonRequestBestPathPacket packet)
        {
            packet.Path.CopyFrom(request);
            PushToServer(packet);
        }
    }

    public void RequestPlayerStats(ClientId client)
    {
        if (PacketFactory.NewPacket<CommonRequestPlayerStatsPacket>(Factory, PacketType.RequestPlayerStats) is CommonRequestPlayerStatsPacket packet)
        {
            PushToServer(packet);
        }
    }

    public void RequestGroupPositions(ClientId client)
    {
        if (PacketFactory.NewPacket<CommonRequestGroupPositionsPacket>(Factory, PacketType.RequestGroupPositions) is CommonRequestGroupPositionsPacket packet)
        {
            PushToServer(packet);
        }
    }

    public void SetMissionLog(ClientId client, MissionLogData log)
    {
        if (PacketFactory.NewPacket<CommonSetMissionLogPacket>(Factory, PacketType.SetMissionLog) is CommonSetMissionLogPacket packet)
        {
            packet.Log.CopyFrom(log);
            PushToServer(packet);
        }
    }

    public void SetInterfaceState(ClientId client, InterfaceState state)
    {
        if (PacketFactory.NewPacket<CommonSetInterfaceStatePacket>(Factory, PacketType.SetInterfaceState) is CommonSetInterfaceStatePacket packet)
        {
            packet.State = state;
            PushToServer(packet);
        }
    }

    public void RequestRankLevel(ClientId client)
    {
        if (PacketFactory.NewPacket<CommonRequestRankLevelPacket>(Factory, PacketType.RequestRankLevel) is CommonRequestRankLevelPacket packet)
        {
            PushToServer(packet);
        }
    }

    public void InitiateTrade(ClientId client, ClientId target)
    {
        if (PacketFactory.NewPacket<CommonPlayerTradePacket>(Factory, PacketType.PlayerTrade) is CommonPlayerTradePacket packet)
        {
            packet.Event = PlayerTradeEvent.Initiate;
            packet.Target = target.Value;
            PushToServer(packet);
        }
    }

    public void TerminateTrade(ClientId client, TradeResult result)
    {
        if (PacketFactory.NewPacket<CommonPlayerTradePacket>(Factory, PacketType.PlayerTrade) is CommonPlayerTradePacket packet)
        {
            packet.Event = PlayerTradeEvent.Terminate;
            packet.Reason = result;
            PushToServer(packet);
        }
    }

    public void AcceptTrade(ClientId client, bool accept)
    {
        if (PacketFactory.NewPacket<CommonPlayerTradePacket>(Factory, PacketType.PlayerTrade) is CommonPlayerTradePacket packet)
        {
            packet.Event = PlayerTradeEvent.Accept;
            packet.Accept = accept;
            PushToServer(packet);
        }
    }

    public void SetTradeMoney(ClientId client, uint money)
    {
        if (PacketFactory.NewPacket<CommonPlayerTradePacket>(Factory, PacketType.PlayerTrade) is CommonPlayerTradePacket packet)
        {
            packet.Event = PlayerTradeEvent.SetMoney;
            packet.Money = money;
            PushToServer(packet);
        }
    }

    public void AddTradeEquipment(ClientId client, EquipmentItem item)
    {
        if (PacketFactory.NewPacket<CommonPlayerTradePacket>(Factory, PacketType.PlayerTrade) is CommonPlayerTradePacket packet)
        {
            packet.Event = PlayerTradeEvent.AddEquipment;
            packet.ArchetypeId = item.GetArchetypeId();
            packet.Count = (uint)item.GetCount();
            packet.Status = item.Status;
            packet.Id = item.GetId();
            PushToServer(packet);
        }
    }

    public void RemoveTradeEquipment(ClientId client, EquipmentItem item)
    {
        if (PacketFactory.NewPacket<CommonPlayerTradePacket>(Factory, PacketType.PlayerTrade) is CommonPlayerTradePacket packet)
        {
            packet.Event = PlayerTradeEvent.RemoveEquipment;
            packet.ArchetypeId = item.GetArchetypeId();
            packet.Count = (uint)item.GetCount();
            packet.Id = item.GetId();
            PushToServer(packet);
        }
    }

    public void RequestTrade(ClientId client, ClientId target)
    {
        if (PacketFactory.NewPacket<CommonPlayerTradePacket>(Factory, PacketType.PlayerTrade) is CommonPlayerTradePacket packet)
        {
            packet.Event = PlayerTradeEvent.Request;
            packet.Target = target.Value;
            PushToServer(packet);
        }
    }

    public void StopTradeRequest(ClientId client)
    {
        if (PacketFactory.NewPacket<CommonPlayerTradePacket>(Factory, PacketType.PlayerTrade) is CommonPlayerTradePacket packet)
        {
            packet.Event = PlayerTradeEvent.StopRequest;
            packet.Target = client.Value;
            PushToServer(packet);
        }
    }

    public virtual void SubmitChat(ChatId from, uint size, byte[]? rdl, ChatId recipient, SystemId? system)
    {
        if (PacketFactory.NewPacket<CommonChatMessagePacket>(Factory, PacketType.ChatMessage) is CommonChatMessagePacket packet)
        {
            packet.SetMessage(rdl, size);
            packet.To = recipient;
            PushToServer(packet);
        }
    }

    private readonly LoginResponsePacket _loginResponseInfo = new();

    private readonly ShipCreateInfo _shipCreateInfo = new();

    private readonly SolarCreateInfo _solarCreateInfo = new();

    private readonly DestroyObjectPacket _destroyObjectInfo = new();

    private readonly ActivateObjectPacket _activateObjectInfo = new();

    private readonly SystemSwitchOutPacket _switchOutInfo = new();

    private readonly SystemSwitchInPacket _switchInInfo = new();

    public void HandlePacket(Packet packet)
    {
        switch (packet.Type)
        {
            case PacketType.UpdateObject:
                {
                    ref UpdateObjectData data = ref ((CommonUpdateObjectPacket)packet).Data;
                    SimpleObjectUpdateInfo info = new();
                    info.ObjectId = data.ObjectId;
                    info.Direction = new Quaternion(data.Orientation.W, data.Orientation.X, data.Orientation.Y, data.Orientation.Z);
                    info.Position = new Vector(data.Position.X, data.Position.Y, data.Position.Z);
                    info.Timestamp = data.Timestamp;
                    info.Throttle = data.Throttle;
                    info.State = data.State;
                    GameClient.SendUpdateObject(PlayerClientId, info);
                }
                break;

            case PacketType.FireWeapon:
                {
                    CommonFireWeaponPacket received = (CommonFireWeaponPacket)packet;
                    FireWeaponRequest info = new();
                    info.Object = received.Object;
                    info.Target = new Vector(received.Target.X, received.Target.Y, received.Target.Z);
                    info.HardpointIds = received.HardpointIds;
                    GameClient.SendFireWeapon(PlayerClientId, info);
                }
                break;

            case PacketType.SetTarget:
                {
                    CommonSetTargetPacket received = (CommonSetTargetPacket)packet;
                    SetTargetRequest info = new();
                    info.Ship = received.Ship;
                    info.Target = received.Target;
                    info.Slot = received.Slot;
                    info.SubObjectId = received.SubObjectId;
                    GameClient.SendSetTarget(PlayerClientId, info);
                }
                break;

            case PacketType.ChatMessage:
                {
                    CommonChatMessagePacket received = (CommonChatMessagePacket)packet;
                    GameChatClient.DispatchChat(new ChatId(PlayerClientId), received.From, received.MessageSize, received.Message);
                }
                break;

            case PacketType.ActivateEquipment:
                {
                    CommonActivateEquipmentPacket received = (CommonActivateEquipmentPacket)packet;
                    ActivateEquipmentRequest info = new();
                    info.Ship = received.Ship;
                    info.Id = received.Id;
                    info.Activate = received.Activate;
                    GameClient.SendActivateEquipment(PlayerClientId, info);
                }
                break;

            case PacketType.ActivateCruise:
                {
                    CommonActivateCruisePacket received = (CommonActivateCruisePacket)packet;
                    ActivateCruiseRequest info = new();
                    info.Ship = received.Ship;
                    info.Activate = received.Activate;
                    info.Disrupted = received.Disrupted;
                    GameClient.SendActivateCruise(PlayerClientId, info);
                }
                break;

            case PacketType.ActivateThrusters:
                {
                    CommonActivateThrustersPacket received = (CommonActivateThrustersPacket)packet;
                    ActivateThrustersRequest info = new();
                    info.Ship = received.Ship;
                    info.Activate = received.Activate;
                    GameClient.SendActivateThrusters(PlayerClientId, info);
                }
                break;

            case PacketType.GoTradelane:
                {
                    CommonGoTradelanePacket received = (CommonGoTradelanePacket)packet;
                    GoTradelaneRequest info = new();
                    info.Ship = received.Ship;
                    info.FirstRing = received.FirstRing;
                    info.SecondRing = received.SecondRing;
                    info.Instant = received.Instant;
                    GameClient.SendGoTradelane(PlayerClientId, info);
                }
                break;

            case PacketType.StopTradelane:
                {
                    CommonStopTradelanePacket received = (CommonStopTradelanePacket)packet;
                    GameClient.SendStopTradelane(PlayerClientId, received.Ship, received.FirstRing);
                }
                break;

            case PacketType.JettisonCargo:
                {
                    CommonJettisonCargoPacket received = (CommonJettisonCargoPacket)packet;
                    JettisonCargoRequest info = new();
                    info.Ship = received.Ship;
                    info.Slot = received.Slot;
                    info.Count = received.Count;
                    GameClient.SendJettisonCargo(PlayerClientId, info);
                }
                break;

            case PacketType.TractorObjects:
                {
                    CommonTractorObjectsPacket received = (CommonTractorObjectsPacket)packet;
                    TractorRequest info = new();
                    info.Ship = received.Ship;
                    info.Tractor = received.Tractor;
                    info.Objects = received.Objects;
                    GameClient.SendTractorObjects(PlayerClientId, info);
                }
                break;

            case PacketType.PlayerTrade:
                HandlePlayerTrade((CommonPlayerTradePacket)packet);
                break;

            case PacketType.PopUpDialog:
                {
                    CommonPopUpDialogPacket received = (CommonPopUpDialogPacket)packet;
                    GameClient.SendPopUpDialog(PlayerClientId, received.Title, received.Text, received.Buttons);
                }
                break;

            case PacketType.SetWeaponGroup:
                GameClient.SendSetWeaponGroup(PlayerClientId, ((CommonSetWeaponGroupPacket)packet).Groups);
                break;

            case PacketType.SetVisitedState:
                GameClient.SendSetVisitedState(PlayerClientId, ((CommonSetVisitedStatePacket)packet).Visits);
                break;

            case PacketType.RequestBestPath:
                GameClient.SendRequestBestPath(PlayerClientId, ((CommonRequestBestPathPacket)packet).Path);
                break;

            case PacketType.RequestPlayerStats:
                {
                    CommonRequestPlayerStatsPacket received = (CommonRequestPlayerStatsPacket)packet;
                    if (received.IsAnswer)
                    {
                        GameClient.SendRequestPlayerStats(PlayerClientId, received.Stats);
                    }
                }
                break;

            case PacketType.RequestGroupPositions:
                {
                    CommonRequestGroupPositionsPacket received = (CommonRequestGroupPositionsPacket)packet;
                    GameClient.SendRequestGroupPositions(PlayerClientId, received.Positions);
                }
                break;

            case PacketType.SetMissionLog:
                GameClient.SendSetMissionLog(PlayerClientId, ((CommonSetMissionLogPacket)packet).Log);
                break;

            case PacketType.SetInterfaceState:
                GameClient.SendSetInterfaceState(PlayerClientId, ((CommonSetInterfaceStatePacket)packet).State);
                break;

            case PacketType.RequestRankLevel:
                GameClient.SendRequestRankLevel(PlayerClientId, ((CommonRequestRankLevelPacket)packet).Level);
                break;

            case PacketType.ConnectResponse:
                GameClient.ConnectResponse(new ClientId(((ServerConnectResponsePacket)packet).Value));
                break;

            case PacketType.LoginResponse:
                {
                    LoginResponsePacket info = _loginResponseInfo;
                    info.Result = ((ServerLoginResponsePacket)packet).Response;
                    GameClient.SendLoginResponse(PlayerClientId, info);
                }
                break;

            case PacketType.CharacterInfo:
                HandleCharacterInfo((ServerCharacterInfoPacket)packet);
                break;

            case PacketType.CharacterSelectVerified:
                {
                    ServerCharacterSelectVerifiedPacket received = (ServerCharacterSelectVerifiedPacket)packet;
                    CharacterSelectVerifiedPacket info = new();
                    info.Vibe = received.Reputation;
                    info.Accepted = received.Accepted;
                    GameClient.SendCharacterSelectVerified(PlayerClientId, info);
                }
                break;

            case PacketType.GameflowUpdateCharacter:
                GameClient.SendUpdateCharacter(PlayerClientId, ((ServerGameflowUpdateCharacterPacket)packet).Character);
                break;

            case PacketType.GameflowCompleteCharacterList:
                GameClient.SendCompleteCharacterList(PlayerClientId, new RoomId(((ValuePacket)packet).Value));
                break;

            case PacketType.GameflowDestroyCharacter:
                {
                    ValuePairPacket received = (ValuePairPacket)packet;
                    GameClient.SendDestroyCharacter(PlayerClientId, new RoomId(received.First), received.Second);
                }
                break;

            case PacketType.SetStartRoom:
                {
                    ValuePairPacket received = (ValuePairPacket)packet;
                    GameClient.SendSetStartRoom(PlayerClientId, new BaseId(received.First), new RoomId(received.Second));
                }
                break;

            case PacketType.CreateShip:
                {
                    ServerCreateShipPacket received = (ServerCreateShipPacket)packet;
                    ShipCreateInfo info = _shipCreateInfo;
                    GetCreateObject(received, info);
                    info.UsingTradelane = received.UsingTradelane;
                    info.OwnerPlayer = received.OwnerPlayer;
                    info.GroupId = received.GroupId;
                    info.Rank = received.Rank;
                    info.Velocity = new Vector(received.Velocity.X, received.Velocity.Y, received.Velocity.Z);
                    info.Flagged = received.Flagged;
                    if (!GameMode.IsSinglePlayer())
                    {
                        SetReputation(received.Reputation, received.FirstName, received.SecondName, received.Name, received.Affiliation, received.Attitude);
                    }
                    GameClient.SendCreateShip(PlayerClientId, info);
                    info.Clear();
                }
                break;

            case PacketType.CreateSolar:
                {
                    ServerCreateSolarPacket received = (ServerCreateSolarPacket)packet;
                    SolarCreateInfo info = _solarCreateInfo;
                    GetCreateObject(received, info);
                    info.Flagged = received.Flagged;
                    if (!GameMode.IsSinglePlayer())
                    {
                        SetReputation(received.Reputation, received.FirstName, received.SecondName, null, received.Affiliation, received.Attitude);
                    }
                    GameClient.SendCreateSolar(PlayerClientId, info);
                    info.Clear();
                }
                break;

            case PacketType.CreateLoot:
                HandleCreateLoot((ServerCreateLootPacket)packet);
                break;

            case PacketType.CreateMine:
                {
                    ServerCreateMinePacket received = (ServerCreateMinePacket)packet;
                    CreateMinePacket info = new();
                    info.Id = received.Id;
                    info.ArchetypeId = received.ArchetypeId;
                    info.OwnerId = received.OwnerId;
                    info.LauncherId = received.LauncherId;
                    info.Position = new Vector(received.Position.X, received.Position.Y, received.Position.Z);
                    info.Orientation = new Quaternion(received.Orientation.W, received.Orientation.X, received.Orientation.Y, received.Orientation.Z);
                    info.Velocity = new Vector(received.Velocity.X, received.Velocity.Y, received.Velocity.Z);
                    info.AngularVelocity = new Vector(received.AngularVelocity.X, received.AngularVelocity.Y, received.AngularVelocity.Z);
                    GameClient.SendCreateMine(PlayerClientId, info);
                }
                break;

            case PacketType.CreateCountermeasure:
                {
                    ServerCreateCountermeasurePacket received = (ServerCreateCountermeasurePacket)packet;
                    CreateMinePacket info = new();
                    info.ArchetypeId = received.ArchetypeId;
                    info.Id = received.Id;
                    info.OwnerId = received.OwnerId;
                    info.LauncherId = received.LauncherId;
                    info.Position = new Vector(received.Position.X, received.Position.Y, received.Position.Z);
                    info.Orientation = new Quaternion(received.Orientation.W, received.Orientation.X, received.Orientation.Y, received.Orientation.Z);
                    info.Velocity = new Vector(received.Velocity.X, received.Velocity.Y, received.Velocity.Z);
                    info.AngularVelocity = new Vector(received.AngularVelocity.X, received.AngularVelocity.Y, received.AngularVelocity.Z);
                    GameClient.SendCreateCounterMeasure(PlayerClientId, info);
                }
                break;

            case PacketType.CreateGuided:
                {
                    ServerCreateGuidedPacket received = (ServerCreateGuidedPacket)packet;
                    CreateGuidedPacket info = new();
                    info.Id = received.Id;
                    info.Position = new Vector(received.Position.X, received.Position.Y, received.Position.Z);
                    info.Orientation = new Quaternion(received.Orientation.W, received.Orientation.X, received.Orientation.Y, received.Orientation.Z);
                    info.TargetId = received.TargetId;
                    info.TargetSubObject = received.TargetSubObject;
                    info.ArchetypeId = received.ArchetypeId;
                    info.OwnerId = received.OwnerId;
                    info.LauncherId = received.LauncherId;
                    GameClient.SendCreateGuided(PlayerClientId, info);
                }
                break;

            case PacketType.ExplodeAsteroidMine:
                {
                    ServerExplodeAsteroidMinePacket received = (ServerExplodeAsteroidMinePacket)packet;
                    ExplodeAsteroidMinePacket info = new();
                    info.AsteroidId = received.Asteroid;
                    info.Position = new Vector(received.Position.X, received.Position.Y, received.Position.Z);
                    GameClient.SendExplodeAsteroidMine(PlayerClientId, info);
                }
                break;

            case PacketType.DamageObject:
                HandleDamageObject((ServerDamageObjectPacket)packet);
                break;

            case PacketType.DestroyObject:
                {
                    ServerDestroyObjectPacket received = (ServerDestroyObjectPacket)packet;
                    DestroyObjectPacket info = _destroyObjectInfo;
                    info.Id = received.Object;
                    info.Type = received.DestroyType;
                    GameClient.SendDestroyObject(PlayerClientId, info);
                }
                break;

            case PacketType.ActivateObject:
                {
                    ServerActivateObjectPacket received = (ServerActivateObjectPacket)packet;
                    ActivateObjectPacket info = _activateObjectInfo;
                    info.Id = received.Id;
                    info.Active = received.Active;
                    info.DockPointOrShip = received.DockPointOrShip;
                    GameClient.SendActivateObject(PlayerClientId, info);
                }
                break;

            case PacketType.ItemTractored:
                {
                    ServerItemTractoredPacket received = (ServerItemTractoredPacket)packet;
                    ItemTractoredPacket info = new();
                    info.Loot = received.Loot;
                    info.Ship = received.Ship;
                    info.Tractor = received.Tractor;
                    info.Count = received.Count;
                    GameClient.SendItemTractored(PlayerClientId, info);
                }
                break;

            case PacketType.SetHullStatus:
                GameClient.SendSetHullStatus(PlayerClientId, ((FloatPacket)packet).Value);
                break;

            case PacketType.SetCollisionGroups:
                GameClient.SendSetCollisionGroups(PlayerClientId, ((CollisionGroupListPacket)packet).Groups);
                break;

            case PacketType.BurnFuse:
                {
                    ServerBurnFusePacket received = (ServerBurnFusePacket)packet;
                    BurnFusePacket info = new();
                    info.Inflictor = received.Inflictor;
                    info.Object = received.Object;
                    info.FuseId = received.Fuse;
                    info.SubObject = received.SubObject;
                    info.Time = received.FuseTime;
                    info.Lifetime = received.Lifetime;
                    info.Ignite = received.Lit;
                    GameClient.SendBurnFuse(PlayerClientId, info);
                }
                break;

            case PacketType.FormationUpdate:
                {
                    ServerFormationUpdatePacket received = (ServerFormationUpdatePacket)packet;
                    Vector offset = new Vector(received.Offset.X, received.Offset.Y, received.Offset.Z);
                    GameClient.SendFormationUpdate(PlayerClientId, received.Ship, ref offset);
                }
                break;

            case PacketType.SetDirective:
                {
                    SetDirectivePacket info = ((ServerSetDirectivePacket)packet).Directive;
                    GameClient.SendSetDirective(PlayerClientId, info);
                }
                break;

            case PacketType.UseItem:
                {
                    ServerUseItemPacket received = (ServerUseItemPacket)packet;
                    UseItemPacket info = new();
                    info.Ship = received.Ship;
                    info.Id = received.Id;
                    info.Count = received.Count;
                    GameClient.SendUseItem(PlayerClientId, info);
                }
                break;

            case PacketType.MarkObject:
                {
                    ServerMarkObjectPacket received = (ServerMarkObjectPacket)packet;
                    GameClient.SendMarkObject(PlayerClientId, received.Object, received.Marked);
                }
                break;

            case PacketType.MiscellaneousObjectUpdate:
                HandleMiscellaneousObjectUpdate((ServerMiscellaneousObjectUpdatePacket)packet);
                break;

            case PacketType.ObjectCargoUpdate:
                {
                    ServerObjectCargoUpdatePacket received = (ServerObjectCargoUpdatePacket)packet;
                    EquipmentItem item = new();
                    item.SetId(received.Id);
                    item.SetArchetypeId(received.ArchetypeId);
                    item.SetCount(received.Count);
                    item.SetStatus(received.Status);
                    item.MakeInternal();
                    item.SetEquipped(false);
                    item.SetTemporary(received.Temporary);
                    GameClient.SendObjectCargoUpdate(PlayerClientId, received.Object, item);
                }
                break;

            case PacketType.RemoteObjectCargoUpdate:
                {
                    ServerRemoteObjectCargoUpdatePacket received = (ServerRemoteObjectCargoUpdatePacket)packet;
                    EquipmentItemVector cargo = new();
                    GetEquipmentItems(received.Equipment, cargo);
                    GameClient.SendRemoteObjectCargoUpdate(PlayerClientId, received.Ship, cargo);
                }
                break;

            case PacketType.ScanNotify:
                {
                    ValuePairPacket received = (ValuePairPacket)packet;
                    GameClient.SendScanNotify(PlayerClientId, new ObjectId(received.First), new GoodId(received.Second));
                }
                break;

            case PacketType.Launch:
                {
                    ServerLaunchPacket received = (ServerLaunchPacket)packet;
                    LaunchPacket info = new();
                    info.Ship = received.Ship;
                    info.DockObject = received.DockObject;
                    info.DockIndex = received.DockIndex;
                    info.Orientation = new Quaternion(received.Orientation.W, received.Orientation.X, received.Orientation.Y, received.Orientation.Z);
                    info.Position = new Vector(received.Position.X, received.Position.Y, received.Position.Z);
                    GameClient.SendLaunch(PlayerClientId, info);
                }
                break;

            case PacketType.Land:
                {
                    ValueTripletPacket received = (ValueTripletPacket)packet;
                    LandPacket info = new();
                    info.Ship = new ObjectId(received.First);
                    info.DockObject = new ObjectId(received.Second);
                    info.Base = new BaseId(received.Third);
                    GameClient.SendLand(PlayerClientId, info);
                }
                break;

            case PacketType.SystemSwitchOut:
                {
                    ValuePairPacket received = (ValuePairPacket)packet;
                    SystemSwitchOutPacket info = _switchOutInfo;
                    info.Ship = new ObjectId(received.First);
                    info.Gate = new ObjectId(received.Second);
                    GameClient.SendSystemSwitchOut(PlayerClientId, info);
                }
                break;

            case PacketType.SystemSwitchIn:
                {
                    ServerSystemSwitchInPacket received = (ServerSystemSwitchInPacket)packet;
                    SystemSwitchInPacket info = _switchInInfo;
                    info.Ship = received.Ship;
                    info.GateType = received.GateType;
                    info.Position = new Vector(received.Position.X, received.Position.Y, received.Position.Z);
                    info.Orientation = new Quaternion(received.Orientation.W, received.Orientation.X, received.Orientation.Y, received.Orientation.Z);
                    GameClient.SendSystemSwitchIn(PlayerClientId, info);
                }
                break;

            case PacketType.RequestCreateShipResponse:
                {
                    ServerRequestCreateShipResponsePacket received = (ServerRequestCreateShipResponsePacket)packet;
                    GameClient.SendRequestCreateShipResponse(PlayerClientId, received.Response, received.Ship);
                }
                break;

            case PacketType.SetShipArchetype:
                GameClient.SendSetShipArchetype(PlayerClientId, new ArchetypeId(((ValuePacket)packet).Value));
                break;

            case PacketType.SetEquipment:
                {
                    EquipmentItemVector equipment = new();
                    GetEquipmentItems(((EquipmentListPacket)packet).Equipment, equipment);
                    GameClient.SendSetEquipment(PlayerClientId, equipment);
                }
                break;

            case PacketType.SetAddItem:
                {
                    ServerSetAddItemPacket received = (ServerSetAddItemPacket)packet;
                    EquipmentItem item = new();
                    item.SetArchetypeId(received.ArchetypeId);
                    item.SetId((ushort)received.Id);
                    item.SetCount((int)received.Count);
                    item.SetStatus(received.Status);
                    item.SetEquipped(received.Equipped);
                    item.SetTemporary(received.Temporary);
                    if (received.Hardpoint != null)
                    {
                        item.SetHardpoint(received.Hardpoint);
                    }
                    else
                    {
                        item.MakeInternal();
                    }
                    GameClient.SendAddItem(PlayerClientId, received.Combined, item);
                }
                break;

            case PacketType.SetRemoveItem:
                {
                    ValueTripletPacket received = (ValueTripletPacket)packet;
                    GameClient.SendRemoveItem(PlayerClientId, (ItemRemoval)received.Third, (ushort)received.First, received.Second);
                }
                break;

            case PacketType.SetCash:
                GameClient.SendSetCash(PlayerClientId, ((ValuePacket)packet).Value);
                break;

            case PacketType.SetReputation:
                HandleSetReputation((ServerSetReputationPacket)packet);
                break;

            case PacketType.RequestSpaceScript:
                HandleRequestSpaceScript((ServerRequestSpaceScriptPacket)packet);
                break;

            case PacketType.SetMissionObjectiveState:
                {
                    ServerSetMissionObjectiveStatePacket received = (ServerSetMissionObjectiveStatePacket)packet;
                    SetMissionObjectiveStatePacket info = new();
                    info.MissionId = received.Mission;
                    info.Objective = (byte)received.Index;
                    info.State = received.State;
                    GameClient.SendSetMissionObjectiveState(PlayerClientId, info);
                }
                break;

            case PacketType.SetMissionObjectives:
                HandleSetMissionObjectives((ServerSetMissionObjectivesPacket)packet);
                break;

            case PacketType.SetMissionMessage:
                {
                    ServerSetMissionMessagePacket received = (ServerSetMissionMessagePacket)packet;
                    SetMissionMessagePacket info = new();
                    info.Text.CopyFrom(received.Text);
                    info.Type = received.Kind;
                    GameClient.SendSetMissionMessage(PlayerClientId, info);
                }
                break;

            case PacketType.MissionSaveA:
                GameClient.SendMissionSaveA(PlayerClientId, (StringId)((ValuePacket)packet).Value);
                break;

            case PacketType.RequestReturned:
                {
                    ServerRequestReturnedPacket received = (ServerRequestReturnedPacket)packet;
                    if (received.RequestType == ShipRequest.Formation)
                    {
                        GameClient.SendFormationResponse(PlayerClientId, received.Ship, (FormationRequestResult)received.Response);
                    }
                    else
                    {
                        GameClient.SendDockResponse(PlayerClientId, received.Ship, received.RequestType, (DockHostResponse)received.Response, received.Port);
                    }
                }
                break;

            case PacketType.SetCamera:
                {
                    ServerSetCameraPacket received = (ServerSetCameraPacket)packet;
                    SetCameraPacket info = new();
                    info.Position = new Vector(received.Position.X, received.Position.Y, received.Position.Z);
                    info.Orientation = new Quaternion(received.Orientation.W, received.Orientation.X, received.Orientation.Y, received.Orientation.Z);
                    GameClient.SendSetCamera(PlayerClientId, info);
                }
                break;

            case PacketType.RevertCamera:
                GameClient.SendRevertCamera(PlayerClientId);
                break;

            case PacketType.LoadHint:
                GameClient.SendLoadHint(PlayerClientId, ((ServerLoadHintPacket)packet).Costume);
                break;

            case PacketType.SendComm:
                {
                    ServerSendCommPacket received = (ServerSendCommPacket)packet;
                    GameClient.SendComm(PlayerClientId, received.Sender, received.Receiver, received.Voice, received.Costume, received.Name, received.Lines,
                        received.LineCount, received.Kind, received.RadioSilence, false);
                }
                break;

            case PacketType.SendNeuroNetMessage:
                GameClient.SendNeuralNetMessage(PlayerClientId, ((ValuePacket)packet).Value);
                break;

            case PacketType.SetMusic:
                {
                    ServerSetMusicPacket received = (ServerSetMusicPacket)packet;
                    GameClient.SendSetMusic(PlayerClientId, received.SpaceMusic, received.DangerMusic, received.BattleMusic, received.OverrideMusic, received.PlayOnce, received.CrossFadeDuration);
                }
                break;

            case PacketType.CancelMusic:
                GameClient.SendCancelMusic(PlayerClientId);
                break;

            case PacketType.PlaySoundEffect:
                GameClient.SendPlaySoundEffect(PlayerClientId, ((ValuePacket)packet).Value);
                break;

            case PacketType.PlayerList:
                {
                    ServerPlayerListPacket received = (ServerPlayerListPacket)packet;
                    switch (received.Action)
                    {
                        case PlayerListAction.Joined:
                            {
                                GameClient.SendPlayerList(PlayerClientId, received.Name, received.Player, received.Quiet);
                            }
                            break;

                        case PlayerListAction.Left:
                            GameClient.PlayerIsLeavingServer(PlayerClientId, received.Player);
                            break;
                    }
                }
                break;

            case PacketType.GameflowScriptBehavior:
                GameClient.SendScriptBehavior(PlayerClientId, ((ServerGameflowScriptBehaviorPacket)packet).Behavior);
                break;

            case PacketType.GameflowUpdateMissionComputer:
                GameClient.SendUpdateMissionComputer(PlayerClientId, ((ServerGameflowUpdateMissionComputerPacket)packet).Mission);
                break;

            case PacketType.GameflowUpdateNewsBroadcast:
                GameClient.SendUpdateNewsBroadcast(PlayerClientId, ((ServerGameflowUpdateNewsBroadcastPacket)packet).News);
                break;

            case PacketType.GameflowUpdateAmbientScript:
                GameClient.SendUpdateAmbientScript(PlayerClientId, ((ServerGameflowUpdateAmbientScriptPacket)packet).Script);
                break;

            case PacketType.GameflowMissionVendorAcceptance:
                GameClient.SendMissionVendorAcceptance(PlayerClientId, ((ServerGameflowMissionVendorAcceptancePacket)packet).Acceptance);
                break;

            case PacketType.GameflowMissionVendorWhyEmpty:
                GameClient.SendMissionVendorWhyEmpty(PlayerClientId, ((ServerGameflowMissionVendorWhyEmptyPacket)packet).Reason);
                break;

            case PacketType.GameflowCompleteMissionComputerList:
                GameClient.SendCompleteMissionComputerList(PlayerClientId, new BaseId(((ValuePacket)packet).Value));
                break;

            case PacketType.GameflowCompleteNewsBroadcastList:
                GameClient.SendCompleteNewsBroadcastList(PlayerClientId, new BaseId(((ValuePacket)packet).Value));
                break;

            case PacketType.GameflowCompleteScriptBehaviorList:
                GameClient.SendCompleteScriptBehaviorList(PlayerClientId, new RoomId(((ValuePacket)packet).Value));
                break;

            case PacketType.GameflowCompleteAmbientScriptList:
                GameClient.SendCompleteAmbientScriptList(PlayerClientId, new RoomId(((ValuePacket)packet).Value));
                break;

            case PacketType.GameflowDestroyMissionComputer:
                {
                    ValuePairPacket received = (ValuePairPacket)packet;
                    GameClient.SendDestroyMissionComputer(PlayerClientId, new BaseId(received.First), received.Second);
                }
                break;

            case PacketType.GameflowDestroyNewsBroadcast:
                {
                    ValuePairPacket received = (ValuePairPacket)packet;
                    GameClient.SendDestroyNewsBroadcast(PlayerClientId, new BaseId(received.First), received.Second);
                }
                break;

            case PacketType.GameflowDestroyScriptBehavior:
                {
                    ValuePairPacket received = (ValuePairPacket)packet;
                    GameClient.SendDestroyScriptBehavior(PlayerClientId, new RoomId(received.First), received.Second);
                }
                break;

            case PacketType.GameflowDestroyAmbientScript:
                {
                    ValuePairPacket received = (ValuePairPacket)packet;
                    GameClient.SendDestroyAmbientScript(PlayerClientId, new RoomId(received.First), received.Second);
                }
                break;
        }
    }

    internal const uint MaxCostumeAccessories = 8;

    internal static void GetCostume(ref Costume costume, PacketCostume from)
    {
        costume.Head = from.Head;
        costume.Body = from.Body;
        costume.LeftHand = from.LeftHand;
        costume.RightHand = from.RightHand;
        int accessories = (int)(MaxCostumeAccessories < from.AccessoryCount ? MaxCostumeAccessories : from.AccessoryCount);
        costume.SetAccessories(global::System.MemoryExtensions.AsSpan(from.Accessories, 0, accessories));
    }

    internal static void GetEquipmentItems(PacketEquipList list, EquipmentItemVector equipment)
    {
        List<PacketEquipItem> items = list.GetItems();
        foreach (PacketEquipItem item in items)
        {
            EquipmentItem equipmentItem = new();
            PacketEquipItem.ToEquipmentItem(equipmentItem, item);
            equipment.Equip.Add(equipmentItem);
        }
    }

    internal static void GetCreateObject(CreateObjectPacket packet, EquippedObjectCreateInfo info)
    {
        info.Id = packet.Id;
        info.ArchetypeId = packet.ArchetypeId;
        info.Base = packet.Base;
        info.Vibe = packet.Reputation;
        GetCostume(ref info.Costume, packet.Costume);
        info.VoiceId = packet.VoiceId;
        info.HitPoints = packet.HitPoints;
        info.Loadout = packet.Loadout;
        info.Position = new Vector(packet.Position.X, packet.Position.Y, packet.Position.Z);
        info.Orientation = new Quaternion(packet.Orientation.W, packet.Orientation.X, packet.Orientation.Y, packet.Orientation.Z);
        foreach (PacketEquipItem item in packet.Equipment.GetItems())
        {
            EquipmentItem equipmentItem = new();
            PacketEquipItem.ToEquipmentItem(equipmentItem, item);
            info.Equipment.Equip.Add(equipmentItem);
        }
        info.CollisionGroups.Clear();
        info.CollisionGroups.AddRange(packet.Groups);
    }

    internal static void GetPacketItems(EquipmentItemList list, PacketEquipList items)
    {
        foreach (EquipmentItem equipmentItem in list.Equip)
        {
            items.Add(PacketEquipItem.FromEquipmentItem(equipmentItem));
        }
    }

    internal static void SetReputation(int vibe, FormattedText firstName, FormattedText secondName, string? name, ReputationGroupId affiliation, float attitude)
    {
        Reputation.Vibe.EnsureExists(vibe);
        Reputation.Vibe.SetName(vibe, firstName, secondName, name);
        Reputation.Vibe.SetAffiliation(vibe, affiliation, false);
        Reputation.Vibe.SetAttitudeTowardsPlayer(vibe, attitude);
    }

    private void HandleCharacterInfo(ServerCharacterInfoPacket packet)
    {
        CharacterListPacket info = new();
        foreach (ServerCharacterInfoPacket.Character source in packet.Characters)
        {
            CharacterSet.CharacterInfo character = new CharacterSet.CharacterInfo();
            character.Id = source.Id;
            character.IsRestart = source.IsNewGame;
            character.IsAutoSave = source.IsAutoSave;
            character.InUse = source.InUse;
            character.Name = source.Name;
            character.Description = source.Description;
            character.DescriptionIds = source.DescriptionStringId;
            character.FileTimeLow = source.TimeLow;
            character.FileTimeHigh = source.TimeHigh;
            character.ShipArchetype = source.Ship;
            character.Money = source.Money;
            character.HullStatus = source.HullStatus;
            character.System = source.System;
            character.Base = source.Base;
            character.Room = source.Room;
            character.Voice = source.Voice;
            character.Rank = source.Rank;
            if (source.CommCostume != null)
            {
                GetCostume(ref character.CommCostume, source.CommCostume);
            }
            if (source.BaseCostume != null)
            {
                GetCostume(ref character.BaseCostume, source.BaseCostume);
            }

            foreach (PacketEquipItem item in source.Equipment.GetItems())
            {
                EquipmentItem equipmentItem = new();
                equipmentItem.SetArchetypeId(item.ArchetypeId);
                equipmentItem.SetCount(item.Count);
                equipmentItem.SetId(item.SubObjectId);
                equipmentItem.SetEquipped(item.Equipped);
                equipmentItem.SetStatus(item.Status);
                equipmentItem.SetTemporary(item.Temporary);
                equipmentItem.SetHardpoint(item.Hardpoint ?? "");
                character.Equipment.Equip.Add(equipmentItem);
            }
            character.CollisionGroups.Clear();
            character.CollisionGroups.AddRange(source.CollisionGroups);

            info.Characters.Append(character);
        }
        info.FailedSaves = packet.FailedSaves;

        GameClient.SendCharacterInfo(PlayerClientId, info);
    }

    private void HandleDamageObject(ServerDamageObjectPacket packet)
    {
        DamageList damage = new();
        packet.GetDamage(damage);
        GameClient.SendDamageObject(PlayerClientId, packet.Object, damage);
    }

    private void HandlePlayerTrade(CommonPlayerTradePacket packet)
    {
        switch (packet.Event)
        {
            case PlayerTradeEvent.Initiate:
                GameClient.PlayerInitiateTrade(PlayerClientId, new ObjectId(packet.Target));
                break;

            case PlayerTradeEvent.Terminate:
                GameClient.PlayerTerminateTrade(PlayerClientId, packet.Reason);
                break;

            case PlayerTradeEvent.Accept:
                GameClient.PlayerAcceptTrade(PlayerClientId, new ObjectId(packet.Target), packet.Accept);
                break;

            case PlayerTradeEvent.SetMoney:
                GameClient.PlayerSetTradeMoney(PlayerClientId, new ObjectId(packet.Target), packet.Money);
                break;

            case PlayerTradeEvent.AddEquipment:
                {
                    EquipmentItem item = new();
                    item.SetArchetypeId(packet.ArchetypeId);
                    item.SetCount((int)packet.Count);
                    item.SetStatus(packet.Status);
                    item.SetId(packet.Id);
                    GameClient.PlayerAddTradeEquipment(PlayerClientId, new ObjectId(packet.Target), item);
                }
                break;

            case PlayerTradeEvent.RemoveEquipment:
                {
                    EquipmentItem item = new();
                    item.SetArchetypeId(packet.ArchetypeId);
                    item.SetCount((int)packet.Count);
                    item.SetId(packet.Id);
                    GameClient.PlayerRemoveTradeEquipment(PlayerClientId, new ObjectId(packet.Target), item);
                }
                break;

            case PlayerTradeEvent.Request:
                GameClient.PlayerRequestTrade(PlayerClientId, new ObjectId(packet.Target));
                break;

            case PlayerTradeEvent.StopRequest:
                GameClient.PlayerStopTradeRequest(PlayerClientId, new ObjectId(packet.Target));
                break;
        }
    }

    private void HandleCreateLoot(ServerCreateLootPacket packet)
    {
        if (packet.Items.Count == 0)
        {
            return;
        }

        CreateLootItem[] items = Arrays.New<CreateLootItem>(packet.Items.Count);
        int itemIndex = 0;
        foreach (ServerCreateLootPacket.Item item in packet.Items)
        {
            items[itemIndex].Id = item.Id;
            items[itemIndex].ContentsArchetypeId = item.ContentsArchetypeId;
            items[itemIndex].ContentsHitPoints = item.ContentsHitPoints;
            items[itemIndex].Units = item.Units;
            items[itemIndex].ArchetypeId = item.ArchetypeId;
            items[itemIndex].HitPoints = item.HitPoints;
            items[itemIndex].Name = item.Name;
            items[itemIndex].Position = new Vector(item.Position.X, item.Position.Y, item.Position.Z);
            items[itemIndex].Velocity = new Vector(item.Velocity.X, item.Velocity.Y, item.Velocity.Z);
            items[itemIndex].Orientation = new Quaternion(item.Orientation.W, item.Orientation.X, item.Orientation.Y, item.Orientation.Z);
            items[itemIndex].Flagged = item.Flagged;
            items[itemIndex].Temporary = item.Temporary;
            ++itemIndex;
        }

        CreateLootPacket info = new();
        info.OwnerId = packet.OwnerId;
        info.Kind = packet.Reason;
        info.Count = (byte)items.Length;
        info.Items = items;
        GameClient.SendCreateLoot(PlayerClientId, info);
    }

    private void HandleSetReputation(ServerSetReputationPacket packet)
    {
        SetReputationPacket info = new();
        info.Vibe = (int)packet.Reputation;
        info.Attitude = packet.Attitude;
        info.Affiliation = packet.Affiliation;
        info.Rank = 0;
        info.FirstName.CopyFrom(packet.FirstName);
        info.SecondName.CopyFrom(packet.SecondName);
        if (packet.Name != null)
        {
            info.Name = FixedField.Text(packet.Name, SetReputationPacket.MaxNameLength);
        }

        info.RelationCount = (byte)packet.Relations.Count;
        info.Relations = packet.Relations.ToArray();
        GameClient.SendSetReputation(PlayerClientId, info);
    }

    private void HandleSetMissionObjectives(ServerSetMissionObjectivesPacket packet)
    {
        SetMissionObjectivesPacket info = new();
        info.MissionId = packet.Mission;
        info.Title.CopyFrom(packet.Title);
        info.Text.CopyFrom(packet.Text);
        info.MissionType = packet.MissionType;

        MissionObjectiveText[] objectives = Arrays.New<MissionObjectiveText>(packet.Objectives.Count);
        int objectiveIndex = 0;
        foreach (ServerSetMissionObjectivesPacket.Objective objective in packet.Objectives)
        {
            objectives[objectiveIndex].State = objective.State;
            objectives[objectiveIndex].Text.CopyFrom(objective.Text);
            ++objectiveIndex;
        }
        info.ObjectiveCount = (uint)objectives.Length;
        info.Objectives = objectives;
        GameClient.SendSetMissionObjectives(PlayerClientId, info);
    }

    private void HandleRequestSpaceScript(ServerRequestSpaceScriptPacket packet)
    {
        RequestSpaceScriptPacket info = new();
        info.Object = packet.Object;
        info.Position = packet.Offset;
        info.Kind = packet.WithoutOffset ? SpaceScriptKind.AtObject : SpaceScriptKind.Offset;
        if (packet.Script != null)
        {
            info.Script = packet.Script;
        }
        GameClient.SendRequestSpaceScript(PlayerClientId, info);
    }

    private void HandleMiscellaneousObjectUpdate(ServerMiscellaneousObjectUpdatePacket packet)
    {
        ObjectId ship = packet.Ship ?? ObjectId.None;
        ClientId player = packet.Player ?? ClientId.None;
        if (packet.Affiliation is ReputationGroupId affiliation)
        {
            GameClient.SendShipAffiliation(PlayerClientId, ship, affiliation);
        }
        if (packet.Group is uint group)
        {
            if (packet.Player != null)
            {
                GameClient.SendPlayerGroup(PlayerClientId, player, group);
            }
            else
            {
                GameClient.SendShipGroup(PlayerClientId, ship, group);
            }
        }
        if (packet.Mission is (uint mission, ClientId setBy))
        {
            GameClient.SendGroupMission(PlayerClientId, mission, setBy);
        }
        if (packet.MessageOfTheDay != null)
        {
            GameClient.SendMessageOfTheDay(PlayerClientId, packet.MessageOfTheDay);
        }
        if (packet.Rank is ushort rank)
        {
            GameClient.SendPlayerRank(PlayerClientId, player, rank);
        }
        if (packet.System is SystemId system)
        {
            GameClient.SendPlayerSystem(PlayerClientId, player, system);
        }
        if (packet.Formation != null)
        {
            GameClient.SendFormationMembers(PlayerClientId, packet.Formation);
        }
    }
}
