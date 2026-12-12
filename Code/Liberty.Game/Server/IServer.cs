using System.Collections.Generic;

namespace Liberty.Game.Server;

public interface IServer
{
    void FireWeapon(uint client, FireWeaponRequest request);

    void ActivateEquipment(uint client, ActivateEquipmentRequest request);

    void ActivateCruise(uint client, ActivateCruiseRequest request);

    void ActivateThrusters(uint client, ActivateThrustersRequest request);

    void SetTarget(uint client, SetTargetRequest request);

    void TractorObjects(uint client, TractorRequest request);

    void GoTradelane(uint client, GoTradelaneRequest request);

    void StopTradelane(uint client, uint ship, uint firstRing, uint secondRing);

    void JettisonCargo(uint client, JettisonCargoRequest request);

    bool Startup(ServerStartupInfo startup);

    void Shutdown();

    void Update();

    void ElapseTime(float seconds);

    void Connect(string? address, string? password);

    void Disconnect(uint client);

    void OnConnect(uint client);

    void Login(LoginRequest request, uint client);

    void RequestCharacterInfo(uint client, bool noCharacters);

    void CharacterSelect(in CharacterId id, uint client);

    void CreateNewCharacter(NewCharacterRequest request, uint client);

    void DestroyCharacter(in CharacterId id, uint client);

    void CharacterSkipAutosave(uint client);

    void RequestShipArchetype(uint archetypeId, uint client);

    void RequestHullStatus(float status, uint client);

    void RequestCollisionGroups(List<CollisionGroupState> groups, uint client);

    void RequestEquipment(EquipmentItemList equipment, uint client);

    void RequestAddItem(uint goodId, string? hardpoint, int count, float status, bool mounted, uint client);

    void RequestRemoveItem(ushort slotId, int count, uint client);

    void RequestModifyItem(ushort slotId, string? hardpoint, int count, float status, bool mounted, uint client);

    void RequestSetCash(int cash, uint client);

    void RequestChangeCash(int delta, uint client);

    void BaseEnter(uint baseId, uint client);

    void BaseExit(uint baseId, uint client);

    void LocationEnter(uint locationId, uint client);

    void LocationExit(uint locationId, uint client);

    void BaseInfoRequest(uint baseId, uint client, bool enter);

    void LocationInfoRequest(uint locationId, uint client, bool enter);

    void SelectGameflowObject(uint @object, uint client);

    void MissionResponse(uint id, uint type, bool accepted, uint client);

    void SystemSwitchOutComplete(uint ship, uint client);

    void PlayerLaunch(uint ship, uint client);

    void LaunchComplete(uint baseId, uint ship);

    void JumpInComplete(uint systemId, uint ship);

    void Hail(uint ship, uint target, uint system);

    void UpdateObject(ObjectUpdateInfo update, uint client);

    void MunitionCollision(MunitionCollisionInfo collision, uint client);

    void BadlandsCollision(in BadlandsCollisionInfo collision);

    void ObjectCollision(in ObjectCollisionInfo collision);

    void RequestUseItem(in UseItemRequest request, uint client);

    void RequestInvincibility(uint ship, bool enable, InvincibilityReason reason, uint client);

    void SaveGame(in CharacterId id, string? description, uint client);

    void MissionSaveB(uint client, uint saveStringId);

    void RequestEvent(int type, uint ship, uint target, uint parameter, bool noTimeout);

    void RequestCancel(int type, uint ship, uint target, uint parameter);

    void MineAsteroid(uint systemId, in Vector position, uint crateId, uint lootId, uint count);

    void CommComplete(uint sender, uint receiver, uint line, CommResult result);

    void RequestCreateShip(uint client);

    void ScanCargo(uint scanner, uint target);

    void SetManeuver(uint client, in SetManeuverRequest request);

    void AbortMission(uint client);

    void RtcDone(uint scene);

    void SetWeaponGroup(uint client, string groups);

    void SetVisitedState(uint client, global::System.Collections.Generic.List<VisitEntry> visits);

    void RequestBestPath(uint client, BestPath request);

    void RequestPlayerStats(uint client);

    void PopUpDialog(uint client, uint button);

    void RequestGroupPositions(uint client);

    void SetMissionLog(uint client, MissionLogData log);

    void SetInterfaceState(uint client, int state);

    void RequestRankLevel(uint client);

    void InitiateTrade(uint client, uint target);

    void TerminateTrade(uint client, TradeResult result);

    void AcceptTrade(uint client, bool accept);

    void SetTradeMoney(uint client, uint money);

    void AddTradeEquipment(uint client, EquipmentItem item);

    void RemoveTradeEquipment(uint client, EquipmentItem item);

    void RequestTrade(uint client, uint target);

    void StopTradeRequest(uint client);

    void RequestDifficultyScale(float scale, uint client);

    uint GetServerId();

    string? GetServerSignature();

    void Dock(uint @base, uint client);
}
