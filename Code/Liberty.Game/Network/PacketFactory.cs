using System;
using System.Collections.Generic;

namespace Liberty.Game.Network;

public class PacketFactory
{
    private readonly Dictionary<PacketType, Func<Packet>> _createFunctions = new();

    public void Release(ref PacketFactory? moduleFactory)
    {
        if (moduleFactory == this)
        {
            moduleFactory = null;
        }
    }

    public void Register(PacketType type, Func<Packet> create)
    {
        _createFunctions.TryAdd(type, create);
    }

    public Packet? CreatePacket(PacketDirection direction, uint message)
    {
        return _createFunctions.TryGetValue(Packet.MakeType((PacketDirection)((uint)direction & ushort.MaxValue), message & ushort.MaxValue), out Func<Packet>? create)
            ? create()
            : null;
    }

    public static Packet Create<T>() where T : Packet, new()
    {
        return new T();
    }

    public static T? NewPacket<T>(PacketFactory? factory, PacketType type) where T : Packet
    {
        return (T?)(factory ?? throw new InvalidOperationException("There is no packet factory.")).CreatePacket((PacketDirection)((uint)type >> Packet.DirectionShift), (uint)type & ushort.MaxValue);
    }

    public static PacketFactory GetOrCreate(ref PacketFactory? moduleFactory)
    {
        return moduleFactory ??= new PacketFactory();
    }

