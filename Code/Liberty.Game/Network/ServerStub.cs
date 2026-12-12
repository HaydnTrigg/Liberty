using System.Collections.Generic;

namespace Liberty.Game.Network;

public abstract class ServerStub : IServer, IChatServer
{
    public abstract bool Startup(ServerStartupInfo startup);

    public abstract void Shutdown();

    public abstract void Update();

    public abstract void ElapseTime(float seconds);

    public abstract void Connect(string? address, string? password);

    public abstract void Disconnect(uint client);

    public abstract void OnConnect(uint client);

    public ServerStub()
    {
        Factory = null;
    }

    public abstract void PushToServer(Packet? packet);

    public PacketFactory? Factory;

    public IClient? GameClient;

    public IChatClient? GameChatClient;

    private const uint PlayerClientId = 1;

    public uint GetServerId()
    {
        return 0;
    }

    public string? GetServerSignature()
    {
        return "";
    }

    public void FireWeapon(uint client, FireWeaponRequest info)
    {
        if (PacketFactory.NewPacket<CommonFireWeaponPacket>(Factory, CommonPacketType.FireWeapon) is CommonFireWeaponPacket packet)
        {
            packet.Object = info.Object;
            packet.Target = new PacketVector(info.Target.X, info.Target.Y, info.Target.Z);
            packet.HardpointIds.AddRange(info.HardpointIds);
            PushToServer(packet);
        }
    }

    public void ActivateEquipment(uint client, ActivateEquipmentRequest info)
    {
        if (PacketFactory.NewPacket<CommonActivateEquipmentPacket>(Factory, CommonPacketType.ActivateEquipment) is CommonActivateEquipmentPacket packet)
        {
            packet.Ship = info.Ship;
            packet.Id = info.Id;
            packet.Activate = info.Activate;
            PushToServer(packet);
        }
    }

    public void ActivateCruise(uint client, ActivateCruiseRequest info)
    {
        if (PacketFactory.NewPacket<CommonActivateCruisePacket>(Factory, CommonPacketType.ActivateCruise) is CommonActivateCruisePacket packet)
        {
            packet.Ship = info.Ship;
            packet.Activate = info.Activate;
            packet.Disrupted = info.Disrupted;
            PushToServer(packet);
        }
    }

    public void ActivateThrusters(uint client, ActivateThrustersRequest info)
    {
        if (PacketFactory.NewPacket<CommonActivateThrustersPacket>(Factory, CommonPacketType.ActivateThrusters) is CommonActivateThrustersPacket packet)
        {
            packet.Ship = info.Ship;
            packet.Activate = info.Activate;
            PushToServer(packet);
        }
    }

    public void SetTarget(uint client, SetTargetRequest info)
    {
        if (PacketFactory.NewPacket<CommonSetTargetPacket>(Factory, CommonPacketType.SetTarget) is CommonSetTargetPacket packet)
        {
            packet.Ship = info.Ship;
            packet.Target = info.Target;
            packet.Slot = info.Slot;
            packet.SubObjectId = info.SubObjectId;
            PushToServer(packet);
        }
    }

    public void TractorObjects(uint client, TractorRequest info)
    {
        if (PacketFactory.NewPacket<CommonTractorObjectsPacket>(Factory, CommonPacketType.TractorObjects) is CommonTractorObjectsPacket packet)
        {
            packet.Ship = info.Ship;
            packet.Tractor = info.Tractor;
            packet.Objects.AddRange(info.Objects);
            PushToServer(packet);
        }
    }

    public void GoTradelane(uint client, GoTradelaneRequest info)
    {
        if (PacketFactory.NewPacket<CommonGoTradelanePacket>(Factory, CommonPacketType.GoTradelane) is CommonGoTradelanePacket packet)
        {
            packet.Ship = info.Ship;
            packet.FirstRing = info.FirstRing;
            packet.SecondRing = info.SecondRing;
            packet.Instant = info.Instant;
            PushToServer(packet);
        }
    }

    public void StopTradelane(uint client, uint ship, uint firstRing, uint secondRing)
    {
        if (PacketFactory.NewPacket<CommonStopTradelanePacket>(Factory, CommonPacketType.StopTradelane) is CommonStopTradelanePacket packet)
        {
            packet.Ship = ship;
            packet.FirstRing = firstRing;
            packet.SecondRing = secondRing;
            PushToServer(packet);
        }
    }

    public void JettisonCargo(uint client, JettisonCargoRequest info)
    {
        if (PacketFactory.NewPacket<CommonJettisonCargoPacket>(Factory, CommonPacketType.JettisonCargo) is CommonJettisonCargoPacket packet)
        {
            packet.Ship = info.Ship;
            packet.Slot = info.Slot;
            packet.Count = info.Count;
            PushToServer(packet);
        }
    }

    public void SetManeuver(uint client, in SetManeuverRequest info)
    {
        if (PacketFactory.NewPacket<ClientSetManeuverPacket>(Factory, ClientPacketType.SetManeuver) is ClientSetManeuverPacket packet)
        {
            packet.First = info.Target;
            packet.Second = info.Ship;
            packet.Third = info.Maneuver;
            PushToServer(packet);
        }
    }

