use crate::network::ClientAbortMissionPacket;
use crate::network::ClientBadlandsObjectCollisionPacket;
use crate::network::ClientBuyGoodPacket;
use crate::network::ClientCargoScanPacket;
use crate::network::ClientCommCompletePacket;
use crate::network::ClientCreateNewCharacterPacket;
use crate::network::ClientDestroyCharacterPacket;
use crate::network::ClientDockPacket;
use crate::network::ClientEnterBasePacket;
use crate::network::ClientEnterLocationPacket;
use crate::network::ClientExitBasePacket;
use crate::network::ClientExitLocationPacket;
use crate::network::ClientGameflowSelectObjectPacket;
use crate::network::ClientHailPacket;
use crate::network::ClientJumpInCompletePacket;
use crate::network::ClientLaunchCompletePacket;
use crate::network::ClientLoginPacket;
use crate::network::ClientMineAsteroidPacket;
use crate::network::ClientMissionResponsePacket;
use crate::network::ClientMissionSaveBPacket;
use crate::network::ClientMountItemPacket;
use crate::network::ClientMunitionCollisionPacket;
use crate::network::ClientObjectCollisionPacket;
use crate::network::ClientRepairPacket;
use crate::network::ClientRequestBaseInfoPacket;
use crate::network::ClientRequestCancelPacket;
use crate::network::ClientRequestChangeCashPacket;
use crate::network::ClientRequestCharacterInfoPacket;
use crate::network::ClientRequestCollisionGroupsPacket;
use crate::network::ClientRequestCreateShipPacket;
use crate::network::ClientRequestDifficultyScalePacket;
use crate::network::ClientRequestEquipmentPacket;
use crate::network::ClientRequestEventPacket;
use crate::network::ClientRequestHullStatusPacket;
use crate::network::ClientRequestInvincibilityPacket;
use crate::network::ClientRequestLaunchPacket;
use crate::network::ClientRequestLocationInfoPacket;
use crate::network::ClientRequestSetCashPacket;
use crate::network::ClientRequestShipArchetypePacket;
use crate::network::ClientRequestUseItemPacket;
use crate::network::ClientRtcDonePacket;
use crate::network::ClientSaveGamePacket;
use crate::network::ClientSelectCharacterPacket;
use crate::network::ClientSellGoodPacket;
use crate::network::ClientSetManeuverPacket;
use crate::network::ClientSkipAutosavePacket;
use crate::network::ClientSystemSwitchOutCompletePacket;
use crate::network::ClientUnmountItemPacket;
use crate::network::CommonActivateCruisePacket;
use crate::network::CommonActivateEquipmentPacket;
use crate::network::CommonActivateThrustersPacket;
use crate::network::CommonChatMessagePacket;
use crate::network::CommonFireWeaponPacket;
use crate::network::CommonGoTradelanePacket;
use crate::network::CommonJettisonCargoPacket;
use crate::network::CommonPlayerTradePacket;
use crate::network::CommonPopUpDialogPacket;
use crate::network::CommonRequestBestPathPacket;
use crate::network::CommonRequestGroupPositionsPacket;
use crate::network::CommonRequestPlayerStatsPacket;
use crate::network::CommonRequestRankLevelPacket;
use crate::network::CommonSetInterfaceStatePacket;
use crate::network::CommonSetMissionLogPacket;
use crate::network::CommonSetTargetPacket;
use crate::network::CommonSetVisitedStatePacket;
use crate::network::CommonSetWeaponGroupPacket;
use crate::network::CommonStopTradelanePacket;
use crate::network::CommonTractorObjectsPacket;
use crate::network::CommonUpdateObjectPacket;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketDirection;
use crate::network::PacketType;
use crate::network::ServerCancelMusicPacket;
use crate::network::ServerCharacterInfoPacket;
use crate::network::ServerConnectResponsePacket;
use crate::network::ServerCreateLootPacket;
use crate::network::ServerCreateShipPacket;
use crate::network::ServerCreateSolarPacket;
use crate::network::ServerDamageObjectPacket;
use crate::network::ServerFormationUpdatePacket;
use crate::network::ServerGameflowCompleteAmbientScriptListPacket;
use crate::network::ServerGameflowCompleteCharacterListPacket;
use crate::network::ServerGameflowCompleteMissionComputerListPacket;
use crate::network::ServerGameflowCompleteNewsBroadcastListPacket;
use crate::network::ServerGameflowCompleteScriptBehaviorListPacket;
use crate::network::ServerGameflowDestroyAmbientScriptPacket;
use crate::network::ServerGameflowDestroyCharacterPacket;
use crate::network::ServerGameflowDestroyMissionComputerPacket;
use crate::network::ServerGameflowDestroyNewsBroadcastPacket;
use crate::network::ServerGameflowDestroyScriptBehaviorPacket;
use crate::network::ServerGameflowMissionVendorAcceptancePacket;
use crate::network::ServerGameflowMissionVendorWhyEmptyPacket;
use crate::network::ServerGameflowScriptBehaviorPacket;
use crate::network::ServerGameflowUpdateAmbientScriptPacket;
use crate::network::ServerGameflowUpdateCharacterPacket;
use crate::network::ServerGameflowUpdateMissionComputerPacket;
use crate::network::ServerGameflowUpdateNewsBroadcastPacket;
use crate::network::ServerLoadHintPacket;
use crate::network::ServerMarkObjectPacket;
use crate::network::ServerMiscellaneousObjectUpdatePacket;
use crate::network::ServerMissionSaveAPacket;
use crate::network::ServerObjectCargoUpdatePacket;
use crate::network::ServerPlaySoundEffectPacket;
use crate::network::ServerPlayerListPacket;
use crate::network::ServerRemoteObjectCargoUpdatePacket;
use crate::network::ServerRequestCreateShipResponsePacket;
use crate::network::ServerRequestReturnedPacket;
use crate::network::ServerRevertCameraPacket;
use crate::network::ServerScanNotifyPacket;
use crate::network::ServerSendCommPacket;
use crate::network::ServerSendNeuroNetMessagePacket;
use crate::network::ServerSetAddItemPacket;
use crate::network::ServerSetCashPacket;
use crate::network::ServerSetCollisionGroupsPacket;
use crate::network::ServerSetEquipmentPacket;
use crate::network::ServerSetHullStatusPacket;
use crate::network::ServerSetManeuversPacket;
use crate::network::ServerSetMusicPacket;
use crate::network::ServerSetRemoveItemPacket;
use crate::network::ServerSetReputationPacket;
use crate::network::ServerSetShipArchetypePacket;
use crate::network::ServerSetStartRoomPacket;
use crate::network::ServerTimePacket;
use crate::server::ActivateObjectPacket;
use crate::server::BurnFusePacket;
use crate::server::CharacterSelectVerifiedPacket;
use crate::server::CreateGuidedPacket;
use crate::server::CreateMinePacket;
use crate::server::DestroyObjectPacket;
use crate::server::ExplodeAsteroidMinePacket;
use crate::server::ItemTractoredPacket;
use crate::server::LandPacket;
use crate::server::LaunchPacket;
use crate::server::LoginResponsePacket;
use crate::server::RequestSpaceScriptPacket;
use crate::server::SetCameraPacket;
use crate::server::SetDirectivePacket;
use crate::server::SetMissionMessagePacket;
use crate::server::SetMissionObjectiveStatePacket;
use crate::server::SetMissionObjectivesPacket;
use crate::server::SystemSwitchInPacket;
use crate::server::SystemSwitchOutPacket;
use crate::server::UseItemPacket;
use indexmap::IndexMap;
use std::any::Any;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub type PacketCreateFunction = Rc<dyn Fn() -> Rc<dyn Packet>>;