    public static void RegisterServerPackets(PacketFactory factory)
    {
        factory.Register(PacketType.ConnectResponse, Create<ServerConnectResponsePacket>);
        factory.Register(PacketType.LoginResponse, Create<LoginResponsePacket>);
        factory.Register(PacketType.DamageObject, Create<ServerDamageObjectPacket>);
        factory.Register(PacketType.DestroyObject, Create<DestroyObjectPacket>);
        factory.Register(PacketType.CreateShip, Create<ServerCreateShipPacket>);
        factory.Register(PacketType.RequestReturned, Create<ServerRequestReturnedPacket>);
        factory.Register(PacketType.CharacterInfo, Create<ServerCharacterInfoPacket>);
        factory.Register(PacketType.Launch, Create<LaunchPacket>);
        factory.Register(PacketType.CharacterSelectVerified, Create<CharacterSelectVerifiedPacket>);
        factory.Register(PacketType.ActivateObject, Create<ActivateObjectPacket>);
        factory.Register(PacketType.Land, Create<LandPacket>);
        factory.Register(PacketType.GameflowCompleteNewsBroadcastList, Create<ServerGameflowCompleteNewsBroadcastListPacket>);
        factory.Register(PacketType.GameflowCompleteMissionComputerList, Create<ServerGameflowCompleteMissionComputerListPacket>);
        factory.Register(PacketType.GameflowCompleteCharacterList, Create<ServerGameflowCompleteCharacterListPacket>);
        factory.Register(PacketType.GameflowCompleteScriptBehaviorList, Create<ServerGameflowCompleteScriptBehaviorListPacket>);
        factory.Register(PacketType.GameflowCompleteAmbientScriptList, Create<ServerGameflowCompleteAmbientScriptListPacket>);
        factory.Register(PacketType.SystemSwitchOut, Create<SystemSwitchOutPacket>);
        factory.Register(PacketType.SystemSwitchIn, Create<SystemSwitchInPacket>);
        factory.Register(PacketType.SetShipArchetype, Create<ServerSetShipArchetypePacket>);
        factory.Register(PacketType.SetEquipment, Create<ServerSetEquipmentPacket>);
        factory.Register(PacketType.RequestCreateShipResponse, Create<ServerRequestCreateShipResponsePacket>);
        factory.Register(PacketType.SetStartRoom, Create<ServerSetStartRoomPacket>);
        factory.Register(PacketType.GameflowDestroyCharacter, Create<ServerGameflowDestroyCharacterPacket>);
        factory.Register(PacketType.GameflowDestroyNewsBroadcast, Create<ServerGameflowDestroyNewsBroadcastPacket>);
        factory.Register(PacketType.GameflowDestroyMissionComputer, Create<ServerGameflowDestroyMissionComputerPacket>);
        factory.Register(PacketType.GameflowDestroyScriptBehavior, Create<ServerGameflowDestroyScriptBehaviorPacket>);
        factory.Register(PacketType.GameflowDestroyAmbientScript, Create<ServerGameflowDestroyAmbientScriptPacket>);
        factory.Register(PacketType.GameflowScriptBehavior, Create<ServerGameflowScriptBehaviorPacket>);
        factory.Register(PacketType.GameflowUpdateAmbientScript, Create<ServerGameflowUpdateAmbientScriptPacket>);
        factory.Register(PacketType.MissionSaveA, Create<ServerMissionSaveAPacket>);
        factory.Register(PacketType.GameflowUpdateMissionComputer, Create<ServerGameflowUpdateMissionComputerPacket>);
        factory.Register(PacketType.GameflowUpdateNewsBroadcast, Create<ServerGameflowUpdateNewsBroadcastPacket>);
        factory.Register(PacketType.GameflowMissionVendorAcceptance, Create<ServerGameflowMissionVendorAcceptancePacket>);
        factory.Register(PacketType.GameflowMissionVendorWhyEmpty, Create<ServerGameflowMissionVendorWhyEmptyPacket>);
        factory.Register(PacketType.GameflowUpdateCharacter, Create<ServerGameflowUpdateCharacterPacket>);
        factory.Register(PacketType.CreateLoot, Create<ServerCreateLootPacket>);
        factory.Register(PacketType.SetReputation, Create<ServerSetReputationPacket>);
        factory.Register(PacketType.CreateMine, Create<CreateMinePacket>);
        factory.Register(PacketType.CreateCountermeasure, () => new CreateMinePacket { Type = PacketType.CreateCountermeasure });
        factory.Register(PacketType.ExplodeAsteroidMine, Create<ExplodeAsteroidMinePacket>);
        factory.Register(PacketType.LoadHint, Create<ServerLoadHintPacket>);
        factory.Register(PacketType.SetDirective, Create<SetDirectivePacket>);
        factory.Register(PacketType.CreateGuided, Create<CreateGuidedPacket>);
        factory.Register(PacketType.ItemTractored, Create<ItemTractoredPacket>);
        factory.Register(PacketType.SetRemoveItem, Create<ServerSetRemoveItemPacket>);
        factory.Register(PacketType.SetAddItem, Create<ServerSetAddItemPacket>);
        factory.Register(PacketType.SetCash, Create<ServerSetCashPacket>);
        factory.Register(PacketType.RequestSpaceScript, Create<RequestSpaceScriptPacket>);
        factory.Register(PacketType.SetMissionObjectiveState, Create<SetMissionObjectiveStatePacket>);
        factory.Register(PacketType.MarkObject, Create<ServerMarkObjectPacket>);
        factory.Register(PacketType.SetMissionObjectives, Create<SetMissionObjectivesPacket>);
        factory.Register(PacketType.SetCamera, Create<SetCameraPacket>);
        factory.Register(PacketType.RevertCamera, Create<ServerRevertCameraPacket>);
        factory.Register(PacketType.SetMissionMessage, Create<SetMissionMessagePacket>);
        factory.Register(PacketType.BurnFuse, Create<BurnFusePacket>);
        factory.Register(PacketType.CreateSolar, Create<ServerCreateSolarPacket>);
        factory.Register(PacketType.SetCollisionGroups, Create<ServerSetCollisionGroupsPacket>);
        factory.Register(PacketType.SetHullStatus, Create<ServerSetHullStatusPacket>);
        factory.Register(PacketType.SendComm, Create<ServerSendCommPacket>);
        factory.Register(PacketType.UseItem, Create<UseItemPacket>);
        factory.Register(PacketType.ScanNotify, Create<ServerScanNotifyPacket>);
        factory.Register(PacketType.PlayerList, Create<ServerPlayerListPacket>);
        factory.Register(PacketType.RemoteObjectCargoUpdate, Create<ServerRemoteObjectCargoUpdatePacket>);
        factory.Register(PacketType.MiscellaneousObjectUpdate, Create<ServerMiscellaneousObjectUpdatePacket>);
        factory.Register(PacketType.FormationUpdate, Create<ServerFormationUpdatePacket>);
        factory.Register(PacketType.ObjectCargoUpdate, Create<ServerObjectCargoUpdatePacket>);
        factory.Register(PacketType.SendNeuroNetMessage, Create<ServerSendNeuroNetMessagePacket>);
        factory.Register(PacketType.SetMusic, Create<ServerSetMusicPacket>);
        factory.Register(PacketType.CancelMusic, Create<ServerCancelMusicPacket>);
        factory.Register(PacketType.PlaySoundEffect, Create<ServerPlaySoundEffectPacket>);
    }