    public void UpdateObject(ObjectUpdateInfo info, uint client)
    {
        if (PacketFactory.NewPacket<CommonUpdateObjectPacket>(Factory, CommonPacketType.UpdateObject) is CommonUpdateObjectPacket packet)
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

    public void MunitionCollision(MunitionCollisionInfo info, uint client)
    {
        if (PacketFactory.NewPacket<ClientMunitionCollisionPacket>(Factory, ClientPacketType.MunitionCollision) is ClientMunitionCollisionPacket packet)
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
        if (PacketFactory.NewPacket<ClientBadlandsObjectCollisionPacket>(Factory, ClientPacketType.BadlandsObjectCollision) is ClientBadlandsObjectCollisionPacket packet)
        {
            packet.Mine = info.Mine;
            packet.Object = info.Object;
            PushToServer(packet);
        }
    }

    public void ObjectCollision(in ObjectCollisionInfo info)
    {
        if (PacketFactory.NewPacket<ClientObjectCollisionPacket>(Factory, ClientPacketType.ObjectCollision) is ClientObjectCollisionPacket packet)
        {
            packet.Attacker = info.Attacker;
            packet.Target = info.Target;
            packet.SubObject = info.TargetSubObject;
            packet.Damage = info.Damage;
            PushToServer(packet);
        }
    }

    public void RequestUseItem(in UseItemRequest info, uint client)
    {
        if (PacketFactory.NewPacket<ClientRequestUseItemPacket>(Factory, ClientPacketType.RequestUseItem) is ClientRequestUseItemPacket packet)
        {
            packet.Ship = info.Ship;
            packet.Id = info.Id;
            packet.Count = info.Count;
            PushToServer(packet);
        }
    }

    public void RequestInvincibility(uint ship, bool enable, InvincibilityReason reason, uint client)
    {
        if (PacketFactory.NewPacket<ClientRequestInvincibilityPacket>(Factory, ClientPacketType.RequestInvincibility) is ClientRequestInvincibilityPacket packet)
        {
            packet.Ship = ship;
            packet.Reason = (byte)reason;
            packet.Enable = enable;
            PushToServer(packet);
        }
    }

    public void ScanCargo(uint scanner, uint target)
    {
        if (PacketFactory.NewPacket<ClientCargoScanPacket>(Factory, ClientPacketType.CargoScan) is ClientCargoScanPacket packet)
        {
            packet.First = scanner;
            packet.Second = target;
            PushToServer(packet);
        }
    }

    public void MineAsteroid(uint systemId, in Vector position, uint crateId, uint lootId, uint count)
    {
        if (PacketFactory.NewPacket<ClientMineAsteroidPacket>(Factory, ClientPacketType.MineAsteroid) is ClientMineAsteroidPacket packet)
        {
            packet.SystemId = systemId;
            packet.Position = new PacketVector(position.X, position.Y, position.Z);
            packet.CrateId = crateId;
            packet.LootId = lootId;
            packet.Count = count;
            PushToServer(packet);
        }
    }

    public void RequestHullStatus(float status, uint client)
    {
        if (PacketFactory.NewPacket<ClientRequestHullStatusPacket>(Factory, ClientPacketType.RequestHullStatus) is ClientRequestHullStatusPacket packet)
        {
            packet.Value = status;
            PushToServer(packet);
        }
    }

    public void RequestCollisionGroups(List<CollisionGroupState> groups, uint client)
    {
        if (PacketFactory.NewPacket<ClientRequestCollisionGroupsPacket>(Factory, ClientPacketType.RequestCollisionGroups) is ClientRequestCollisionGroupsPacket packet)
        {
            packet.Groups.AddRange(groups);
            PushToServer(packet);
        }
    }

    public void RequestDifficultyScale(float scale, uint client)
    {
        if (PacketFactory.NewPacket<ClientRequestDifficultyScalePacket>(Factory, ClientPacketType.RequestDifficultyScale) is ClientRequestDifficultyScalePacket packet)
        {
            packet.Value = scale;
            PushToServer(packet);
        }
    }

    public void Login(LoginRequest info, uint client)
    {
        if (PacketFactory.NewPacket<ClientLoginPacket>(Factory, ClientPacketType.Login) is ClientLoginPacket packet)
        {
            packet.Data.Account = info.Account;
            packet.Data.NewAccount = info.NewAccount;
            PushToServer(packet);
        }
    }

    public void RequestCharacterInfo(uint client, bool noCharacters)
    {
        if (PacketFactory.NewPacket<ClientRequestCharacterInfoPacket>(Factory, ClientPacketType.RequestCharacterInfo) is ClientRequestCharacterInfoPacket packet)
        {
            PushToServer(packet);
        }
    }

    public void CharacterSelect(in CharacterId id, uint client)
    {
        if (PacketFactory.NewPacket<ClientSelectCharacterPacket>(Factory, ClientPacketType.SelectCharacter) is ClientSelectCharacterPacket packet)
        {
            packet.Id = id;
            PushToServer(packet);
        }
    }

    public void CreateNewCharacter(NewCharacterRequest info, uint client)
    {
        if (PacketFactory.NewPacket<ClientCreateNewCharacterPacket>(Factory, ClientPacketType.CreateNewCharacter) is ClientCreateNewCharacterPacket packet)
        {
            packet.Data.Nickname = info.Nickname;
            packet.Data.Base = info.Base;
            packet.Data.Package = info.Package;
            packet.Data.Pilot = info.Pilot;
            packet.Data.Name = FixedField.Text(info.Name, NewCharacterRequest.MaxNameLength);
            PushToServer(packet);
        }
    }

    public void DestroyCharacter(in CharacterId id, uint client)
    {
        if (PacketFactory.NewPacket<ClientDestroyCharacterPacket>(Factory, ClientPacketType.DestroyCharacter) is ClientDestroyCharacterPacket packet)
        {
            packet.Id = id;
            PushToServer(packet);
        }
    }

    public void CharacterSkipAutosave(uint client)
    {
        if (PacketFactory.NewPacket<ClientSkipAutosavePacket>(Factory, ClientPacketType.SkipAutosave) is ClientSkipAutosavePacket packet)
        {
            PushToServer(packet);
        }
    }

    public void SaveGame(in CharacterId id, string? description, uint client)
    {
        if (PacketFactory.NewPacket<ClientSaveGamePacket>(Factory, ClientPacketType.SaveGame) is ClientSaveGamePacket packet)
        {
            packet.Id = id;
            if (description != null)
            {
                packet.SetDescription(description);
            }
            PushToServer(packet);
        }
    }

    public void MissionSaveB(uint client, uint saveStringId)
    {
        if (PacketFactory.NewPacket<ClientMissionSaveBPacket>(Factory, ClientPacketType.MissionSaveB) is ClientMissionSaveBPacket packet)
        {
            packet.Value = saveStringId;
            PushToServer(packet);
        }
    }

    public void RequestShipArchetype(uint archetypeId, uint client)
    {
        if (PacketFactory.NewPacket<ClientRequestShipArchetypePacket>(Factory, ClientPacketType.RequestShipArchetype) is ClientRequestShipArchetypePacket packet)
        {
            packet.Value = archetypeId;
            PushToServer(packet);
        }
    }

    public void RequestEquipment(EquipmentItemList equipment, uint client)
    {
        if (PacketFactory.NewPacket<ClientRequestEquipmentPacket>(Factory, ClientPacketType.RequestEquipment) is ClientRequestEquipmentPacket packet)
        {
            GetPacketItems(equipment, packet.Equipment);
            PushToServer(packet);
        }
    }

    public void RequestAddItem(uint goodId, string? hardpoint, int count, float status, bool mounted, uint client)
    {
        if (PacketFactory.NewPacket<ClientRequestAddItemPacket>(Factory, ClientPacketType.RequestAddItem) is ClientRequestAddItemPacket packet)
        {
            packet.GoodId = goodId;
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

    public void RequestRemoveItem(ushort slotId, int count, uint client)
    {
        if (PacketFactory.NewPacket<ClientRequestRemoveItemPacket>(Factory, ClientPacketType.RequestRemoveItem) is ClientRequestRemoveItemPacket packet)
        {
            packet.First = slotId;
            packet.Second = (uint)count;
            PushToServer(packet);
        }
    }

    public void RequestModifyItem(ushort slotId, string? hardpoint, int count, float status, bool mounted, uint client)
    {
        if (PacketFactory.NewPacket<ClientRequestModifyItemPacket>(Factory, ClientPacketType.RequestModifyItem) is ClientRequestModifyItemPacket packet)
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

    public void RequestSetCash(int cash, uint client)
    {
        if (PacketFactory.NewPacket<ClientRequestSetCashPacket>(Factory, ClientPacketType.RequestSetCash) is ClientRequestSetCashPacket packet)
        {
            packet.Value = (uint)cash;
            PushToServer(packet);
        }
    }

    public void RequestChangeCash(int delta, uint client)
    {
        if (PacketFactory.NewPacket<ClientRequestChangeCashPacket>(Factory, ClientPacketType.RequestChangeCash) is ClientRequestChangeCashPacket packet)
        {
            packet.Value = (uint)delta;
            PushToServer(packet);
        }
    }

    public void BaseEnter(uint baseId, uint client)
    {
        if (PacketFactory.NewPacket<ClientEnterBasePacket>(Factory, ClientPacketType.EnterBase) is ClientEnterBasePacket packet)
        {
            packet.Value = baseId;
            PushToServer(packet);
        }
    }

    public void BaseExit(uint baseId, uint client)
    {
        if (PacketFactory.NewPacket<ClientExitBasePacket>(Factory, ClientPacketType.ExitBase) is ClientExitBasePacket packet)
        {
            packet.Value = baseId;
            PushToServer(packet);
        }
    }

    public void LocationEnter(uint locationId, uint client)
    {
        if (PacketFactory.NewPacket<ClientEnterLocationPacket>(Factory, ClientPacketType.EnterLocation) is ClientEnterLocationPacket packet)
        {
            packet.Value = locationId;
            PushToServer(packet);
        }
    }

    public void LocationExit(uint locationId, uint client)
    {
        if (PacketFactory.NewPacket<ClientExitLocationPacket>(Factory, ClientPacketType.ExitLocation) is ClientExitLocationPacket packet)
        {
            packet.Value = locationId;
            PushToServer(packet);
        }
    }

    public void BaseInfoRequest(uint baseId, uint client, bool enter)
    {
        if (PacketFactory.NewPacket<ClientRequestBaseInfoPacket>(Factory, ClientPacketType.RequestBaseInfo) is ClientRequestBaseInfoPacket packet)
        {
            packet.Id = baseId;
            packet.Enter = enter;
            PushToServer(packet);
        }
    }

    public void LocationInfoRequest(uint locationId, uint client, bool enter)
    {
        if (PacketFactory.NewPacket<ClientRequestLocationInfoPacket>(Factory, ClientPacketType.RequestLocationInfo) is ClientRequestLocationInfoPacket packet)
        {
            packet.Id = locationId;
            packet.Enter = enter;
            PushToServer(packet);
        }
    }

    public void Dock(uint baseId, uint client)
    {
        if (PacketFactory.NewPacket<ClientDockPacket>(Factory, ClientPacketType.Dock) is ClientDockPacket packet)
        {
            packet.Value = baseId;
            PushToServer(packet);
        }
    }

    public void RequestCreateShip(uint client)
    {
        if (PacketFactory.NewPacket<ClientRequestCreateShipPacket>(Factory, ClientPacketType.RequestCreateShip) is ClientRequestCreateShipPacket packet)
        {
            PushToServer(packet);
        }
    }

    public void PlayerLaunch(uint ship, uint client)
    {
        if (PacketFactory.NewPacket<ClientRequestLaunchPacket>(Factory, ClientPacketType.RequestLaunch) is ClientRequestLaunchPacket packet)
        {
            packet.Value = ship;
            PushToServer(packet);
        }
    }

    public void LaunchComplete(uint baseId, uint ship)
    {
        if (PacketFactory.NewPacket<ClientLaunchCompletePacket>(Factory, ClientPacketType.LaunchComplete) is ClientLaunchCompletePacket packet)
        {
            packet.First = baseId;
            packet.Second = ship;
            PushToServer(packet);
        }
    }

    public void SystemSwitchOutComplete(uint ship, uint client)
    {
        if (PacketFactory.NewPacket<ClientSystemSwitchOutCompletePacket>(Factory, ClientPacketType.SystemSwitchOutComplete) is ClientSystemSwitchOutCompletePacket packet)
        {
            packet.Value = ship;
            PushToServer(packet);
        }
    }

    public void JumpInComplete(uint systemId, uint ship)
    {
        if (PacketFactory.NewPacket<ClientJumpInCompletePacket>(Factory, ClientPacketType.JumpInComplete) is ClientJumpInCompletePacket packet)
        {
            packet.First = systemId;
            packet.Second = ship;
            PushToServer(packet);
        }
    }

    public void SelectGameflowObject(uint objectId, uint client)
    {
        if (PacketFactory.NewPacket<ClientGameflowSelectObjectPacket>(Factory, ClientPacketType.GameflowSelectObject) is ClientGameflowSelectObjectPacket packet)
        {
            packet.Value = objectId;
            PushToServer(packet);
        }
    }

    public void MissionResponse(uint id, uint type, bool accepted, uint client)
    {
        if (PacketFactory.NewPacket<ClientMissionResponsePacket>(Factory, ClientPacketType.MissionResponse) is ClientMissionResponsePacket packet)
        {
            packet.Id = id;
            packet.Kind = type;
            packet.Accepted = accepted;
            PushToServer(packet);
        }
    }

    public void AbortMission(uint client)
    {
        if (PacketFactory.NewPacket<ClientAbortMissionPacket>(Factory, ClientPacketType.AbortMission) is ClientAbortMissionPacket packet)
        {
            PushToServer(packet);
        }
    }

    public void RequestEvent(int type, uint ship, uint target, uint parameter, bool noTimeout)
    {
        if (PacketFactory.NewPacket<ClientRequestEventPacket>(Factory, ClientPacketType.RequestEvent) is ClientRequestEventPacket packet)
        {
            packet.RequestType = (byte)type;
            packet.Ship = ship;
            packet.Target = target;
            packet.Parameter = parameter;
            packet.NoTimeout = noTimeout;
            PushToServer(packet);
        }
    }

    public void RequestCancel(int type, uint ship, uint target, uint parameter)
    {
        if (PacketFactory.NewPacket<ClientRequestCancelPacket>(Factory, ClientPacketType.RequestCancel) is ClientRequestCancelPacket packet)
        {
            packet.RequestType = (byte)type;
            packet.Ship = ship;
            packet.Target = target;
            packet.Parameter = (sbyte)parameter;
            PushToServer(packet);
        }
    }

    public void Hail(uint ship, uint target, uint system)
    {
        if (PacketFactory.NewPacket<ClientHailPacket>(Factory, ClientPacketType.Hail) is ClientHailPacket packet)
        {
            packet.First = ship;
            packet.Second = target;
            packet.Third = system;
            PushToServer(packet);
        }
    }

    public void CommComplete(uint sender, uint receiver, uint line, CommResult result)
    {
        if (PacketFactory.NewPacket<ClientCommCompletePacket>(Factory, ClientPacketType.CommComplete) is ClientCommCompletePacket packet)
        {
            packet.Sender = sender;
            packet.Receiver = receiver;
            packet.Line = line;
            packet.Result = (uint)result;
            PushToServer(packet);
        }
    }

    public void RtcDone(uint rtc)
    {
        if (PacketFactory.NewPacket<ClientRtcDonePacket>(Factory, ClientPacketType.RtcDone) is ClientRtcDonePacket packet)
        {
            packet.Value = rtc;
            PushToServer(packet);
        }
    }

    public void PopUpDialog(uint client, uint button)
    {
        if (PacketFactory.NewPacket<CommonPopUpDialogPacket>(Factory, CommonPacketType.PopUpDialog) is CommonPopUpDialogPacket packet)
        {
            packet.Button = button;
            PushToServer(packet);
        }
    }

    public void SetWeaponGroup(uint client, string groups)
    {
        if (PacketFactory.NewPacket<CommonSetWeaponGroupPacket>(Factory, CommonPacketType.SetWeaponGroup) is CommonSetWeaponGroupPacket packet)
        {
            packet.Groups = groups;
            PushToServer(packet);
        }
    }

    public void SetVisitedState(uint client, global::System.Collections.Generic.List<VisitEntry> visits)
    {
        if (PacketFactory.NewPacket<CommonSetVisitedStatePacket>(Factory, CommonPacketType.SetVisitedState) is CommonSetVisitedStatePacket packet)
        {
            packet.Visits.AddRange(visits);
            PushToServer(packet);
        }
    }

    public void RequestBestPath(uint client, BestPath request)
    {
        if (PacketFactory.NewPacket<CommonRequestBestPathPacket>(Factory, CommonPacketType.RequestBestPath) is CommonRequestBestPathPacket packet)
        {
            packet.Path.CopyFrom(request);
            PushToServer(packet);
        }
    }

    public void RequestPlayerStats(uint client)
    {
        if (PacketFactory.NewPacket<CommonRequestPlayerStatsPacket>(Factory, CommonPacketType.RequestPlayerStats) is CommonRequestPlayerStatsPacket packet)
        {
            PushToServer(packet);
        }
    }

    public void RequestGroupPositions(uint client)
    {
        if (PacketFactory.NewPacket<CommonRequestGroupPositionsPacket>(Factory, CommonPacketType.RequestGroupPositions) is CommonRequestGroupPositionsPacket packet)
        {
            PushToServer(packet);
        }
    }

    public void SetMissionLog(uint client, MissionLogData log)
    {
        if (PacketFactory.NewPacket<CommonSetMissionLogPacket>(Factory, CommonPacketType.SetMissionLog) is CommonSetMissionLogPacket packet)
        {
            packet.Log.CopyFrom(log);
            PushToServer(packet);
        }
    }

    public void SetInterfaceState(uint client, int state)
    {
        if (PacketFactory.NewPacket<CommonSetInterfaceStatePacket>(Factory, CommonPacketType.SetInterfaceState) is CommonSetInterfaceStatePacket packet)
        {
            packet.State = state;
            PushToServer(packet);
        }
    }

    public void RequestRankLevel(uint client)
    {
        if (PacketFactory.NewPacket<CommonRequestRankLevelPacket>(Factory, CommonPacketType.RequestRankLevel) is CommonRequestRankLevelPacket packet)
        {
            PushToServer(packet);
        }
    }

    public void InitiateTrade(uint client, uint target)
    {
        if (PacketFactory.NewPacket<CommonPlayerTradePacket>(Factory, CommonPacketType.PlayerTrade) is CommonPlayerTradePacket packet)
        {
            packet.Event = PlayerTradeEvent.Initiate;
            packet.Target = target;
            PushToServer(packet);
        }
    }

    public void TerminateTrade(uint client, TradeResult result)
    {
        if (PacketFactory.NewPacket<CommonPlayerTradePacket>(Factory, CommonPacketType.PlayerTrade) is CommonPlayerTradePacket packet)
        {
            packet.Event = PlayerTradeEvent.Terminate;
            packet.Reason = (uint)result;
            PushToServer(packet);
        }
    }

    public void AcceptTrade(uint client, bool accept)
    {
        if (PacketFactory.NewPacket<CommonPlayerTradePacket>(Factory, CommonPacketType.PlayerTrade) is CommonPlayerTradePacket packet)
        {
            packet.Event = PlayerTradeEvent.Accept;
            packet.Accept = accept;
            PushToServer(packet);
        }
    }

    public void SetTradeMoney(uint client, uint money)
    {
        if (PacketFactory.NewPacket<CommonPlayerTradePacket>(Factory, CommonPacketType.PlayerTrade) is CommonPlayerTradePacket packet)
        {
            packet.Event = PlayerTradeEvent.SetMoney;
            packet.Money = money;
            PushToServer(packet);
        }
    }

    public void AddTradeEquipment(uint client, EquipmentItem item)
    {
        if (PacketFactory.NewPacket<CommonPlayerTradePacket>(Factory, CommonPacketType.PlayerTrade) is CommonPlayerTradePacket packet)
        {
            packet.Event = PlayerTradeEvent.AddEquipment;
            packet.ArchetypeId = item.GetArchetypeId();
            packet.Count = (uint)item.GetCount();
            packet.Status = item.Status;
            packet.Id = item.GetId();
            PushToServer(packet);
        }
    }

    public void RemoveTradeEquipment(uint client, EquipmentItem item)
    {
        if (PacketFactory.NewPacket<CommonPlayerTradePacket>(Factory, CommonPacketType.PlayerTrade) is CommonPlayerTradePacket packet)
        {
            packet.Event = PlayerTradeEvent.RemoveEquipment;
            packet.ArchetypeId = item.GetArchetypeId();
            packet.Count = (uint)item.GetCount();
            packet.Id = item.GetId();
            PushToServer(packet);
        }
    }

    public void RequestTrade(uint client, uint target)
    {
        if (PacketFactory.NewPacket<CommonPlayerTradePacket>(Factory, CommonPacketType.PlayerTrade) is CommonPlayerTradePacket packet)
        {
            packet.Event = PlayerTradeEvent.Request;
            packet.Target = target;
            PushToServer(packet);
        }
    }

    public void StopTradeRequest(uint client)
    {
        if (PacketFactory.NewPacket<CommonPlayerTradePacket>(Factory, CommonPacketType.PlayerTrade) is CommonPlayerTradePacket packet)
        {
            packet.Event = PlayerTradeEvent.StopRequest;
            packet.Target = client;
            PushToServer(packet);
        }
    }

    public virtual void SubmitChat(ChatId from, uint size, byte[]? rdl, ChatId recipient, int system)
    {
        if (PacketFactory.NewPacket<CommonChatMessagePacket>(Factory, CommonPacketType.ChatMessage) is CommonChatMessagePacket packet)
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

    public void HandlePacket(Packet? packet)
    {
        switch (packet!.Type)
        {
            case CommonPacketType.UpdateObject:
                {
                    ref UpdateObjectData data = ref ((CommonUpdateObjectPacket)packet).Data;
                    SimpleObjectUpdateInfo info = new();
                    info.ObjectId = data.ObjectId;
                    info.Direction = new Quaternion(data.Orientation.W, data.Orientation.X, data.Orientation.Y, data.Orientation.Z);
                    info.Position = new Vector(data.Position.X, data.Position.Y, data.Position.Z);
                    info.Timestamp = data.Timestamp;
                    info.Throttle = data.Throttle;
                    info.State = data.State;
                    GameClient!.SendUpdateObject(PlayerClientId, info);
                }
                break;

            case CommonPacketType.FireWeapon:
                {
                    CommonFireWeaponPacket received = (CommonFireWeaponPacket)packet;
                    FireWeaponRequest info = new();
                    info.Object = received.Object;
                    info.Target = new Vector(received.Target.X, received.Target.Y, received.Target.Z);
                    info.HardpointIds = received.HardpointIds;
                    GameClient!.SendFireWeapon(PlayerClientId, info);
                }
                break;

            case CommonPacketType.SetTarget:
                {
                    CommonSetTargetPacket received = (CommonSetTargetPacket)packet;
                    SetTargetRequest info = new();
                    info.Ship = received.Ship;
                    info.Target = received.Target;
                    info.Slot = received.Slot;
                    info.SubObjectId = received.SubObjectId;
                    GameClient!.SendSetTarget(PlayerClientId, info);
                }
                break;

            case CommonPacketType.ChatMessage:
                {
                    CommonChatMessagePacket received = (CommonChatMessagePacket)packet;
                    GameChatClient!.DispatchChat(new ChatId(PlayerClientId), received.From, received.MessageSize, received.Message);
                }
                break;

            case CommonPacketType.ActivateEquipment:
                {
                    CommonActivateEquipmentPacket received = (CommonActivateEquipmentPacket)packet;
                    ActivateEquipmentRequest info = new();
                    info.Ship = received.Ship;
                    info.Id = received.Id;
                    info.Activate = received.Activate;
                    GameClient!.SendActivateEquipment(PlayerClientId, info);
                }
                break;

            case CommonPacketType.ActivateCruise:
                {
                    CommonActivateCruisePacket received = (CommonActivateCruisePacket)packet;
                    ActivateCruiseRequest info = new();
                    info.Ship = received.Ship;
                    info.Activate = received.Activate;
                    info.Disrupted = received.Disrupted;
                    GameClient!.SendActivateCruise(PlayerClientId, info);
                }
                break;

            case CommonPacketType.ActivateThrusters:
                {
                    CommonActivateThrustersPacket received = (CommonActivateThrustersPacket)packet;
                    ActivateThrustersRequest info = new();
                    info.Ship = received.Ship;
                    info.Activate = received.Activate;
                    GameClient!.SendActivateThrusters(PlayerClientId, info);
                }
                break;

            case CommonPacketType.GoTradelane:
                {
                    CommonGoTradelanePacket received = (CommonGoTradelanePacket)packet;
                    GoTradelaneRequest info = new();
                    info.Ship = received.Ship;
                    info.FirstRing = received.FirstRing;
                    info.SecondRing = received.SecondRing;
                    info.Instant = received.Instant;
                    GameClient!.SendGoTradelane(PlayerClientId, info);
                }
                break;

            case CommonPacketType.StopTradelane:
                {
                    CommonStopTradelanePacket received = (CommonStopTradelanePacket)packet;
                    GameClient!.SendStopTradelane(PlayerClientId, received.Ship, received.FirstRing);
                }
                break;

            case CommonPacketType.JettisonCargo:
                {
                    CommonJettisonCargoPacket received = (CommonJettisonCargoPacket)packet;
                    JettisonCargoRequest info = new();
                    info.Ship = received.Ship;
                    info.Slot = received.Slot;
                    info.Count = received.Count;
                    GameClient!.SendJettisonCargo(PlayerClientId, info);
                }
                break;

            case CommonPacketType.TractorObjects:
                {
                    CommonTractorObjectsPacket received = (CommonTractorObjectsPacket)packet;
                    TractorRequest info = new();
                    info.Ship = received.Ship;
                    info.Tractor = received.Tractor;
                    info.Objects = received.Objects;
                    GameClient!.SendTractorObjects(PlayerClientId, info);
                }
                break;

            case CommonPacketType.PlayerTrade:
                HandlePlayerTrade((CommonPlayerTradePacket)packet);
                break;

            case CommonPacketType.PopUpDialog:
                {
                    CommonPopUpDialogPacket received = (CommonPopUpDialogPacket)packet;
                    GameClient!.SendPopUpDialog(PlayerClientId, received.Title, received.Text, received.Button);
                }
                break;

            case CommonPacketType.SetWeaponGroup:
                GameClient!.SendSetWeaponGroup(PlayerClientId, ((CommonSetWeaponGroupPacket)packet).Groups);
                break;

            case CommonPacketType.SetVisitedState:
                GameClient!.SendSetVisitedState(PlayerClientId, ((CommonSetVisitedStatePacket)packet).Visits);
                break;

            case CommonPacketType.RequestBestPath:
                GameClient!.SendRequestBestPath(PlayerClientId, ((CommonRequestBestPathPacket)packet).Path);
                break;

            case CommonPacketType.RequestPlayerStats:
                {
                    CommonRequestPlayerStatsPacket received = (CommonRequestPlayerStatsPacket)packet;
                    if (received.IsAnswer)
                    {
                        GameClient!.SendRequestPlayerStats(PlayerClientId, received.Stats);
                    }
                }
                break;

            case CommonPacketType.RequestGroupPositions:
                {
                    CommonRequestGroupPositionsPacket received = (CommonRequestGroupPositionsPacket)packet;
                    GameClient!.SendRequestGroupPositions(PlayerClientId, received.Positions);
                }
                break;

            case CommonPacketType.SetMissionLog:
                GameClient!.SendSetMissionLog(PlayerClientId, ((CommonSetMissionLogPacket)packet).Log);
                break;

            case CommonPacketType.SetInterfaceState:
                GameClient!.SendSetInterfaceState(PlayerClientId, ((CommonSetInterfaceStatePacket)packet).State);
                break;

            case CommonPacketType.RequestRankLevel:
                GameClient!.SendRequestRankLevel(PlayerClientId, ((CommonRequestRankLevelPacket)packet).Level);
                break;

            case ServerPacketType.ConnectResponse:
                GameClient!.ConnectResponse(((ServerConnectResponsePacket)packet).Value);
                break;

            case ServerPacketType.LoginResponse:
                {
                    LoginResponsePacket info = _loginResponseInfo;
                    info.Result = ((ServerLoginResponsePacket)packet).Response;
                    GameClient!.SendLoginResponse(PlayerClientId, info);
                }
                break;

            case ServerPacketType.CharacterInfo:
                HandleCharacterInfo((ServerCharacterInfoPacket)packet);
                break;

            case ServerPacketType.CharacterSelectVerified:
                {
                    ServerCharacterSelectVerifiedPacket received = (ServerCharacterSelectVerifiedPacket)packet;
                    CharacterSelectVerifiedPacket info = new();
                    info.Vibe = received.Reputation;
                    info.Accepted = received.Accepted;
                    GameClient!.SendCharacterSelectVerified(PlayerClientId, info);
                }
                break;

            case ServerPacketType.GameflowUpdateCharacter:
                GameClient!.SendUpdateCharacter(PlayerClientId, ((ServerGameflowUpdateCharacterPacket)packet).Character);
                break;

            case ServerPacketType.GameflowCompleteCharacterList:
                GameClient!.SendCompleteCharacterList(PlayerClientId, ((ValuePacket)packet).Value);
                break;

            case ServerPacketType.GameflowDestroyCharacter:
                {
                    ValuePairPacket received = (ValuePairPacket)packet;
                    GameClient!.SendDestroyCharacter(PlayerClientId, received.First, received.Second);
                }
                break;

            case ServerPacketType.SetStartRoom:
                {
                    ValuePairPacket received = (ValuePairPacket)packet;
                    GameClient!.SendSetStartRoom(PlayerClientId, received.First, received.Second);
                }
                break;

            case ServerPacketType.CreateShip:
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
                    GameClient!.SendCreateShip(PlayerClientId, info);
                    info.Clear();
                }
                break;

            case ServerPacketType.CreateSolar:
                {
                    ServerCreateSolarPacket received = (ServerCreateSolarPacket)packet;
                    SolarCreateInfo info = _solarCreateInfo;
                    GetCreateObject(received, info);
                    info.Flagged = received.Flagged;
                    if (!GameMode.IsSinglePlayer())
                    {
                        SetReputation(received.Reputation, received.FirstName, received.SecondName, null, received.Affiliation, received.Attitude);
                    }
                    GameClient!.SendCreateSolar(PlayerClientId, info);
                    info.Clear();
                }
                break;

            case ServerPacketType.CreateLoot:
                HandleCreateLoot((ServerCreateLootPacket)packet);
                break;

            case ServerPacketType.CreateMine:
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
                    GameClient!.SendCreateMine(PlayerClientId, info);
                }
                break;

            case ServerPacketType.CreateCountermeasure:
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
                    GameClient!.SendCreateCounterMeasure(PlayerClientId, info);
                }
                break;

            case ServerPacketType.CreateGuided:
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
                    GameClient!.SendCreateGuided(PlayerClientId, info);
                }
                break;

            case ServerPacketType.ExplodeAsteroidMine:
                {
                    ServerExplodeAsteroidMinePacket received = (ServerExplodeAsteroidMinePacket)packet;
                    ExplodeAsteroidMinePacket info = new();
                    info.AsteroidId = received.Asteroid;
                    info.Position = new Vector(received.Position.X, received.Position.Y, received.Position.Z);
                    GameClient!.SendExplodeAsteroidMine(PlayerClientId, info);
                }
                break;

            case ServerPacketType.DamageObject:
                HandleDamageObject((ServerDamageObjectPacket)packet);
                break;

            case ServerPacketType.DestroyObject:
                {
                    ServerDestroyObjectPacket received = (ServerDestroyObjectPacket)packet;
                    DestroyObjectPacket info = _destroyObjectInfo;
                    info.Id = received.Object;
                    info.Type = received.DestroyType;
                    GameClient!.SendDestroyObject(PlayerClientId, info);
                }
                break;

            case ServerPacketType.ActivateObject:
                {
                    ServerActivateObjectPacket received = (ServerActivateObjectPacket)packet;
                    ActivateObjectPacket info = _activateObjectInfo;
                    info.Id = received.Id;
                    info.Active = received.Active;
                    info.Index = received.Index;
                    GameClient!.SendActivateObject(PlayerClientId, info);
                }
                break;

            case ServerPacketType.ItemTractored:
                {
                    ServerItemTractoredPacket received = (ServerItemTractoredPacket)packet;
                    ItemTractoredPacket info = new();
                    info.Loot = received.Loot;
                    info.Ship = received.Ship;
                    info.Tractor = received.Tractor;
                    info.Count = received.Count;
                    GameClient!.SendItemTractored(PlayerClientId, info);
                }
                break;

            case ServerPacketType.SetHullStatus:
                GameClient!.SendSetHullStatus(PlayerClientId, ((FloatPacket)packet).Value);
                break;

            case ServerPacketType.SetCollisionGroups:
                GameClient!.SendSetCollisionGroups(PlayerClientId, ((CollisionGroupListPacket)packet).Groups);
                break;

            case ServerPacketType.BurnFuse:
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
                    GameClient!.SendBurnFuse(PlayerClientId, info);
                }
                break;

            case ServerPacketType.FormationUpdate:
                {
                    ServerFormationUpdatePacket received = (ServerFormationUpdatePacket)packet;
                    Vector offset = new Vector(received.Offset.X, received.Offset.Y, received.Offset.Z);
                    GameClient!.SendFormationUpdate(PlayerClientId, received.Ship, ref offset);
                }
                break;

            case ServerPacketType.SetDirective:
                {
                    SetDirectivePacket info = ((ServerSetDirectivePacket)packet).Directive;
                    GameClient!.SendSetDirective(PlayerClientId, info);
                }
                break;

            case ServerPacketType.UseItem:
                {
                    ServerUseItemPacket received = (ServerUseItemPacket)packet;
                    UseItemPacket info = new();
                    info.Ship = received.Ship;
                    info.Id = received.Id;
                    info.Count = received.Count;
                    GameClient!.SendUseItem(PlayerClientId, info);
                }
                break;

            case ServerPacketType.MarkObject:
                {
                    ServerMarkObjectPacket received = (ServerMarkObjectPacket)packet;
                    GameClient!.SendMarkObject(PlayerClientId, received.Object, received.Mark);
                }
                break;

            case ServerPacketType.MiscellaneousObjectUpdate:
                HandleMiscellaneousObjectUpdate((ServerMiscellaneousObjectUpdatePacket)packet);
                break;

            case ServerPacketType.ObjectCargoUpdate:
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
                    GameClient!.SendObjectCargoUpdate(PlayerClientId, received.Object, item);
                }
                break;

            case ServerPacketType.RemoteObjectCargoUpdate:
                {
                    ServerRemoteObjectCargoUpdatePacket received = (ServerRemoteObjectCargoUpdatePacket)packet;
                    EquipmentItemVector cargo = new();
                    GetEquipmentItems(received.Equipment, cargo);
                    GameClient!.SendRemoteObjectCargoUpdate(PlayerClientId, received.Ship, cargo);
                }
                break;

            case ServerPacketType.ScanNotify:
                {
                    ValuePairPacket received = (ValuePairPacket)packet;
                    GameClient!.SendScanNotify(PlayerClientId, received.First, received.Second);
                }
                break;

            case ServerPacketType.Launch:
                {
                    ServerLaunchPacket received = (ServerLaunchPacket)packet;
                    LaunchPacket info = new();
                    info.Ship = received.Ship;
                    info.DockObject = received.DockObject;
                    info.DockIndex = received.DockIndex;
                    info.Orientation = new Quaternion(received.Orientation.W, received.Orientation.X, received.Orientation.Y, received.Orientation.Z);
                    info.Position = new Vector(received.Position.X, received.Position.Y, received.Position.Z);
                    GameClient!.SendLaunch(PlayerClientId, info);
                }
                break;

            case ServerPacketType.Land:
                {
                    ValueTripletPacket received = (ValueTripletPacket)packet;
                    LandPacket info = new();
                    info.Ship = received.First;
                    info.DockObject = received.Second;
                    info.Base = received.Third;
                    GameClient!.SendLand(PlayerClientId, info);
                }
                break;

            case ServerPacketType.SystemSwitchOut:
                {
                    ValuePairPacket received = (ValuePairPacket)packet;
                    SystemSwitchOutPacket info = _switchOutInfo;
                    info.Ship = received.First;
                    info.Gate = received.Second;
                    GameClient!.SendSystemSwitchOut(PlayerClientId, info);
                }
                break;

            case ServerPacketType.SystemSwitchIn:
                {
                    ServerSystemSwitchInPacket received = (ServerSystemSwitchInPacket)packet;
                    SystemSwitchInPacket info = _switchInInfo;
                    info.Ship = received.Ship;
                    info.GateType = (ObjectType)received.GateType;
                    info.Position = new Vector(received.Position.X, received.Position.Y, received.Position.Z);
                    info.Orientation = new Quaternion(received.Orientation.W, received.Orientation.X, received.Orientation.Y, received.Orientation.Z);
                    GameClient!.SendSystemSwitchIn(PlayerClientId, info);
                }
                break;

            case ServerPacketType.RequestCreateShipResponse:
                {
                    ServerRequestCreateShipResponsePacket received = (ServerRequestCreateShipResponsePacket)packet;
                    GameClient!.SendRequestCreateShipResponse(PlayerClientId, received.Response, received.Ship);
                }
                break;

            case ServerPacketType.SetShipArchetype:
                GameClient!.SendSetShipArchetype(PlayerClientId, ((ValuePacket)packet).Value);
                break;

            case ServerPacketType.SetEquipment:
                {
                    EquipmentItemVector equipment = new();
                    GetEquipmentItems(((EquipmentListPacket)packet).Equipment, equipment);
                    GameClient!.SendSetEquipment(PlayerClientId, equipment);
                }
                break;

            case ServerPacketType.SetAddItem:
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
                    GameClient!.SendAddItem(PlayerClientId, received.Combined, item);
                }
                break;

