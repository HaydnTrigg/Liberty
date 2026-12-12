using System.Collections.Generic;

namespace Liberty.Game.Network;

public class PacketFactory
{
    private readonly Dictionary<uint, global::System.Func<Packet>> _createFunctions = new();

    public PacketFactory()
    {
    }

    public void Release(ref PacketFactory? moduleFactory)
    {
        if (moduleFactory == this)
        {
            moduleFactory = null;
        }
    }

    public void Register(uint type, global::System.Func<Packet> create)
    {
        _createFunctions.TryAdd(type, create);
    }

    public Packet? CreatePacket(uint direction, uint message)
    {
        return _createFunctions.TryGetValue(Packet.MakeType(direction & 0xFFFF, message & 0xFFFF), out global::System.Func<Packet>? create)
            ? create()
            : null;
    }

    public static Packet Create<T>() where T : Packet, new()
    {
        return new T();
    }

    public static T? NewPacket<T>(PacketFactory? factory, uint type) where T : Packet
    {
        return (T?)factory!.CreatePacket(type >> 16, type & 0xFFFF);
    }

    public static PacketFactory GetOrCreate(ref PacketFactory? moduleFactory)
    {
        return moduleFactory ??= new PacketFactory();
    }

    public static void RegisterServerPackets(PacketFactory factory)
    {
        factory.Register(ServerPacketType.ConnectResponse, Create<ServerConnectResponsePacket>);
        factory.Register(ServerPacketType.LoginResponse, Create<ServerLoginResponsePacket>);
        factory.Register(ServerPacketType.DamageObject, Create<ServerDamageObjectPacket>);
        factory.Register(ServerPacketType.DestroyObject, Create<ServerDestroyObjectPacket>);
        factory.Register(ServerPacketType.CreateShip, Create<ServerCreateShipPacket>);
        factory.Register(ServerPacketType.RequestReturned, Create<ServerRequestReturnedPacket>);
        factory.Register(ServerPacketType.CharacterInfo, Create<ServerCharacterInfoPacket>);
        factory.Register(ServerPacketType.Launch, Create<ServerLaunchPacket>);
        factory.Register(ServerPacketType.CharacterSelectVerified, Create<ServerCharacterSelectVerifiedPacket>);
        factory.Register(ServerPacketType.ActivateObject, Create<ServerActivateObjectPacket>);
        factory.Register(ServerPacketType.Land, Create<ServerLandPacket>);
        factory.Register(ServerPacketType.GameflowCompleteNewsBroadcastList, Create<ServerGameflowCompleteNewsBroadcastListPacket>);
        factory.Register(ServerPacketType.GameflowCompleteMissionComputerList, Create<ServerGameflowCompleteMissionComputerListPacket>);
        factory.Register(ServerPacketType.GameflowCompleteCharacterList, Create<ServerGameflowCompleteCharacterListPacket>);
        factory.Register(ServerPacketType.GameflowCompleteScriptBehaviorList, Create<ServerGameflowCompleteScriptBehaviorListPacket>);
        factory.Register(ServerPacketType.GameflowCompleteAmbientScriptList, Create<ServerGameflowCompleteAmbientScriptListPacket>);
        factory.Register(ServerPacketType.SystemSwitchOut, Create<ServerSystemSwitchOutPacket>);
        factory.Register(ServerPacketType.SystemSwitchIn, Create<ServerSystemSwitchInPacket>);
        factory.Register(ServerPacketType.SetShipArchetype, Create<ServerSetShipArchetypePacket>);
        factory.Register(ServerPacketType.SetEquipment, Create<ServerSetEquipmentPacket>);
        factory.Register(ServerPacketType.RequestCreateShipResponse, Create<ServerRequestCreateShipResponsePacket>);
        factory.Register(ServerPacketType.SetStartRoom, Create<ServerSetStartRoomPacket>);
        factory.Register(ServerPacketType.GameflowDestroyCharacter, Create<ServerGameflowDestroyCharacterPacket>);
        factory.Register(ServerPacketType.GameflowDestroyNewsBroadcast, Create<ServerGameflowDestroyNewsBroadcastPacket>);
        factory.Register(ServerPacketType.GameflowDestroyMissionComputer, Create<ServerGameflowDestroyMissionComputerPacket>);
        factory.Register(ServerPacketType.GameflowDestroyScriptBehavior, Create<ServerGameflowDestroyScriptBehaviorPacket>);
        factory.Register(ServerPacketType.GameflowDestroyAmbientScript, Create<ServerGameflowDestroyAmbientScriptPacket>);
        factory.Register(ServerPacketType.GameflowScriptBehavior, Create<ServerGameflowScriptBehaviorPacket>);
        factory.Register(ServerPacketType.GameflowUpdateAmbientScript, Create<ServerGameflowUpdateAmbientScriptPacket>);
        factory.Register(ServerPacketType.MissionSaveA, Create<ServerMissionSaveAPacket>);
        factory.Register(ServerPacketType.GameflowUpdateMissionComputer, Create<ServerGameflowUpdateMissionComputerPacket>);
        factory.Register(ServerPacketType.GameflowUpdateNewsBroadcast, Create<ServerGameflowUpdateNewsBroadcastPacket>);
        factory.Register(ServerPacketType.GameflowMissionVendorAcceptance, Create<ServerGameflowMissionVendorAcceptancePacket>);
        factory.Register(ServerPacketType.GameflowMissionVendorWhyEmpty, Create<ServerGameflowMissionVendorWhyEmptyPacket>);
        factory.Register(ServerPacketType.GameflowUpdateCharacter, Create<ServerGameflowUpdateCharacterPacket>);
        factory.Register(ServerPacketType.CreateLoot, Create<ServerCreateLootPacket>);
        factory.Register(ServerPacketType.SetReputation, Create<ServerSetReputationPacket>);
        factory.Register(ServerPacketType.CreateMine, Create<ServerCreateMinePacket>);
        factory.Register(ServerPacketType.CreateCountermeasure, Create<ServerCreateCountermeasurePacket>);
        factory.Register(ServerPacketType.ExplodeAsteroidMine, Create<ServerExplodeAsteroidMinePacket>);
        factory.Register(ServerPacketType.LoadHint, Create<ServerLoadHintPacket>);
        factory.Register(ServerPacketType.SetDirective, Create<ServerSetDirectivePacket>);
        factory.Register(ServerPacketType.CreateGuided, Create<ServerCreateGuidedPacket>);
        factory.Register(ServerPacketType.ItemTractored, Create<ServerItemTractoredPacket>);
        factory.Register(ServerPacketType.SetRemoveItem, Create<ServerSetRemoveItemPacket>);
        factory.Register(ServerPacketType.SetAddItem, Create<ServerSetAddItemPacket>);
        factory.Register(ServerPacketType.SetCash, Create<ServerSetCashPacket>);
        factory.Register(ServerPacketType.RequestSpaceScript, Create<ServerRequestSpaceScriptPacket>);
        factory.Register(ServerPacketType.SetMissionObjectiveState, Create<ServerSetMissionObjectiveStatePacket>);
        factory.Register(ServerPacketType.MarkObject, Create<ServerMarkObjectPacket>);
        factory.Register(ServerPacketType.SetMissionObjectives, Create<ServerSetMissionObjectivesPacket>);
        factory.Register(ServerPacketType.SetCamera, Create<ServerSetCameraPacket>);
        factory.Register(ServerPacketType.RevertCamera, Create<ServerRevertCameraPacket>);
        factory.Register(ServerPacketType.SetMissionMessage, Create<ServerSetMissionMessagePacket>);
        factory.Register(ServerPacketType.BurnFuse, Create<ServerBurnFusePacket>);
        factory.Register(ServerPacketType.CreateSolar, Create<ServerCreateSolarPacket>);
        factory.Register(ServerPacketType.SetCollisionGroups, Create<ServerSetCollisionGroupsPacket>);
        factory.Register(ServerPacketType.SetHullStatus, Create<ServerSetHullStatusPacket>);
        factory.Register(ServerPacketType.SendComm, Create<ServerSendCommPacket>);
        factory.Register(ServerPacketType.UseItem, Create<ServerUseItemPacket>);
        factory.Register(ServerPacketType.ScanNotify, Create<ServerScanNotifyPacket>);
        factory.Register(ServerPacketType.PlayerList, Create<ServerPlayerListPacket>);
        factory.Register(ServerPacketType.RemoteObjectCargoUpdate, Create<ServerRemoteObjectCargoUpdatePacket>);
        factory.Register(ServerPacketType.MiscellaneousObjectUpdate, Create<ServerMiscellaneousObjectUpdatePacket>);
        factory.Register(ServerPacketType.FormationUpdate, Create<ServerFormationUpdatePacket>);
        factory.Register(ServerPacketType.ObjectCargoUpdate, Create<ServerObjectCargoUpdatePacket>);
        factory.Register(ServerPacketType.SendNeuroNetMessage, Create<ServerSendNeuroNetMessagePacket>);
        factory.Register(ServerPacketType.SetMusic, Create<ServerSetMusicPacket>);
        factory.Register(ServerPacketType.CancelMusic, Create<ServerCancelMusicPacket>);
        factory.Register(ServerPacketType.PlaySoundEffect, Create<ServerPlaySoundEffectPacket>);
    }