#[derive(Default)]
pub struct PacketFactory {
    pub this: Weak<Self>,
    create_functions: RefCell<IndexMap<PacketType, PacketCreateFunction>>,
}

impl PacketFactory {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            create_functions: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn release(&self, module_factory: &mut Option<Rc<PacketFactory>>) {
        if module_factory
            .as_ref()
            .is_some_and(|factory| std::ptr::eq(Rc::as_ptr(factory), self))
        {
            *module_factory = None;
        }
    }
    pub fn register(&self, r#type: PacketType, create: PacketCreateFunction) {
        self.create_functions
            .borrow_mut()
            .entry(r#type)
            .or_insert(create);
    }
    pub fn create_packet(
        &self,
        direction: PacketDirection,
        message: u32,
    ) -> Option<Rc<dyn Packet>> {
        let create = self
            .create_functions
            .borrow()
            .get(&PacketBase::make_type(
                PacketDirection(direction.0 & u16::MAX as u32),
                message & u16::MAX as u32,
            ))
            .cloned();
        create.map(|create| create())
    }
    pub fn create<T: Packet>(new: fn() -> Rc<T>) -> PacketCreateFunction {
        Rc::new(move || new() as Rc<dyn Packet>)
    }
    pub fn new_packet<T: Packet>(
        factory: Option<&Rc<PacketFactory>>,
        r#type: PacketType,
    ) -> Option<Rc<T>> {
        let factory = factory.unwrap_or_else(|| panic!("There is no packet factory."));
        let packet = factory.create_packet(
            PacketDirection(r#type.0 >> PacketBase::DIRECTION_SHIFT),
            r#type.0 & u16::MAX as u32,
        )?;
        match (packet as Rc<dyn Any>).downcast::<T>() {
            Ok(packet) => Some(packet),
            Err(_) => panic!(
                "Unable to cast the packet to {}.",
                std::any::type_name::<T>()
            ),
        }
    }
    pub fn get_or_create(module_factory: &mut Option<Rc<PacketFactory>>) -> Rc<PacketFactory> {
        module_factory
            .get_or_insert_with(PacketFactory::new)
            .clone()
    }
    pub fn register_server_packets(factory: &Rc<PacketFactory>) {
        factory.register(
            PacketType::ConnectResponse,
            Self::create(ServerConnectResponsePacket::new),
        );
        factory.register(
            PacketType::LoginResponse,
            Self::create(LoginResponsePacket::new),
        );
        factory.register(
            PacketType::DamageObject,
            Self::create(ServerDamageObjectPacket::new),
        );
        factory.register(
            PacketType::DestroyObject,
            Self::create(DestroyObjectPacket::new),
        );
        factory.register(
            PacketType::CreateShip,
            Self::create(ServerCreateShipPacket::new),
        );
        factory.register(
            PacketType::RequestReturned,
            Self::create(ServerRequestReturnedPacket::new),
        );
        factory.register(
            PacketType::CharacterInfo,
            Self::create(ServerCharacterInfoPacket::new),
        );
        factory.register(PacketType::Launch, Self::create(LaunchPacket::new));
        factory.register(
            PacketType::CharacterSelectVerified,
            Self::create(CharacterSelectVerifiedPacket::new),
        );
        factory.register(
            PacketType::ActivateObject,
            Self::create(ActivateObjectPacket::new),
        );
        factory.register(PacketType::Land, Self::create(LandPacket::new));
        factory.register(
            PacketType::GameflowCompleteNewsBroadcastList,
            Self::create(ServerGameflowCompleteNewsBroadcastListPacket::new),
        );
        factory.register(
            PacketType::GameflowCompleteMissionComputerList,
            Self::create(ServerGameflowCompleteMissionComputerListPacket::new),
        );
        factory.register(
            PacketType::GameflowCompleteCharacterList,
            Self::create(ServerGameflowCompleteCharacterListPacket::new),
        );
        factory.register(
            PacketType::GameflowCompleteScriptBehaviorList,
            Self::create(ServerGameflowCompleteScriptBehaviorListPacket::new),
        );
        factory.register(
            PacketType::GameflowCompleteAmbientScriptList,
            Self::create(ServerGameflowCompleteAmbientScriptListPacket::new),
        );
        factory.register(
            PacketType::SystemSwitchOut,
            Self::create(SystemSwitchOutPacket::new),
        );
        factory.register(
            PacketType::SystemSwitchIn,
            Self::create(SystemSwitchInPacket::new),
        );
        factory.register(
            PacketType::SetShipArchetype,
            Self::create(ServerSetShipArchetypePacket::new),
        );
        factory.register(
            PacketType::SetEquipment,
            Self::create(ServerSetEquipmentPacket::new),
        );
        factory.register(
            PacketType::RequestCreateShipResponse,
            Self::create(ServerRequestCreateShipResponsePacket::new),
        );
        factory.register(
            PacketType::SetStartRoom,
            Self::create(ServerSetStartRoomPacket::new),
        );
        factory.register(
            PacketType::GameflowDestroyCharacter,
            Self::create(ServerGameflowDestroyCharacterPacket::new),
        );
        factory.register(
            PacketType::GameflowDestroyNewsBroadcast,
            Self::create(ServerGameflowDestroyNewsBroadcastPacket::new),
        );
        factory.register(
            PacketType::GameflowDestroyMissionComputer,
            Self::create(ServerGameflowDestroyMissionComputerPacket::new),
        );
        factory.register(
            PacketType::GameflowDestroyScriptBehavior,
            Self::create(ServerGameflowDestroyScriptBehaviorPacket::new),
        );
        factory.register(
            PacketType::GameflowDestroyAmbientScript,
            Self::create(ServerGameflowDestroyAmbientScriptPacket::new),
        );
        factory.register(
            PacketType::GameflowScriptBehavior,
            Self::create(ServerGameflowScriptBehaviorPacket::new),
        );
        factory.register(
            PacketType::GameflowUpdateAmbientScript,
            Self::create(ServerGameflowUpdateAmbientScriptPacket::new),
        );
        factory.register(
            PacketType::MissionSaveA,
            Self::create(ServerMissionSaveAPacket::new),
        );
        factory.register(PacketType::ServerTime, Self::create(ServerTimePacket::new));
        factory.register(
            PacketType::SetManeuvers,
            Self::create(ServerSetManeuversPacket::new),
        );
        factory.register(
            PacketType::GameflowUpdateMissionComputer,
            Self::create(ServerGameflowUpdateMissionComputerPacket::new),
        );
        factory.register(
            PacketType::GameflowUpdateNewsBroadcast,
            Self::create(ServerGameflowUpdateNewsBroadcastPacket::new),
        );
        factory.register(
            PacketType::GameflowMissionVendorAcceptance,
            Self::create(ServerGameflowMissionVendorAcceptancePacket::new),
        );
        factory.register(
            PacketType::GameflowMissionVendorWhyEmpty,
            Self::create(ServerGameflowMissionVendorWhyEmptyPacket::new),
        );
        factory.register(
            PacketType::GameflowUpdateCharacter,
            Self::create(ServerGameflowUpdateCharacterPacket::new),
        );
        factory.register(
            PacketType::CreateLoot,
            Self::create(ServerCreateLootPacket::new),
        );
        factory.register(
            PacketType::SetReputation,
            Self::create(ServerSetReputationPacket::new),
        );
        factory.register(PacketType::CreateMine, Self::create(CreateMinePacket::new));
        factory.register(
            PacketType::CreateCountermeasure,
            Rc::new(|| {
                let packet = CreateMinePacket::new();
                packet.set_type(PacketType::CreateCountermeasure);
                packet as Rc<dyn Packet>
            }),
        );
        factory.register(
            PacketType::ExplodeAsteroidMine,
            Self::create(ExplodeAsteroidMinePacket::new),
        );
        factory.register(
            PacketType::LoadHint,
            Self::create(ServerLoadHintPacket::new),
        );
        factory.register(
            PacketType::SetDirective,
            Self::create(SetDirectivePacket::new),
        );
        factory.register(
            PacketType::CreateGuided,
            Self::create(CreateGuidedPacket::new),
        );
        factory.register(
            PacketType::ItemTractored,
            Self::create(ItemTractoredPacket::new),
        );
        factory.register(
            PacketType::SetRemoveItem,
            Self::create(ServerSetRemoveItemPacket::new),
        );
        factory.register(
            PacketType::SetAddItem,
            Self::create(ServerSetAddItemPacket::new),
        );
        factory.register(PacketType::SetCash, Self::create(ServerSetCashPacket::new));
        factory.register(
            PacketType::RequestSpaceScript,
            Self::create(RequestSpaceScriptPacket::new),
        );
        factory.register(
            PacketType::SetMissionObjectiveState,
            Self::create(SetMissionObjectiveStatePacket::new),
        );
        factory.register(
            PacketType::MarkObject,
            Self::create(ServerMarkObjectPacket::new),
        );
        factory.register(
            PacketType::SetMissionObjectives,
            Self::create(SetMissionObjectivesPacket::new),
        );
        factory.register(PacketType::SetCamera, Self::create(SetCameraPacket::new));
        factory.register(
            PacketType::RevertCamera,
            Self::create(ServerRevertCameraPacket::new),
        );
        factory.register(
            PacketType::SetMissionMessage,
            Self::create(SetMissionMessagePacket::new),
        );
        factory.register(PacketType::BurnFuse, Self::create(BurnFusePacket::new));
        factory.register(
            PacketType::CreateSolar,
            Self::create(ServerCreateSolarPacket::new),
        );
        factory.register(
            PacketType::SetCollisionGroups,
            Self::create(ServerSetCollisionGroupsPacket::new),
        );
        factory.register(
            PacketType::SetHullStatus,
            Self::create(ServerSetHullStatusPacket::new),
        );
        factory.register(
            PacketType::SendComm,
            Self::create(ServerSendCommPacket::new),
        );
        factory.register(PacketType::UseItem, Self::create(UseItemPacket::new));
        factory.register(
            PacketType::ScanNotify,
            Self::create(ServerScanNotifyPacket::new),
        );
        factory.register(
            PacketType::PlayerList,
            Self::create(ServerPlayerListPacket::new),
        );
        factory.register(
            PacketType::RemoteObjectCargoUpdate,
            Self::create(ServerRemoteObjectCargoUpdatePacket::new),
        );
        factory.register(
            PacketType::MiscellaneousObjectUpdate,
            Self::create(ServerMiscellaneousObjectUpdatePacket::new),
        );
        factory.register(
            PacketType::FormationUpdate,
            Self::create(ServerFormationUpdatePacket::new),
        );
        factory.register(
            PacketType::ObjectCargoUpdate,
            Self::create(ServerObjectCargoUpdatePacket::new),
        );
        factory.register(
            PacketType::SendNeuroNetMessage,
            Self::create(ServerSendNeuroNetMessagePacket::new),
        );
        factory.register(
            PacketType::SetMusic,
            Self::create(ServerSetMusicPacket::new),
        );
        factory.register(
            PacketType::CancelMusic,
            Self::create(ServerCancelMusicPacket::new),
        );
        factory.register(
            PacketType::PlaySoundEffect,
            Self::create(ServerPlaySoundEffectPacket::new),
        );
    }
    pub fn register_client_packets(factory: &Rc<PacketFactory>) {
        factory.register(
            PacketType::RequestChangeCash,
            Self::create(ClientRequestChangeCashPacket::new),
        );
        factory.register(
            PacketType::RequestSetCash,
            Self::create(ClientRequestSetCashPacket::new),
        );
        factory.register(
            PacketType::SellGood,
            Self::create(ClientSellGoodPacket::new),
        );
        factory.register(
            PacketType::MountItem,
            Self::create(ClientMountItemPacket::new),
        );
        factory.register(
            PacketType::UnmountItem,
            Self::create(ClientUnmountItemPacket::new),
        );
        factory.register(PacketType::Repair, Self::create(ClientRepairPacket::new));
        factory.register(PacketType::BuyGood, Self::create(ClientBuyGoodPacket::new));
        factory.register(
            PacketType::RequestShipArchetype,
            Self::create(ClientRequestShipArchetypePacket::new),
        );
        factory.register(
            PacketType::RequestEquipment,
            Self::create(ClientRequestEquipmentPacket::new),
        );
        factory.register(
            PacketType::MunitionCollision,
            Self::create(ClientMunitionCollisionPacket::new),
        );
        factory.register(
            PacketType::BadlandsObjectCollision,
            Self::create(ClientBadlandsObjectCollisionPacket::new),
        );
        factory.register(
            PacketType::ObjectCollision,
            Self::create(ClientObjectCollisionPacket::new),
        );
        factory.register(
            PacketType::RequestEvent,
            Self::create(ClientRequestEventPacket::new),
        );
        factory.register(
            PacketType::RequestCancel,
            Self::create(ClientRequestCancelPacket::new),
        );
        factory.register(
            PacketType::CargoScan,
            Self::create(ClientCargoScanPacket::new),
        );
        factory.register(
            PacketType::RequestLaunch,
            Self::create(ClientRequestLaunchPacket::new),
        );
        factory.register(
            PacketType::RequestCharacterInfo,
            Self::create(ClientRequestCharacterInfoPacket::new),
        );
        factory.register(
            PacketType::SkipAutosave,
            Self::create(ClientSkipAutosavePacket::new),
        );
        factory.register(
            PacketType::SelectCharacter,
            Self::create(ClientSelectCharacterPacket::new),
        );
        factory.register(
            PacketType::CommComplete,
            Self::create(ClientCommCompletePacket::new),
        );
        factory.register(
            PacketType::CreateNewCharacter,
            Self::create(ClientCreateNewCharacterPacket::new),
        );
        factory.register(
            PacketType::DestroyCharacter,
            Self::create(ClientDestroyCharacterPacket::new),
        );
        factory.register(PacketType::Login, Self::create(ClientLoginPacket::new));
        factory.register(
            PacketType::EnterBase,
            Self::create(ClientEnterBasePacket::new),
        );
        factory.register(
            PacketType::RequestBaseInfo,
            Self::create(ClientRequestBaseInfoPacket::new),
        );
        factory.register(
            PacketType::RequestLocationInfo,
            Self::create(ClientRequestLocationInfoPacket::new),
        );
        factory.register(
            PacketType::SystemSwitchOutComplete,
            Self::create(ClientSystemSwitchOutCompletePacket::new),
        );
        factory.register(
            PacketType::ExitBase,
            Self::create(ClientExitBasePacket::new),
        );
        factory.register(
            PacketType::EnterLocation,
            Self::create(ClientEnterLocationPacket::new),
        );
        factory.register(
            PacketType::ExitLocation,
            Self::create(ClientExitLocationPacket::new),
        );
        factory.register(
            PacketType::RequestCreateShip,
            Self::create(ClientRequestCreateShipPacket::new),
        );
        factory.register(PacketType::RtcDone, Self::create(ClientRtcDonePacket::new));
        #[cfg(feature = "testing")]
        factory.register(
            PacketType::TestCommand,
            Self::create(crate::network::ClientTestCommandPacket::new),
        );
        factory.register(
            PacketType::AbortMission,
            Self::create(ClientAbortMissionPacket::new),
        );
        factory.register(
            PacketType::LaunchComplete,
            Self::create(ClientLaunchCompletePacket::new),
        );
        factory.register(
            PacketType::JumpInComplete,
            Self::create(ClientJumpInCompletePacket::new),
        );
        factory.register(PacketType::Hail, Self::create(ClientHailPacket::new));
        factory.register(
            PacketType::GameflowSelectObject,
            Self::create(ClientGameflowSelectObjectPacket::new),
        );
        factory.register(
            PacketType::SaveGame,
            Self::create(ClientSaveGamePacket::new),
        );
        factory.register(
            PacketType::MineAsteroid,
            Self::create(ClientMineAsteroidPacket::new),
        );
        factory.register(
            PacketType::MissionResponse,
            Self::create(ClientMissionResponsePacket::new),
        );
        factory.register(PacketType::Dock, Self::create(ClientDockPacket::new));
        factory.register(
            PacketType::SetManeuver,
            Self::create(ClientSetManeuverPacket::new),
        );
        factory.register(
            PacketType::RequestCollisionGroups,
            Self::create(ClientRequestCollisionGroupsPacket::new),
        );
        factory.register(
            PacketType::RequestHullStatus,
            Self::create(ClientRequestHullStatusPacket::new),
        );
        factory.register(
            PacketType::RequestUseItem,
            Self::create(ClientRequestUseItemPacket::new),
        );
        factory.register(
            PacketType::RequestInvincibility,
            Self::create(ClientRequestInvincibilityPacket::new),
        );
        factory.register(
            PacketType::MissionSaveB,
            Self::create(ClientMissionSaveBPacket::new),
        );
        factory.register(
            PacketType::RequestDifficultyScale,
            Self::create(ClientRequestDifficultyScalePacket::new),
        );
    }
    pub fn register_common_packets(factory: &Rc<PacketFactory>) {
        factory.register(
            PacketType::FireWeapon,
            Self::create(CommonFireWeaponPacket::new),
        );
        factory.register(
            PacketType::UpdateObject,
            Self::create(CommonUpdateObjectPacket::new),
        );
        factory.register(
            PacketType::ChatMessage,
            Self::create(CommonChatMessagePacket::new),
        );
        factory.register(
            PacketType::ActivateEquipment,
            Self::create(CommonActivateEquipmentPacket::new),
        );
        factory.register(
            PacketType::SetTarget,
            Self::create(CommonSetTargetPacket::new),
        );
        factory.register(
            PacketType::ActivateCruise,
            Self::create(CommonActivateCruisePacket::new),
        );
        factory.register(
            PacketType::ActivateThrusters,
            Self::create(CommonActivateThrustersPacket::new),
        );
        factory.register(
            PacketType::GoTradelane,
            Self::create(CommonGoTradelanePacket::new),
        );
        factory.register(
            PacketType::StopTradelane,
            Self::create(CommonStopTradelanePacket::new),
        );
        factory.register(
            PacketType::SetWeaponGroup,
            Self::create(CommonSetWeaponGroupPacket::new),
        );
        factory.register(
            PacketType::PlayerTrade,
            Self::create(CommonPlayerTradePacket::new),
        );
        factory.register(
            PacketType::SetVisitedState,
            Self::create(CommonSetVisitedStatePacket::new),
        );
        factory.register(
            PacketType::JettisonCargo,
            Self::create(CommonJettisonCargoPacket::new),
        );
        factory.register(
            PacketType::RequestBestPath,
            Self::create(CommonRequestBestPathPacket::new),
        );
        factory.register(
            PacketType::RequestPlayerStats,
            Self::create(CommonRequestPlayerStatsPacket::new),
        );
        factory.register(
            PacketType::PopUpDialog,
            Self::create(CommonPopUpDialogPacket::new),
        );
        factory.register(
            PacketType::RequestGroupPositions,
            Self::create(CommonRequestGroupPositionsPacket::new),
        );
        factory.register(
            PacketType::SetMissionLog,
            Self::create(CommonSetMissionLogPacket::new),
        );
        factory.register(
            PacketType::RequestRankLevel,
            Self::create(CommonRequestRankLevelPacket::new),
        );
        factory.register(
            PacketType::SetInterfaceState,
            Self::create(CommonSetInterfaceStatePacket::new),
        );
        factory.register(
            PacketType::TractorObjects,
            Self::create(CommonTractorObjectsPacket::new),
        );
    }
}