            case ServerPacketType.SetRemoveItem:
                {
                    ValueTripletPacket received = (ValueTripletPacket)packet;
                    GameClient!.SendRemoveItem(PlayerClientId, received.Third, (ushort)received.First, received.Second);
                }
                break;

            case ServerPacketType.SetCash:
                GameClient!.SendSetCash(PlayerClientId, ((ValuePacket)packet).Value);
                break;

            case ServerPacketType.SetReputation:
                HandleSetReputation((ServerSetReputationPacket)packet);
                break;

            case ServerPacketType.RequestSpaceScript:
                HandleRequestSpaceScript((ServerRequestSpaceScriptPacket)packet);
                break;

            case ServerPacketType.SetMissionObjectiveState:
                {
                    ServerSetMissionObjectiveStatePacket received = (ServerSetMissionObjectiveStatePacket)packet;
                    SetMissionObjectiveStatePacket info = new();
                    info.MissionId = received.Mission;
                    info.Objective = (byte)received.Index;
                    info.State = received.State;
                    GameClient!.SendSetMissionObjectiveState(PlayerClientId, info);
                }
                break;

            case ServerPacketType.SetMissionObjectives:
                HandleSetMissionObjectives((ServerSetMissionObjectivesPacket)packet);
                break;

            case ServerPacketType.SetMissionMessage:
                {
                    ServerSetMissionMessagePacket received = (ServerSetMissionMessagePacket)packet;
                    SetMissionMessagePacket info = new();
                    info.Text.CopyFrom(received.Text);
                    info.Type = received.Kind;
                    GameClient!.SendSetMissionMessage(PlayerClientId, info);
                }
                break;

