using System.Collections.Generic;

namespace Liberty.Game.Server;

public interface IClient
{
    void SendFireWeapon(uint client, FireWeaponRequest request);

    void SendActivateEquipment(uint client, ActivateEquipmentRequest request);

    void SendActivateCruise(uint client, ActivateCruiseRequest request);

    void SendActivateThrusters(uint client, ActivateThrustersRequest request);

    void SendSetTarget(uint client, SetTargetRequest request);

    void SendTractorObjects(uint client, TractorRequest request);

    void SendGoTradelane(uint client, GoTradelaneRequest request);

    void SendStopTradelane(uint client, uint ship, uint firstRing);

    void SendJettisonCargo(uint client, JettisonCargoRequest request);

    void SendPacket(uint client, Packet? packet);

    bool Startup(uint maxPlayers, uint port);

    void ConnectResponse(uint client);

    void SendLoginResponse(uint client, LoginResponsePacket packet);

    void SendCharacterInfo(uint client, CharacterListPacket packet);

    void SendCharacterSelectVerified(uint client, CharacterSelectVerifiedPacket packet);

    void Shutdown();

    void DispatchMessages();

    void DropClient(uint client);

    double GetLinkSaturation(uint client);

    void SendSetShipArchetype(uint client, uint archetypeId);

    void SendSetHullStatus(uint client, float status);

    void SendSetCollisionGroups(uint client, List<CollisionGroupState> groups);

    void SendSetEquipment(uint client, EquipmentItemVector equipment);

    void SendAddItem(uint client, uint combined, EquipmentItem item);

    void SendRemoveItem(uint client, uint result, ushort id, uint count);

    void SendSetStartRoom(uint client, uint @base, uint room);

    void SendDestroyCharacter(uint client, uint room, uint id);

    void SendUpdateCharacter(uint client, CharacterProperties character);

    void SendCompleteCharacterList(uint client, uint room);

    void SendScriptBehavior(uint client, ScriptBehavior behavior);

    void SendDestroyScriptBehavior(uint client, uint room, uint id);

    void SendCompleteScriptBehaviorList(uint client, uint room);

    void SendUpdateAmbientScript(uint client, AmbientScriptProperties script);

    void SendDestroyAmbientScript(uint client, uint room, uint id);

    void SendCompleteAmbientScriptList(uint client, uint room);

    void SendDestroyMissionComputer(uint client, uint @base, uint id);

    void SendUpdateMissionComputer(uint client, MissionVendorProperties mission);

    void SendCompleteMissionComputerList(uint client, uint @base);

    void SendMissionVendorAcceptance(uint client, MissionVendorAcceptance acceptance);

    void SendMissionVendorWhyEmpty(uint client, uint reason);

    void SendDestroyNewsBroadcast(uint client, uint @base, uint id);

    void SendUpdateNewsBroadcast(uint client, NewsBroadcastProperties news);

    void SendCompleteNewsBroadcastList(uint client, uint @base);

    void SendCreateSolar(uint client, SolarCreateInfo creation);

    void SendCreateShip(uint client, ShipCreateInfo creation);

    void SendCreateLoot(uint client, CreateLootPacket packet);

    void SendCreateMine(uint client, CreateMinePacket packet);

    void SendCreateGuided(uint client, CreateGuidedPacket packet);

    void SendCreateCounterMeasure(uint client, CreateMinePacket packet);

    void SendExplodeAsteroidMine(uint client, ExplodeAsteroidMinePacket packet);

    void SendUpdateObject(uint client, SimpleObjectUpdateInfo update);

    void SendDestroyObject(uint client, DestroyObjectPacket packet);

    void SendActivateObject(uint client, ActivateObjectPacket packet);

    void SendSystemSwitchOut(uint client, SystemSwitchOutPacket packet);

    void SendSystemSwitchIn(uint client, SystemSwitchInPacket packet);

    void SendLand(uint client, LandPacket packet);

    void SendLaunch(uint client, LaunchPacket packet);