    public static void RegisterClientPackets(PacketFactory factory)
    {
        factory.Register(PacketType.RequestChangeCash, Create<ClientRequestChangeCashPacket>);
        factory.Register(PacketType.RequestSetCash, Create<ClientRequestSetCashPacket>);
        factory.Register(PacketType.RequestRemoveItem, Create<ClientRequestRemoveItemPacket>);
        factory.Register(PacketType.RequestModifyItem, Create<ClientRequestModifyItemPacket>);
        factory.Register(PacketType.RequestAddItem, Create<ClientRequestAddItemPacket>);
        factory.Register(PacketType.RequestShipArchetype, Create<ClientRequestShipArchetypePacket>);
        factory.Register(PacketType.RequestEquipment, Create<ClientRequestEquipmentPacket>);
        factory.Register(PacketType.MunitionCollision, Create<ClientMunitionCollisionPacket>);
        factory.Register(PacketType.BadlandsObjectCollision, Create<ClientBadlandsObjectCollisionPacket>);
        factory.Register(PacketType.ObjectCollision, Create<ClientObjectCollisionPacket>);
        factory.Register(PacketType.RequestEvent, Create<ClientRequestEventPacket>);
        factory.Register(PacketType.RequestCancel, Create<ClientRequestCancelPacket>);
        factory.Register(PacketType.CargoScan, Create<ClientCargoScanPacket>);
        factory.Register(PacketType.RequestLaunch, Create<ClientRequestLaunchPacket>);
        factory.Register(PacketType.RequestCharacterInfo, Create<ClientRequestCharacterInfoPacket>);
        factory.Register(PacketType.SkipAutosave, Create<ClientSkipAutosavePacket>);
        factory.Register(PacketType.SelectCharacter, Create<ClientSelectCharacterPacket>);
        factory.Register(PacketType.CommComplete, Create<ClientCommCompletePacket>);
        factory.Register(PacketType.CreateNewCharacter, Create<ClientCreateNewCharacterPacket>);
        factory.Register(PacketType.DestroyCharacter, Create<ClientDestroyCharacterPacket>);
        factory.Register(PacketType.Login, Create<ClientLoginPacket>);
        factory.Register(PacketType.EnterBase, Create<ClientEnterBasePacket>);
        factory.Register(PacketType.RequestBaseInfo, Create<ClientRequestBaseInfoPacket>);
        factory.Register(PacketType.RequestLocationInfo, Create<ClientRequestLocationInfoPacket>);
        factory.Register(PacketType.SystemSwitchOutComplete, Create<ClientSystemSwitchOutCompletePacket>);
        factory.Register(PacketType.ExitBase, Create<ClientExitBasePacket>);
        factory.Register(PacketType.EnterLocation, Create<ClientEnterLocationPacket>);
        factory.Register(PacketType.ExitLocation, Create<ClientExitLocationPacket>);
        factory.Register(PacketType.RequestCreateShip, Create<ClientRequestCreateShipPacket>);
        factory.Register(PacketType.RtcDone, Create<ClientRtcDonePacket>);
        factory.Register(PacketType.AbortMission, Create<ClientAbortMissionPacket>);
        factory.Register(PacketType.LaunchComplete, Create<ClientLaunchCompletePacket>);
        factory.Register(PacketType.JumpInComplete, Create<ClientJumpInCompletePacket>);
        factory.Register(PacketType.Hail, Create<ClientHailPacket>);
        factory.Register(PacketType.GameflowSelectObject, Create<ClientGameflowSelectObjectPacket>);
        factory.Register(PacketType.SaveGame, Create<ClientSaveGamePacket>);
        factory.Register(PacketType.MineAsteroid, Create<ClientMineAsteroidPacket>);
        factory.Register(PacketType.MissionResponse, Create<ClientMissionResponsePacket>);
        factory.Register(PacketType.Dock, Create<ClientDockPacket>);
        factory.Register(PacketType.SetManeuver, Create<ClientSetManeuverPacket>);
        factory.Register(PacketType.RequestCollisionGroups, Create<ClientRequestCollisionGroupsPacket>);
        factory.Register(PacketType.RequestHullStatus, Create<ClientRequestHullStatusPacket>);
        factory.Register(PacketType.RequestUseItem, Create<ClientRequestUseItemPacket>);
        factory.Register(PacketType.RequestInvincibility, Create<ClientRequestInvincibilityPacket>);
        factory.Register(PacketType.MissionSaveB, Create<ClientMissionSaveBPacket>);
        factory.Register(PacketType.RequestDifficultyScale, Create<ClientRequestDifficultyScalePacket>);
    }

