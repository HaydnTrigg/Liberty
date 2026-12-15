using System.Collections.Generic;
using Liberty.Game.Common;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Server;

public interface IClient
{
    void SendFireWeapon(ClientId client, FireWeaponRequest request);

    void SendActivateEquipment(ClientId client, ActivateEquipmentRequest request);

    void SendActivateCruise(ClientId client, ActivateCruiseRequest request);

    void SendActivateThrusters(ClientId client, ActivateThrustersRequest request);

    void SendSetTarget(ClientId client, SetTargetRequest request);

    void SendTractorObjects(ClientId client, TractorRequest request);

    void SendGoTradelane(ClientId client, GoTradelaneRequest request);

    void SendStopTradelane(ClientId client, ObjectId ship, ObjectId firstRing);

    void SendJettisonCargo(ClientId client, JettisonCargoRequest request);

    void SendPacket(ClientId client, Packet? packet);

    bool Startup(uint maxPlayers, uint port);

    void ConnectResponse(ClientId client);

    void SendLoginResponse(ClientId client, LoginResponsePacket packet);

    void SendCharacterInfo(ClientId client, CharacterListPacket packet);

    void SendCharacterSelectVerified(ClientId client, CharacterSelectVerifiedPacket packet);

    void Shutdown();

    void DispatchMessages();

    void DropClient(ClientId client);

    double GetLinkSaturation(ClientId client);

    void SendSetShipArchetype(ClientId client, ArchetypeId archetypeId);

    void SendSetHullStatus(ClientId client, float status);

    void SendSetCollisionGroups(ClientId client, List<CollisionGroupState> groups);

    void SendSetEquipment(ClientId client, EquipmentItemVector equipment);

    void SendAddItem(ClientId client, bool combined, EquipmentItem item);

    void SendRemoveItem(ClientId client, ItemRemoval result, ushort id, uint count);

    void SendSetStartRoom(ClientId client, BaseId @base, RoomId room);

    void SendDestroyCharacter(ClientId client, RoomId room, uint id);

    void SendUpdateCharacter(ClientId client, CharacterProperties character);

    void SendCompleteCharacterList(ClientId client, RoomId room);

    void SendScriptBehavior(ClientId client, ScriptBehavior behavior);

    void SendDestroyScriptBehavior(ClientId client, RoomId room, uint id);

    void SendCompleteScriptBehaviorList(ClientId client, RoomId room);

    void SendUpdateAmbientScript(ClientId client, AmbientScriptProperties script);

    void SendDestroyAmbientScript(ClientId client, RoomId room, uint id);

    void SendCompleteAmbientScriptList(ClientId client, RoomId room);

    void SendDestroyMissionComputer(ClientId client, BaseId @base, uint id);

    void SendUpdateMissionComputer(ClientId client, MissionVendorProperties mission);

    void SendCompleteMissionComputerList(ClientId client, BaseId @base);

    void SendMissionVendorAcceptance(ClientId client, MissionVendorAcceptance acceptance);

    void SendMissionVendorWhyEmpty(ClientId client, MissionVendorEmptyReason reason);

    void SendDestroyNewsBroadcast(ClientId client, BaseId @base, uint id);

    void SendUpdateNewsBroadcast(ClientId client, NewsBroadcastProperties news);

    void SendCompleteNewsBroadcastList(ClientId client, BaseId @base);

    void SendCreateSolar(ClientId client, SolarCreateInfo creation);

    void SendCreateShip(ClientId client, ShipCreateInfo creation);

    void SendCreateLoot(ClientId client, CreateLootPacket packet);

    void SendCreateMine(ClientId client, CreateMinePacket packet);

    void SendCreateGuided(ClientId client, CreateGuidedPacket packet);

    void SendCreateCounterMeasure(ClientId client, CreateMinePacket packet);

    void SendExplodeAsteroidMine(ClientId client, ExplodeAsteroidMinePacket packet);

    void SendUpdateObject(ClientId client, SimpleObjectUpdateInfo update);

    void SendDestroyObject(ClientId client, DestroyObjectPacket packet);

    void SendActivateObject(ClientId client, ActivateObjectPacket packet);

    void SendSystemSwitchOut(ClientId client, SystemSwitchOutPacket packet);

    void SendSystemSwitchIn(ClientId client, SystemSwitchInPacket packet);

    void SendLand(ClientId client, LandPacket packet);

    void SendLaunch(ClientId client, LaunchPacket packet);

    void SendRequestCreateShipResponse(ClientId client, bool response, ObjectId ship);