            case ServerPacketType.MissionSaveA:
                GameClient!.SendMissionSaveA(PlayerClientId, ((ValuePacket)packet).Value);
                break;

            case ServerPacketType.RequestReturned:
                {
                    ServerRequestReturnedPacket received = (ServerRequestReturnedPacket)packet;
                    GameClient!.SendRequestReturned(PlayerClientId, received.Ship, received.RequestType, received.Response, received.Parameter);
                }
                break;

            case ServerPacketType.SetCamera:
                {
                    ServerSetCameraPacket received = (ServerSetCameraPacket)packet;
                    SetCameraPacket info = new();
                    info.Position = new Vector(received.Position.X, received.Position.Y, received.Position.Z);
                    info.Orientation = new Quaternion(received.Orientation.W, received.Orientation.X, received.Orientation.Y, received.Orientation.Z);
                    GameClient!.SendSetCamera(PlayerClientId, info);
                }
                break;

            case ServerPacketType.RevertCamera:
                GameClient!.SendRevertCamera(PlayerClientId);
                break;

            case ServerPacketType.LoadHint:
                GameClient!.SendLoadHint(PlayerClientId, ((ServerLoadHintPacket)packet).Hint);
                break;

            case ServerPacketType.SendComm:
                {
                    ServerSendCommPacket received = (ServerSendCommPacket)packet;
                    GameClient!.SendComm(PlayerClientId, received.Sender, received.Receiver, received.Voice, received.Costume, received.Name, received.Lines,
                        received.LineCount, received.Kind, received.RadioSilence, false);
                }
                break;