    public static void RegisterClientPackets(PacketFactory factory)
    {
        factory.Register(ClientPacketType.RequestChangeCash, Create<ClientRequestChangeCashPacket>);
        factory.Register(ClientPacketType.RequestSetCash, Create<ClientRequestSetCashPacket>);
        factory.Register(ClientPacketType.RequestRemoveItem, Create<ClientRequestRemoveItemPacket>);
        factory.Register(ClientPacketType.RequestModifyItem, Create<ClientRequestModifyItemPacket>);
        factory.Register(ClientPacketType.RequestAddItem, Create<ClientRequestAddItemPacket>);
        factory.Register(ClientPacketType.RequestShipArchetype, Create<ClientRequestShipArchetypePacket>);
        factory.Register(ClientPacketType.RequestEquipment, Create<ClientRequestEquipmentPacket>);
        factory.Register(ClientPacketType.MunitionCollision, Create<ClientMunitionCollisionPacket>);
        factory.Register(ClientPacketType.BadlandsObjectCollision, Create<ClientBadlandsObjectCollisionPacket>);
        factory.Register(ClientPacketType.ObjectCollision, Create<ClientObjectCollisionPacket>);
        factory.Register(ClientPacketType.RequestEvent, Create<ClientRequestEventPacket>);
        factory.Register(ClientPacketType.RequestCancel, Create<ClientRequestCancelPacket>);
        factory.Register(ClientPacketType.CargoScan, Create<ClientCargoScanPacket>);
        factory.Register(ClientPacketType.RequestLaunch, Create<ClientRequestLaunchPacket>);
        factory.Register(ClientPacketType.RequestCharacterInfo, Create<ClientRequestCharacterInfoPacket>);
        factory.Register(ClientPacketType.SkipAutosave, Create<ClientSkipAutosavePacket>);
        factory.Register(ClientPacketType.SelectCharacter, Create<ClientSelectCharacterPacket>);
        factory.Register(ClientPacketType.CommComplete, Create<ClientCommCompletePacket>);
        factory.Register(ClientPacketType.CreateNewCharacter, Create<ClientCreateNewCharacterPacket>);
        factory.Register(ClientPacketType.DestroyCharacter, Create<ClientDestroyCharacterPacket>);
        factory.Register(ClientPacketType.Login, Create<ClientLoginPacket>);
        factory.Register(ClientPacketType.EnterBase, Create<ClientEnterBasePacket>);
        factory.Register(ClientPacketType.RequestBaseInfo, Create<ClientRequestBaseInfoPacket>);
        factory.Register(ClientPacketType.RequestLocationInfo, Create<ClientRequestLocationInfoPacket>);
        factory.Register(ClientPacketType.SystemSwitchOutComplete, Create<ClientSystemSwitchOutCompletePacket>);
        factory.Register(ClientPacketType.ExitBase, Create<ClientExitBasePacket>);
        factory.Register(ClientPacketType.EnterLocation, Create<ClientEnterLocationPacket>);
        factory.Register(ClientPacketType.ExitLocation, Create<ClientExitLocationPacket>);
        factory.Register(ClientPacketType.RequestCreateShip, Create<ClientRequestCreateShipPacket>);
        factory.Register(ClientPacketType.RtcDone, Create<ClientRtcDonePacket>);
        factory.Register(ClientPacketType.AbortMission, Create<ClientAbortMissionPacket>);
        factory.Register(ClientPacketType.LaunchComplete, Create<ClientLaunchCompletePacket>);
        factory.Register(ClientPacketType.JumpInComplete, Create<ClientJumpInCompletePacket>);
        factory.Register(ClientPacketType.Hail, Create<ClientHailPacket>);
        factory.Register(ClientPacketType.GameflowSelectObject, Create<ClientGameflowSelectObjectPacket>);
        factory.Register(ClientPacketType.SaveGame, Create<ClientSaveGamePacket>);
        factory.Register(ClientPacketType.MineAsteroid, Create<ClientMineAsteroidPacket>);
        factory.Register(ClientPacketType.MissionResponse, Create<ClientMissionResponsePacket>);
        factory.Register(ClientPacketType.Dock, Create<ClientDockPacket>);
        factory.Register(ClientPacketType.SetManeuver, Create<ClientSetManeuverPacket>);
        factory.Register(ClientPacketType.RequestCollisionGroups, Create<ClientRequestCollisionGroupsPacket>);
        factory.Register(ClientPacketType.RequestHullStatus, Create<ClientRequestHullStatusPacket>);
        factory.Register(ClientPacketType.RequestUseItem, Create<ClientRequestUseItemPacket>);
        factory.Register(ClientPacketType.RequestInvincibility, Create<ClientRequestInvincibilityPacket>);
        factory.Register(ClientPacketType.MissionSaveB, Create<ClientMissionSaveBPacket>);
        factory.Register(ClientPacketType.RequestDifficultyScale, Create<ClientRequestDifficultyScalePacket>);
    }