    void SendRequestSpaceScript(ClientId client, RequestSpaceScriptPacket packet);

    void SendDamageObject(ClientId client, ObjectId @object, DamageList damage);

    void SendItemTractored(ClientId client, ItemTractoredPacket packet);

    void SendUseItem(ClientId client, UseItemPacket packet);

    void SendSetReputation(ClientId client, SetReputationPacket packet);

    void SendComm(ClientId client, ObjectId sender, ObjectId receiver, uint voice, Costume costume, StringId name, global::System.ReadOnlySpan<uint> lines, int lineCount, StringId type, float radioSilence, bool toPlayerShip);

    void SendNeuralNetMessage(ClientId client, uint message);

    void SendSetMissionMessage(ClientId client, SetMissionMessagePacket packet);

    void SendSetMissionObjectives(ClientId client, SetMissionObjectivesPacket packet);

    void SendSetMissionObjectiveState(ClientId client, SetMissionObjectiveStatePacket packet);

    void SendMissionSaveA(ClientId client, StringId saveStringId);

    void SendMarkObject(ClientId client, ObjectId @object, bool marked);

    void SendSetCash(ClientId client, uint cash);

    void SendLoadHint(ClientId client, Costume costume);

    void SendDockResponse(ClientId client, ObjectId ship, ShipRequest type, DockHostResponse response, int port);

    void SendFormationResponse(ClientId client, ObjectId ship, FormationRequestResult response);

    void SendRemoteObjectCargoUpdate(ClientId client, ObjectId shipId, EquipmentItemVector cargo);

    void SendObjectCargoUpdate(ClientId client, ObjectId @object, EquipmentItem item);

    void SendBurnFuse(ClientId client, BurnFusePacket packet);

    void SendSetCamera(ClientId client, SetCameraPacket packet);

    void SendRevertCamera(ClientId client);

    void SendSetWeaponGroup(ClientId client, string groups);

    void SendSetVisitedState(ClientId client, global::System.Collections.Generic.List<VisitEntry> visits);

    void SendRequestBestPath(ClientId client, BestPath path);

    void SendRequestPlayerStats(ClientId client, PlayerStats stats);

    void SendPopUpDialog(ClientId client, FormattedText title, FormattedText text, DialogButtons buttons);

    void SendRequestGroupPositions(ClientId client, global::System.Collections.Generic.List<GroupPosition> positions);

    void SendSetMissionLog(ClientId client, MissionLogData log);

    void SendSetInterfaceState(ClientId client, InterfaceState state);

    void SendRequestRankLevel(ClientId client, int level);

    void SendSetDirective(ClientId client, in SetDirectivePacket packet);

    void PlayerInitiateTrade(ClientId client, ObjectId target);

    void PlayerTerminateTrade(ClientId client, TradeResult result);

    void PlayerAcceptTrade(ClientId client, ObjectId target, bool accept);

    void PlayerSetTradeMoney(ClientId client, ObjectId target, uint money);

    void PlayerAddTradeEquipment(ClientId client, ObjectId target, EquipmentItem item);

    void PlayerRemoveTradeEquipment(ClientId client, ObjectId target, EquipmentItem item);

    void PlayerRequestTrade(ClientId client, ObjectId target);

    void PlayerStopTradeRequest(ClientId client, ObjectId target);

    void SendScanNotify(ClientId client, ObjectId scanner, GoodId good);

    void SendPlayerList(ClientId client, string? name, ClientId player, bool quiet);

    void PlayerIsLeavingServer(ClientId client, ClientId player);

    void SendShipGroup(ClientId client, ObjectId shipId, uint groupId);

    void SendGroupMission(ClientId client, uint mission, ClientId setBy);

    void SendMessageOfTheDay(ClientId client, string motd);

    void SendShipAffiliation(ClientId client, ObjectId shipId, ReputationGroupId affiliation);

    void SendPlayerRank(ClientId client, ClientId player, uint rank);

    void SendPlayerGroup(ClientId client, ClientId player, uint groupId);

    void SendPlayerSystem(ClientId client, ClientId player, SystemId system);

    void SendFormationMembers(ClientId client, global::System.Collections.Generic.List<ObjectId> members);

    void SendFormationUpdate(ClientId client, ObjectId ship, ref Vector offset);

    void SendSetMusic(ClientId client, uint spaceMusic, uint dangerMusic, uint battleMusic, uint overrideMusic, bool playOnce, float crossFadeDuration);

    void SendCancelMusic(ClientId client);

    void SendPlaySoundEffect(ClientId client, uint sound);
}