            case ServerPacketType.SendNeuroNetMessage:
                GameClient!.SendNeuralNetMessage(PlayerClientId, ((ValuePacket)packet).Value);
                break;

            case ServerPacketType.SetMusic:
                {
                    ServerSetMusicPacket received = (ServerSetMusicPacket)packet;
                    GameClient!.SendSetMusic(PlayerClientId, received.SpaceMusic, received.DangerMusic, received.BattleMusic, received.OverrideMusic, received.PlayOnce, received.CrossFadeDuration);
                }
                break;

            case ServerPacketType.CancelMusic:
                GameClient!.SendCancelMusic(PlayerClientId);
                break;

            case ServerPacketType.PlaySoundEffect:
                GameClient!.SendPlaySoundEffect(PlayerClientId, ((ValuePacket)packet).Value);
                break;

            case ServerPacketType.PlayerList:
                {
                    ServerPlayerListPacket received = (ServerPlayerListPacket)packet;
                    switch (received.Action)
                    {
                        case 1:
                            {
                                GameClient!.SendPlayerList(PlayerClientId, received.Name, received.Player, received.Quiet);
                            }
                            break;

                        case 2:
                            GameClient!.PlayerIsLeavingServer(PlayerClientId, received.Player);
                            break;
                    }
                }
                break;