    public static void RegisterCommonPackets(PacketFactory factory)
    {
        factory.Register(CommonPacketType.FireWeapon, Create<CommonFireWeaponPacket>);
        factory.Register(CommonPacketType.UpdateObject, Create<CommonUpdateObjectPacket>);
        factory.Register(CommonPacketType.ChatMessage, Create<CommonChatMessagePacket>);
        factory.Register(CommonPacketType.ActivateEquipment, Create<CommonActivateEquipmentPacket>);
        factory.Register(CommonPacketType.SetTarget, Create<CommonSetTargetPacket>);
        factory.Register(CommonPacketType.ActivateCruise, Create<CommonActivateCruisePacket>);
        factory.Register(CommonPacketType.ActivateThrusters, Create<CommonActivateThrustersPacket>);
        factory.Register(CommonPacketType.GoTradelane, Create<CommonGoTradelanePacket>);
        factory.Register(CommonPacketType.StopTradelane, Create<CommonStopTradelanePacket>);
        factory.Register(CommonPacketType.SetWeaponGroup, Create<CommonSetWeaponGroupPacket>);
        factory.Register(CommonPacketType.PlayerTrade, Create<CommonPlayerTradePacket>);
        factory.Register(CommonPacketType.SetVisitedState, Create<CommonSetVisitedStatePacket>);
        factory.Register(CommonPacketType.JettisonCargo, Create<CommonJettisonCargoPacket>);
        factory.Register(CommonPacketType.RequestBestPath, Create<CommonRequestBestPathPacket>);
        factory.Register(CommonPacketType.RequestPlayerStats, Create<CommonRequestPlayerStatsPacket>);
        factory.Register(CommonPacketType.PopUpDialog, Create<CommonPopUpDialogPacket>);
        factory.Register(CommonPacketType.RequestGroupPositions, Create<CommonRequestGroupPositionsPacket>);
        factory.Register(CommonPacketType.SetMissionLog, Create<CommonSetMissionLogPacket>);
        factory.Register(CommonPacketType.RequestRankLevel, Create<CommonRequestRankLevelPacket>);
        factory.Register(CommonPacketType.SetInterfaceState, Create<CommonSetInterfaceStatePacket>);
        factory.Register(CommonPacketType.TractorObjects, Create<CommonTractorObjectsPacket>);
    }
}