    public static void RegisterCommonPackets(PacketFactory factory)
    {
        factory.Register(PacketType.FireWeapon, Create<CommonFireWeaponPacket>);
        factory.Register(PacketType.UpdateObject, Create<CommonUpdateObjectPacket>);
        factory.Register(PacketType.ChatMessage, Create<CommonChatMessagePacket>);
        factory.Register(PacketType.ActivateEquipment, Create<CommonActivateEquipmentPacket>);
        factory.Register(PacketType.SetTarget, Create<CommonSetTargetPacket>);
        factory.Register(PacketType.ActivateCruise, Create<CommonActivateCruisePacket>);
        factory.Register(PacketType.ActivateThrusters, Create<CommonActivateThrustersPacket>);
        factory.Register(PacketType.GoTradelane, Create<CommonGoTradelanePacket>);
        factory.Register(PacketType.StopTradelane, Create<CommonStopTradelanePacket>);
        factory.Register(PacketType.SetWeaponGroup, Create<CommonSetWeaponGroupPacket>);
        factory.Register(PacketType.PlayerTrade, Create<CommonPlayerTradePacket>);
        factory.Register(PacketType.SetVisitedState, Create<CommonSetVisitedStatePacket>);
        factory.Register(PacketType.JettisonCargo, Create<CommonJettisonCargoPacket>);
        factory.Register(PacketType.RequestBestPath, Create<CommonRequestBestPathPacket>);
        factory.Register(PacketType.RequestPlayerStats, Create<CommonRequestPlayerStatsPacket>);
        factory.Register(PacketType.PopUpDialog, Create<CommonPopUpDialogPacket>);
        factory.Register(PacketType.RequestGroupPositions, Create<CommonRequestGroupPositionsPacket>);
        factory.Register(PacketType.SetMissionLog, Create<CommonSetMissionLogPacket>);
        factory.Register(PacketType.RequestRankLevel, Create<CommonRequestRankLevelPacket>);
        factory.Register(PacketType.SetInterfaceState, Create<CommonSetInterfaceStatePacket>);
        factory.Register(PacketType.TractorObjects, Create<CommonTractorObjectsPacket>);
    }
}