            case ServerPacketType.GameflowScriptBehavior:
                GameClient!.SendScriptBehavior(PlayerClientId, ((ServerGameflowScriptBehaviorPacket)packet).Behavior);
                break;

            case ServerPacketType.GameflowUpdateMissionComputer:
                GameClient!.SendUpdateMissionComputer(PlayerClientId, ((ServerGameflowUpdateMissionComputerPacket)packet).Mission);
                break;

            case ServerPacketType.GameflowUpdateNewsBroadcast:
                GameClient!.SendUpdateNewsBroadcast(PlayerClientId, ((ServerGameflowUpdateNewsBroadcastPacket)packet).News);
                break;

            case ServerPacketType.GameflowUpdateAmbientScript:
                GameClient!.SendUpdateAmbientScript(PlayerClientId, ((ServerGameflowUpdateAmbientScriptPacket)packet).Script);
                break;

            case ServerPacketType.GameflowMissionVendorAcceptance:
                GameClient!.SendMissionVendorAcceptance(PlayerClientId, ((ServerGameflowMissionVendorAcceptancePacket)packet).Acceptance);
                break;

            case ServerPacketType.GameflowMissionVendorWhyEmpty:
                GameClient!.SendMissionVendorWhyEmpty(PlayerClientId, ((ServerGameflowMissionVendorWhyEmptyPacket)packet).Reason);
                break;