    void SendRequestCreateShipResponse(uint client, bool response, uint ship);

    void SendRequestSpaceScript(uint client, RequestSpaceScriptPacket packet);

    void SendDamageObject(uint client, uint @object, DamageList damage);

    void SendItemTractored(uint client, ItemTractoredPacket packet);

    void SendUseItem(uint client, UseItemPacket packet);

    void SendSetReputation(uint client, SetReputationPacket packet);

    void SendComm(uint client, uint sender, uint receiver, uint voice, Costume costume, uint name, global::System.ReadOnlySpan<uint> lines, int lineCount, uint type, float radioSilence, bool toPlayerShip);

    void SendNeuralNetMessage(uint client, uint message);

    void SendSetMissionMessage(uint client, SetMissionMessagePacket packet);

    void SendSetMissionObjectives(uint client, SetMissionObjectivesPacket packet);

    void SendSetMissionObjectiveState(uint client, SetMissionObjectiveStatePacket packet);

    void SendMissionSaveA(uint client, uint saveStringId);

    void SendMarkObject(uint client, uint @object, uint mark);

    void SendSetCash(uint client, uint cash);

    void SendLoadHint(uint client, CostumeHint hint);

    void SendRequestReturned(uint client, uint ship, uint type, int response, int parameter);

    void SendRemoteObjectCargoUpdate(uint client, uint shipId, EquipmentItemVector cargo);

    void SendObjectCargoUpdate(uint client, uint @object, EquipmentItem item);

    void SendBurnFuse(uint client, BurnFusePacket packet);

    void SendSetCamera(uint client, SetCameraPacket packet);

    void SendRevertCamera(uint client);

    void SendSetWeaponGroup(uint client, string groups);

    void SendSetVisitedState(uint client, global::System.Collections.Generic.List<VisitEntry> visits);

    void SendRequestBestPath(uint client, BestPath path);

    void SendRequestPlayerStats(uint client, PlayerStats stats);

    void SendPopUpDialog(uint client, FormattedText title, FormattedText text, uint buttons);

    void SendRequestGroupPositions(uint client, global::System.Collections.Generic.List<GroupPosition> positions);

    void SendSetMissionLog(uint client, MissionLogData log);

    void SendSetInterfaceState(uint client, int state);

    void SendRequestRankLevel(uint client, int level);

    void SendSetDirective(uint client, in SetDirectivePacket packet);

    void PlayerInitiateTrade(uint client, uint target);

    void PlayerTerminateTrade(uint client, TradeResult result);

    void PlayerAcceptTrade(uint client, uint target, bool accept);

    void PlayerSetTradeMoney(uint client, uint target, uint money);

    void PlayerAddTradeEquipment(uint client, uint target, EquipmentItem item);

    void PlayerRemoveTradeEquipment(uint client, uint target, EquipmentItem item);

    void PlayerRequestTrade(uint client, uint target);

    void PlayerStopTradeRequest(uint client, uint target);

    void SendScanNotify(uint client, uint scanner, uint good);

    void SendPlayerList(uint client, string? name, uint player, bool quiet);

    void PlayerIsLeavingServer(uint client, uint player);

    void SendShipGroup(uint client, uint shipId, uint groupId);

    void SendGroupMission(uint client, uint mission, uint setBy);

    void SendMessageOfTheDay(uint client, string motd);

    void SendShipAffiliation(uint client, uint shipId, uint affiliation);

    void SendPlayerRank(uint client, uint player, uint rank);

    void SendPlayerGroup(uint client, uint player, uint groupId);

    void SendPlayerSystem(uint client, uint player, uint system);

    void SendFormationMembers(uint client, global::System.Collections.Generic.List<uint> members);

    void SendFormationUpdate(uint client, uint ship, ref Vector offset);

    void SendSetMusic(uint client, uint spaceMusic, uint dangerMusic, uint battleMusic, uint overrideMusic, bool playOnce, float crossFadeDuration);

    void SendCancelMusic(uint client);

    void SendPlaySoundEffect(uint client, uint sound);
}
