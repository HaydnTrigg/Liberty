using System.Collections.Generic;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Server;

public interface IServer
{
    void FireWeapon(ClientId client, FireWeaponRequest request);

    void ActivateEquipment(ClientId client, ActivateEquipmentRequest request);

    void ActivateCruise(ClientId client, ActivateCruiseRequest request);

    void ActivateThrusters(ClientId client, ActivateThrustersRequest request);

    void SetTarget(ClientId client, SetTargetRequest request);

    void TractorObjects(ClientId client, TractorRequest request);

    void GoTradelane(ClientId client, GoTradelaneRequest request);

    void StopTradelane(ClientId client, ObjectId ship, ObjectId firstRing, ObjectId secondRing);

    void JettisonCargo(ClientId client, JettisonCargoRequest request);

    bool Startup(ServerStartupInfo startup);

    void Shutdown();

    void Update();

    void ElapseTime(float seconds);

    void Connect(string address, string? password);

    void Disconnect(ClientId client);

    void OnConnect(ClientId client);

    void Login(LoginRequest request, ClientId client);

    void RequestCharacterInfo(ClientId client, bool noCharacters);

    void CharacterSelect(in CharacterId id, ClientId client);

    void CreateNewCharacter(NewCharacterRequest request, ClientId client);

    void DestroyCharacter(in CharacterId id, ClientId client);

    void CharacterSkipAutosave(ClientId client);

    void RequestShipArchetype(ArchetypeId archetypeId, ClientId client);

    void RequestHullStatus(float status, ClientId client);

    void RequestCollisionGroups(List<CollisionGroupState> groups, ClientId client);

    void RequestEquipment(EquipmentItemList equipment, ClientId client);

    void RequestAddItem(ArchetypeId archetypeId, string? hardpoint, int count, float status, bool mounted, ClientId client);

    void RequestRemoveItem(ushort slotId, int count, ClientId client);

    void RequestModifyItem(ushort slotId, string? hardpoint, int count, float status, bool mounted, ClientId client);

    void RequestSetCash(int cash, ClientId client);

    void RequestChangeCash(int delta, ClientId client);

    void BaseEnter(BaseId baseId, ClientId client);

    void BaseExit(BaseId baseId, ClientId client);

    void LocationEnter(RoomId locationId, ClientId client);

    void LocationExit(RoomId locationId, ClientId client);

    void BaseInfoRequest(BaseId baseId, ClientId client, bool enter);

    void LocationInfoRequest(RoomId locationId, ClientId client, bool enter);

    void SelectGameflowObject(uint @object, ClientId client);

    void MissionResponse(uint id, OfferResponseType type, bool accepted, ClientId client);

    void SystemSwitchOutComplete(ObjectId ship, ClientId client);

    void PlayerLaunch(ObjectId ship, ClientId client);

    void LaunchComplete(ObjectId from, ObjectId ship, ClientId client);

    void JumpInComplete(ObjectId ship, ClientId client);

    void Hail(ObjectId ship, ObjectId target, ClientId client);

    void UpdateObject(ObjectUpdateInfo update, ClientId client);

    void MunitionCollision(MunitionCollisionInfo collision, ClientId client);

    void BadlandsCollision(in BadlandsCollisionInfo collision, ClientId client);

    void ObjectCollision(in ObjectCollisionInfo collision, ClientId client);

    void RequestUseItem(in UseItemRequest request, ClientId client);

    void RequestInvincibility(ObjectId ship, bool enable, InvincibilityReason reason, ClientId client);

    void SaveGame(in CharacterId id, string? description, ClientId client);

    void MissionSaveB(ClientId client, StringId saveStringId);

    void RequestEvent(ShipRequest type, ObjectId ship, ObjectId target, ObjectId nextRing, bool noTimeout, ClientId client);

    void RequestCancel(ShipRequest type, ObjectId ship, ObjectId target, ClientId client);

    void MineAsteroid(SystemId systemId, in Vector position, ArchetypeId crateId, ArchetypeId lootId, uint count);

    void CommComplete(ObjectId sender, ObjectId receiver, uint line, CommResult result);

    void RequestCreateShip(ClientId client);

    void ScanCargo(ObjectId scanner, ObjectId target, ClientId client);

    void SetManeuver(ClientId client, in SetManeuverRequest request);

    void AbortMission(ClientId client);

    void RtcDone(uint scene);

    void SetWeaponGroup(ClientId client, string groups);

    void SetVisitedState(ClientId client, List<VisitEntry> visits);

    void RequestBestPath(ClientId client, BestPath request);

    void RequestPlayerStats(ClientId client);

    void PopUpDialog(ClientId client, DialogButton button);

    void RequestGroupPositions(ClientId client);

    void SetMissionLog(ClientId client, MissionLogData log);

    void SetInterfaceState(ClientId client, InterfaceState state);

    void RequestRankLevel(ClientId client);

    void InitiateTrade(ClientId client, ClientId target);

    void TerminateTrade(ClientId client, TradeResult result);

    void AcceptTrade(ClientId client, bool accept);

    void SetTradeMoney(ClientId client, uint money);

    void AddTradeEquipment(ClientId client, EquipmentItem item);

    void RemoveTradeEquipment(ClientId client, EquipmentItem item);

    void RequestTrade(ClientId client, ClientId target);

    void StopTradeRequest(ClientId client, ClientId requester);

    void RequestDifficultyScale(float scale, ClientId client);

    uint GetServerId();

    string? GetServerSignature();

    void Dock(BaseId @base, ClientId client);
}