            case ServerPacketType.GameflowCompleteMissionComputerList:
                GameClient!.SendCompleteMissionComputerList(PlayerClientId, ((ValuePacket)packet).Value);
                break;

            case ServerPacketType.GameflowCompleteNewsBroadcastList:
                GameClient!.SendCompleteNewsBroadcastList(PlayerClientId, ((ValuePacket)packet).Value);
                break;

            case ServerPacketType.GameflowCompleteScriptBehaviorList:
                GameClient!.SendCompleteScriptBehaviorList(PlayerClientId, ((ValuePacket)packet).Value);
                break;

            case ServerPacketType.GameflowCompleteAmbientScriptList:
                GameClient!.SendCompleteAmbientScriptList(PlayerClientId, ((ValuePacket)packet).Value);
                break;

            case ServerPacketType.GameflowDestroyMissionComputer:
                {
                    ValuePairPacket received = (ValuePairPacket)packet;
                    GameClient!.SendDestroyMissionComputer(PlayerClientId, received.First, received.Second);
                }
                break;

            case ServerPacketType.GameflowDestroyNewsBroadcast:
                {
                    ValuePairPacket received = (ValuePairPacket)packet;
                    GameClient!.SendDestroyNewsBroadcast(PlayerClientId, received.First, received.Second);
                }
                break;

            case ServerPacketType.GameflowDestroyScriptBehavior:
                {
                    ValuePairPacket received = (ValuePairPacket)packet;
                    GameClient!.SendDestroyScriptBehavior(PlayerClientId, received.First, received.Second);
                }
                break;

            case ServerPacketType.GameflowDestroyAmbientScript:
                {
                    ValuePairPacket received = (ValuePairPacket)packet;
                    GameClient!.SendDestroyAmbientScript(PlayerClientId, received.First, received.Second);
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
        List<PacketEquipItem?> items = list.GetItems();
        foreach (PacketEquipItem? item in items)
        {
            if (item != null)
            {
                EquipmentItem equipmentItem = new();
                PacketEquipItem.ToEquipmentItem(equipmentItem, item);
                equipment.Equip.Add(equipmentItem);
            }
        }
    }

    internal static void GetCreateObject(CreateObjectPacket? packet, EquippedObjectCreateInfo info)
    {
        info.Id = packet!.Id;
        info.ArchetypeId = packet.ArchetypeId;
        info.Base = packet.Base;
        info.Vibe = packet.Reputation;
        GetCostume(ref info.Costume, packet.Costume);
        info.VoiceId = packet.VoiceId;
        info.HitPoints = packet.HitPoints;
        info.Loadout = packet.Loadout;
        info.Position = new Vector(packet.Position.X, packet.Position.Y, packet.Position.Z);
        info.Orientation = new Quaternion(packet.Orientation.W, packet.Orientation.X, packet.Orientation.Y, packet.Orientation.Z);
        foreach (PacketEquipItem? item in packet.Equipment.GetItems())
        {
            EquipmentItem equipmentItem = new();
            PacketEquipItem.ToEquipmentItem(equipmentItem, item!);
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

    internal static void SetReputation(int vibe, FormattedText firstName, FormattedText secondName, string? name, uint affiliation, float attitude)
    {
        Reputation.Vibe.EnsureExists(vibe);
        Reputation.Vibe.SetName(vibe, firstName, secondName, name);
        Reputation.Vibe.SetAffiliation(vibe, affiliation, false);
        Reputation.Vibe.SetAttitudeTowardsPlayer(vibe, attitude);
    }

    private void HandleCharacterInfo(ServerCharacterInfoPacket packet)
    {
        CharacterListPacket info = new();
        foreach (ServerCharacterInfoPacket.Character? source in packet.Characters)
        {
            if (source == null)
            {
                continue;
            }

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

            foreach (PacketEquipItem? item in source.Equipment.GetItems())
            {
                EquipmentItem equipmentItem = new();
                equipmentItem.SetArchetypeId(item!.ArchetypeId);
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

        GameClient!.SendCharacterInfo(PlayerClientId, info);
    }

    private void HandleDamageObject(ServerDamageObjectPacket packet)
    {
        DamageList damage = new();
        packet.GetDamage(damage);
        GameClient!.SendDamageObject(PlayerClientId, packet.Object, damage);
    }

    private void HandlePlayerTrade(CommonPlayerTradePacket? packet)
    {
        switch (packet!.Event)
        {
            case PlayerTradeEvent.Initiate:
                GameClient!.PlayerInitiateTrade(PlayerClientId, packet.Target);
                break;

            case PlayerTradeEvent.Terminate:
                GameClient!.PlayerTerminateTrade(PlayerClientId, (TradeResult)packet.Reason);
                break;

            case PlayerTradeEvent.Accept:
                GameClient!.PlayerAcceptTrade(PlayerClientId, packet.Target, packet.Accept);
                break;

            case PlayerTradeEvent.SetMoney:
                GameClient!.PlayerSetTradeMoney(PlayerClientId, packet.Target, packet.Money);
                break;

            case PlayerTradeEvent.AddEquipment:
                {
                    EquipmentItem item = new();
                    item.SetArchetypeId(packet.ArchetypeId);
                    item.SetCount((int)packet.Count);
                    item.SetStatus(packet.Status);
                    item.SetId(packet.Id);
                    GameClient!.PlayerAddTradeEquipment(PlayerClientId, packet.Target, item);
                }
                break;

            case PlayerTradeEvent.RemoveEquipment:
                {
                    EquipmentItem item = new();
                    item.SetArchetypeId(packet.ArchetypeId);
                    item.SetCount((int)packet.Count);
                    item.SetId(packet.Id);
                    GameClient!.PlayerRemoveTradeEquipment(PlayerClientId, packet.Target, item);
                }
                break;

            case PlayerTradeEvent.Request:
                GameClient!.PlayerRequestTrade(PlayerClientId, packet.Target);
                break;

            case PlayerTradeEvent.StopRequest:
                GameClient!.PlayerStopTradeRequest(PlayerClientId, packet.Target);
                break;
        }
    }

    private void HandleCreateLoot(ServerCreateLootPacket? packet)
    {
        if (packet!.Items.Count == 0)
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
        GameClient!.SendCreateLoot(PlayerClientId, info);
    }

    private void HandleSetReputation(ServerSetReputationPacket? packet)
    {
        SetReputationPacket info = new();
        info.Vibe = (int)packet!.Reputation;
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
        info.Relations = packet.Relations.Count == 0 ? null : packet.Relations.ToArray();
        GameClient!.SendSetReputation(PlayerClientId, info);
    }

    private void HandleSetMissionObjectives(ServerSetMissionObjectivesPacket? packet)
    {
        SetMissionObjectivesPacket info = new();
        info.MissionId = packet!.Mission;
        info.Title.CopyFrom(packet.Title);
        info.Text.CopyFrom(packet.Text);
        info.MissionType = (byte)packet.MissionType;

        MissionObjectiveText[] objectives = Arrays.New<MissionObjectiveText>(packet.Objectives.Count);
        int objectiveIndex = 0;
        foreach (ServerSetMissionObjectivesPacket.Objective? objective in packet.Objectives)
        {
            objectives[objectiveIndex].State = objective!.State;
            objectives[objectiveIndex].Text.CopyFrom(objective.Text);
            ++objectiveIndex;
        }
        info.ObjectiveCount = (uint)objectives.Length;
        info.Objectives = objectives.Length == 0 ? null : objectives;
        GameClient!.SendSetMissionObjectives(PlayerClientId, info);
    }

    private void HandleRequestSpaceScript(ServerRequestSpaceScriptPacket? packet)
    {
        RequestSpaceScriptPacket info = new();
        info.Object = packet!.Object;
        info.Position = packet.Offset;
        info.Kind = packet.WithoutOffset ? 1 : 2;
        if (packet.Script != null)
        {
            info.Script = packet.Script;
        }
        GameClient!.SendRequestSpaceScript(PlayerClientId, info);
    }

    private void HandleMiscellaneousObjectUpdate(ServerMiscellaneousObjectUpdatePacket? packet)
    {
        if (packet!.Flags.HasFlag(MiscellaneousObjectFields.Affiliation))
        {
            GameClient!.SendShipAffiliation(PlayerClientId, packet.Ship, packet.Affiliation);
        }
        if (packet.Flags.HasFlag(MiscellaneousObjectFields.Group))
        {
            if (packet.Flags.HasFlag(MiscellaneousObjectFields.Player))
            {
                GameClient!.SendPlayerGroup(PlayerClientId, packet.Player, packet.Group);
            }
            else
            {
                GameClient!.SendShipGroup(PlayerClientId, packet.Ship, packet.Group);
            }
        }
        if (packet.Flags.HasFlag(MiscellaneousObjectFields.Mission))
        {
            GameClient!.SendGroupMission(PlayerClientId, packet.Mission, packet.SetBy);
        }
        if (packet.Flags.HasFlag(MiscellaneousObjectFields.Motd))
        {
            GameClient!.SendMessageOfTheDay(PlayerClientId, packet.MessageOfTheDay);
        }
        if (packet.Flags.HasFlag(MiscellaneousObjectFields.Rank))
        {
            GameClient!.SendPlayerRank(PlayerClientId, packet.Player, packet.Rank);
        }
        if (packet.Flags.HasFlag(MiscellaneousObjectFields.System))
        {
            GameClient!.SendPlayerSystem(PlayerClientId, packet.Player, packet.System);
        }
        if (packet.Flags.HasFlag(MiscellaneousObjectFields.Formation))
        {
            GameClient!.SendFormationMembers(PlayerClientId, packet.Formation);
        }
    }
}
