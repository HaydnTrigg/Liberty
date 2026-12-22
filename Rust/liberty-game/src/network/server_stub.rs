use crate::common::ArchetypeId;
use crate::common::BaseId;
use crate::common::CacheString;
use crate::common::CharacterId;
use crate::common::ClientId;
use crate::common::CollisionGroupState;
use crate::common::Costume;
use crate::common::DamageList;
use crate::common::EquipmentItem;
use crate::common::EquipmentItemList;
use crate::common::EquipmentItemVector;
use crate::common::FormationRequestResult;
use crate::common::FormattedText;
use crate::common::GameMode;
use crate::common::GoodId;
use crate::common::ItemRemoval;
use crate::common::ObjectId;
use crate::common::OfferResponseType;
use crate::common::ReputationGroupId;
use crate::common::ReputationVibe;
use crate::common::RoomId;
use crate::common::StringId;
use crate::common::SystemId;
use crate::network::ClientAbortMissionPacket;
use crate::network::ClientBadlandsObjectCollisionPacket;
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
use crate::network::ClientMunitionCollisionPacket;
use crate::network::ClientObjectCollisionPacket;
use crate::network::ClientRequestAddItemPacket;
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
use crate::network::ClientRequestModifyItemPacket;
use crate::network::ClientRequestRemoveItemPacket;
use crate::network::ClientRequestSetCashPacket;
use crate::network::ClientRequestShipArchetypePacket;
use crate::network::ClientRequestUseItemPacket;
use crate::network::ClientRtcDonePacket;
use crate::network::ClientSaveGamePacket;
use crate::network::ClientSelectCharacterPacket;
use crate::network::ClientSetManeuverPacket;
use crate::network::ClientSkipAutosavePacket;
use crate::network::ClientSystemSwitchOutCompletePacket;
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
use crate::network::CreateObjectPacket;
use crate::network::Packet;
use crate::network::PacketCostume;
use crate::network::PacketEquipItem;
use crate::network::PacketEquipList;
use crate::network::PacketFactory;
use crate::network::PacketQuaternion;
use crate::network::PacketType;
use crate::network::PacketVector;
use crate::network::PlayerListAction;
use crate::network::PlayerTradeEvent;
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
use crate::network::ServerScanNotifyPacket;
use crate::network::ServerSendCommPacket;
use crate::network::ServerSendNeuroNetMessagePacket;
use crate::network::ServerSetAddItemPacket;
use crate::network::ServerSetCashPacket;
use crate::network::ServerSetCollisionGroupsPacket;
use crate::network::ServerSetEquipmentPacket;
use crate::network::ServerSetHullStatusPacket;
use crate::network::ServerSetMusicPacket;
use crate::network::ServerSetRemoveItemPacket;
use crate::network::ServerSetReputationPacket;
use crate::network::ServerSetShipArchetypePacket;
use crate::network::ServerSetStartRoomPacket;
use crate::server::ActivateCruiseRequest;
use crate::server::ActivateEquipmentRequest;
use crate::server::ActivateObjectPacket;
use crate::server::ActivateThrustersRequest;
use crate::server::BadlandsCollisionInfo;
use crate::server::BestPath;
use crate::server::BurnFusePacket;
use crate::server::CharacterListPacket;
use crate::server::CharacterSelectVerifiedPacket;
use crate::server::CharacterSetCharacterInfo;
use crate::server::ChatId;
use crate::server::ClientAudioMusicSet;
use crate::server::CommMessage;
use crate::server::CommResult;
use crate::server::CreateGuidedPacket;
use crate::server::CreateLootItem;
use crate::server::CreateLootPacket;
use crate::server::CreateMinePacket;
use crate::server::DestroyObjectPacket;
use crate::server::DialogButton;
use crate::server::DockHostResponse;
use crate::server::EquippedObjectCreateInfo;
use crate::server::ExplodeAsteroidMinePacket;
use crate::server::FireWeaponRequest;
use crate::server::FixedField;
use crate::server::GoTradelaneRequest;
use crate::server::IChatClient;
use crate::server::IChatServer;
use crate::server::IClient;
use crate::server::IServer;
use crate::server::InterfaceState;
use crate::server::InvincibilityReason;
use crate::server::ItemTractoredPacket;
use crate::server::JettisonCargoRequest;
use crate::server::LandPacket;
use crate::server::LaunchPacket;
use crate::server::LoginRequest;
use crate::server::LoginResponsePacket;
use crate::server::MissionLogData;
use crate::server::MunitionCollisionInfo;
use crate::server::NewCharacterRequest;
use crate::server::ObjectCollisionInfo;
use crate::server::ObjectUpdateInfo;
use crate::server::RequestSpaceScriptPacket;
use crate::server::ServerStartupInfo;
use crate::server::SetCameraPacket;
use crate::server::SetDirectivePacket;
use crate::server::SetManeuverRequest;
use crate::server::SetMissionMessagePacket;
use crate::server::SetMissionObjectiveStatePacket;
use crate::server::SetMissionObjectivesPacket;
use crate::server::SetReputationPacket;
use crate::server::SetTargetRequest;
use crate::server::ShipCreateInfo;
use crate::server::SimpleObjectUpdateInfo;
use crate::server::SolarCreateInfo;
use crate::server::SystemSwitchInPacket;
use crate::server::SystemSwitchOutPacket;
use crate::server::TractorRequest;
use crate::server::TradeResult;
use crate::server::UseItemPacket;
use crate::server::UseItemRequest;
use crate::server::VisitEntry;
use crate::server::space::ShipRequest;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::cell::RefCell;
use std::rc::Rc;

pub struct ServerStubBase {
    pub factory: RefCell<Option<Rc<PacketFactory>>>,
    pub game_client: RefCell<Option<Rc<dyn IClient>>>,
    pub game_chat_client: RefCell<Option<Rc<dyn IChatClient>>>,
    ship_create_info: Rc<ShipCreateInfo>,
    solar_create_info: Rc<SolarCreateInfo>,
}

impl ServerStubBase {
    pub const MAX_COSTUME_ACCESSORIES: u32 = 8;
    pub fn new() -> Self {
        Self {
            factory: RefCell::new(None),
            game_client: RefCell::new(None),
            game_chat_client: RefCell::new(None),
            ship_create_info: ShipCreateInfo::new(),
            solar_create_info: SolarCreateInfo::new(),
        }
    }
    fn player_client_id() -> ClientId {
        ClientId::single_player()
    }
    pub fn get_costume(costume: &mut Costume, from: &Rc<PacketCostume>) {
        costume.head = from.head.get();
        costume.body = from.body.get();
        costume.left_hand = from.left_hand.get();
        costume.right_hand = from.right_hand.get();
        let accessories = (if Self::MAX_COSTUME_ACCESSORIES < from.accessory_count.get() {
            Self::MAX_COSTUME_ACCESSORIES
        } else {
            from.accessory_count.get()
        }) as i32;
        let ids = from.accessories.borrow()[0..accessories as usize].to_vec();
        costume.set_accessories(&ids);
    }
    pub fn get_equipment_items(list: &Rc<PacketEquipList>, equipment: &Rc<EquipmentItemVector>) {
        let items = list.get_items();
        for item in &items {
            let equipment_item = EquipmentItem::new();
            PacketEquipItem::to_equipment_item(&equipment_item, item);
            equipment.equip.borrow_mut().push(equipment_item);
        }
    }
    pub fn get_create_object(
        packet: &Rc<dyn CreateObjectPacket>,
        info: &Rc<dyn EquippedObjectCreateInfo>,
    ) {
        let source = packet.create_object_packet_base();
        let target = info.equipped_object_create_info_base();
        target.id.set(source.id.get());
        target.archetype_id.set(source.archetype_id.get());
        target.base_2.set(source.base_2.get());
        target.vibe.set(source.reputation.get());
        Self::get_costume(&mut target.costume.borrow_mut(), &source.costume);
        target.voice_id.set(source.voice_id.get());
        target.hit_points.set(source.hit_points.get());
        target.shield.set(source.shield.get());
        target.loadout.set(source.loadout.get());
        let position = source.position.get();
        target
            .position
            .set(Vector::new(position.x, position.y, position.z));
        let orientation = source.orientation.get();
        target.orientation.set(Quaternion::new(
            orientation.w,
            orientation.x,
            orientation.y,
            orientation.z,
        ));
        for item in source.equipment.get_items() {
            let equipment_item = EquipmentItem::new();
            PacketEquipItem::to_equipment_item(&equipment_item, &item);
            target.equipment.equip.borrow_mut().push(equipment_item);
        }
        target.collision_groups.borrow_mut().clear();
        let groups = source.groups.borrow().clone();
        target.collision_groups.borrow_mut().extend(groups);
    }
    pub fn get_packet_items(list: &Rc<EquipmentItemList>, items: &Rc<PacketEquipList>) {
        let equip = list.equip.borrow().clone();
        for equipment_item in &equip {
            items.add(&PacketEquipItem::from_equipment_item(equipment_item));
        }
    }
    pub fn set_reputation(
        vibe: i32,
        first_name: &Rc<FormattedText>,
        second_name: &Rc<FormattedText>,
        name: Option<&str>,
        affiliation: ReputationGroupId,
        attitude: f32,
    ) {
        ReputationVibe::ensure_exists(vibe);
        ReputationVibe::set_name(vibe, first_name, second_name, name);
        ReputationVibe::set_affiliation(vibe, affiliation, false);
        ReputationVibe::set_attitude_towards_player(vibe, attitude);
    }
}

impl Default for ServerStubBase {
    fn default() -> Self {
        Self::new()
    }
}

fn cast<T: Packet>(packet: &Rc<dyn Packet>) -> Rc<T> {
    match (packet.clone() as Rc<dyn Any>).downcast::<T>() {
        Ok(packet) => packet,
        Err(_) => panic!(
            "Unable to cast object to type '{}'.",
            std::any::type_name::<T>()
        ),
    }
}

fn new_packet<T: Packet, This: ServerStub + ?Sized>(
    this: &This,
    r#type: PacketType,
) -> Option<Rc<T>> {
    let factory = this.server_stub_base().factory.borrow().clone();
    PacketFactory::new_packet::<T>(factory.as_ref(), r#type)
}

fn push<T: Packet, This: ServerStub + ?Sized>(this: &This, packet: Rc<T>) {
    let packet: Rc<dyn Packet> = packet;
    this.push_to_server(&packet);
}

fn abstract_member(name: &str) -> ! {
    panic!("ServerStub.{name} is abstract.")
}

pub trait ServerStub: Any + IServer + IChatServer {
    fn server_stub_base(&self) -> &ServerStubBase;
    fn server_stub_rc(&self) -> Rc<dyn ServerStub>;
    fn push_to_server(&self, packet: &Rc<dyn Packet>);
    fn game_client(&self) -> Rc<dyn IClient> {
        self.server_stub_base()
            .game_client
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The stub has no game client."))
    }
    fn set_game_client(&self, value: Rc<dyn IClient>) {
        *self.server_stub_base().game_client.borrow_mut() = Some(value);
    }
    fn game_chat_client(&self) -> Rc<dyn IChatClient> {
        self.server_stub_base()
            .game_chat_client
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The stub has no chat client."))
    }
    fn set_game_chat_client(&self, value: Rc<dyn IChatClient>) {
        *self.server_stub_base().game_chat_client.borrow_mut() = Some(value);
    }
    fn handle_packet(&self, packet: &Rc<dyn Packet>) {
        let player = ServerStubBase::player_client_id();
        match packet.packet_base().r#type.get() {
            PacketType::UpdateObject => {
                let data = cast::<CommonUpdateObjectPacket>(packet).data.get();
                let info = SimpleObjectUpdateInfo::new();
                info.object_id.set(data.object_id);
                info.direction.set(Quaternion::new(
                    data.orientation.w,
                    data.orientation.x,
                    data.orientation.y,
                    data.orientation.z,
                ));
                info.position.set(Vector::new(
                    data.position.x,
                    data.position.y,
                    data.position.z,
                ));
                info.timestamp.set(data.timestamp);
                info.throttle.set(data.throttle);
                info.state.set(data.state);
                self.game_client().send_update_object(player, &info);
            }
            PacketType::FireWeapon => {
                let received = cast::<CommonFireWeaponPacket>(packet);
                let info = FireWeaponRequest::new();
                info.object.set(received.object.get());
                let target = received.target.get();
                info.target.set(Vector::new(target.x, target.y, target.z));
                *info.hardpoint_ids.borrow_mut() = received.hardpoint_ids.borrow().clone();
                self.game_client().send_fire_weapon(player, &info);
            }
            PacketType::SetTarget => {
                let received = cast::<CommonSetTargetPacket>(packet);
                let info = SetTargetRequest::new();
                info.ship.set(received.ship.get());
                info.target.set(received.target.get());
                info.slot.set(received.slot.get());
                info.sub_object_id.set(received.sub_object_id.get());
                self.game_client().send_set_target(player, &info);
            }
            PacketType::ChatMessage => {
                let received = cast::<CommonChatMessagePacket>(packet);
                let mut message = received.message.borrow().clone();
                self.game_chat_client().dispatch_chat(
                    ChatId::new_client(player),
                    received.from.get(),
                    received.message_size.get(),
                    message.as_deref_mut(),
                );
            }
            PacketType::ActivateEquipment => {
                let received = cast::<CommonActivateEquipmentPacket>(packet);
                let info = ActivateEquipmentRequest::new();
                info.ship.set(received.ship.get());
                info.id.set(received.id.get());
                info.activate.set(received.activate.get());
                self.game_client().send_activate_equipment(player, &info);
            }
            PacketType::ActivateCruise => {
                let received = cast::<CommonActivateCruisePacket>(packet);
                let info = ActivateCruiseRequest::new();
                info.ship.set(received.ship.get());
                info.activate.set(received.activate.get());
                info.disrupted.set(received.disrupted.get());
                self.game_client().send_activate_cruise(player, &info);
            }
            PacketType::ActivateThrusters => {
                let received = cast::<CommonActivateThrustersPacket>(packet);
                let info = ActivateThrustersRequest::new();
                info.ship.set(received.ship.get());
                info.activate.set(received.activate.get());
                self.game_client().send_activate_thrusters(player, &info);
            }
            PacketType::GoTradelane => {
                let received = cast::<CommonGoTradelanePacket>(packet);
                let info = GoTradelaneRequest::new();
                info.ship.set(received.ship.get());
                info.first_ring.set(received.first_ring.get());
                info.second_ring.set(received.second_ring.get());
                info.instant.set(received.instant.get());
                self.game_client().send_go_tradelane(player, &info);
            }
            PacketType::StopTradelane => {
                let received = cast::<CommonStopTradelanePacket>(packet);
                self.game_client().send_stop_tradelane(
                    player,
                    received.ship.get(),
                    received.first_ring.get(),
                );
            }
            PacketType::JettisonCargo => {
                let received = cast::<CommonJettisonCargoPacket>(packet);
                let info = JettisonCargoRequest::new();
                info.ship.set(received.ship.get());
                info.slot.set(received.slot.get());
                info.count.set(received.count.get());
                self.game_client().send_jettison_cargo(player, &info);
            }
            PacketType::TractorObjects => {
                let received = cast::<CommonTractorObjectsPacket>(packet);
                let info = TractorRequest::new();
                info.ship.set(received.ship.get());
                info.tractor.set(received.tractor.get());
                *info.objects.borrow_mut() = received.objects.borrow().clone();
                self.game_client().send_tractor_objects(player, &info);
            }
            PacketType::PlayerTrade => {
                self.handle_player_trade(&cast::<CommonPlayerTradePacket>(packet));
            }
            PacketType::PopUpDialog => {
                let received = cast::<CommonPopUpDialogPacket>(packet);
                self.game_client().send_pop_up_dialog(
                    player,
                    &received.title,
                    &received.text,
                    received.buttons(),
                );
            }
            PacketType::SetWeaponGroup => {
                let groups = cast::<CommonSetWeaponGroupPacket>(packet)
                    .groups
                    .borrow()
                    .clone();
                self.game_client().send_set_weapon_group(player, groups);
            }
            PacketType::SetVisitedState => {
                let visits = cast::<CommonSetVisitedStatePacket>(packet)
                    .visits
                    .borrow()
                    .clone();
                self.game_client().send_set_visited_state(player, &visits);
            }
            PacketType::RequestBestPath => {
                let received = cast::<CommonRequestBestPathPacket>(packet);
                self.game_client()
                    .send_request_best_path(player, &received.path);
            }
            PacketType::RequestPlayerStats => {
                let received = cast::<CommonRequestPlayerStatsPacket>(packet);
                if received.is_answer.get() {
                    self.game_client()
                        .send_request_player_stats(player, &received.stats);
                }
            }
            PacketType::RequestGroupPositions => {
                let positions = cast::<CommonRequestGroupPositionsPacket>(packet)
                    .positions
                    .borrow()
                    .clone();
                self.game_client()
                    .send_request_group_positions(player, &positions);
            }
            PacketType::SetMissionLog => {
                let received = cast::<CommonSetMissionLogPacket>(packet);
                self.game_client()
                    .send_set_mission_log(player, &received.log);
            }
            PacketType::SetInterfaceState => {
                let state = cast::<CommonSetInterfaceStatePacket>(packet).state.get();
                self.game_client().send_set_interface_state(player, state);
            }
            PacketType::RequestRankLevel => {
                let level = cast::<CommonRequestRankLevelPacket>(packet).level.get();
                self.game_client().send_request_rank_level(player, level);
            }
            PacketType::ConnectResponse => {
                let value = cast::<ServerConnectResponsePacket>(packet).base.value.get();
                self.game_client().connect_response(ClientId::new(value));
            }
            PacketType::LoginResponse => {
                self.game_client()
                    .send_login_response(player, &cast::<LoginResponsePacket>(packet));
            }
            PacketType::CharacterInfo => {
                self.handle_character_info(&cast::<ServerCharacterInfoPacket>(packet));
            }
            PacketType::CharacterSelectVerified => {
                self.game_client().send_character_select_verified(
                    player,
                    &cast::<CharacterSelectVerifiedPacket>(packet),
                );
            }
            PacketType::GameflowUpdateCharacter => {
                let received = cast::<ServerGameflowUpdateCharacterPacket>(packet);
                self.game_client()
                    .send_update_character(player, &received.character);
            }
            PacketType::GameflowCompleteCharacterList => {
                let value = cast::<ServerGameflowCompleteCharacterListPacket>(packet)
                    .base
                    .value
                    .get();
                self.game_client()
                    .send_complete_character_list(player, RoomId::new(value));
            }
            PacketType::GameflowDestroyCharacter => {
                let received = cast::<ServerGameflowDestroyCharacterPacket>(packet);
                self.game_client().send_destroy_character(
                    player,
                    RoomId::new(received.base.first.get()),
                    received.base.second.get(),
                );
            }
            PacketType::SetStartRoom => {
                let received = cast::<ServerSetStartRoomPacket>(packet);
                self.game_client().send_set_start_room(
                    player,
                    BaseId::new(received.base.first.get()),
                    RoomId::new(received.base.second.get()),
                );
            }
            PacketType::CreateShip => {
                let received = cast::<ServerCreateShipPacket>(packet);
                let info = self.server_stub_base().ship_create_info.clone();
                let object: Rc<dyn CreateObjectPacket> = received.clone();
                let create_info: Rc<dyn EquippedObjectCreateInfo> = info.clone();
                ServerStubBase::get_create_object(&object, &create_info);
                info.using_tradelane.set(received.using_tradelane.get());
                info.owner_player.set(received.owner_player.get());
                info.group_id.set(received.group_id.get() as u32);
                info.rank.set(received.rank.get() as u32);
                let velocity = received.velocity.get();
                info.velocity
                    .set(Vector::new(velocity.x, velocity.y, velocity.z));
                info.base.flagged.set(received.flagged.get());
                if !GameMode::is_single_player() {
                    let name = received.name.borrow().clone();
                    ServerStubBase::set_reputation(
                        received.base.reputation.get(),
                        &received.first_name,
                        &received.second_name,
                        name.as_deref(),
                        received.affiliation.get(),
                        received.attitude.get(),
                    );
                }
                self.game_client().send_create_ship(player, &info);
                info.clear();
            }
            PacketType::CreateSolar => {
                let received = cast::<ServerCreateSolarPacket>(packet);
                let info = self.server_stub_base().solar_create_info.clone();
                let object: Rc<dyn CreateObjectPacket> = received.clone();
                let create_info: Rc<dyn EquippedObjectCreateInfo> = info.clone();
                ServerStubBase::get_create_object(&object, &create_info);
                info.base.flagged.set(received.flagged.get());
                if !GameMode::is_single_player() {
                    ServerStubBase::set_reputation(
                        received.base.reputation.get(),
                        &received.first_name,
                        &received.second_name,
                        None,
                        received.affiliation.get(),
                        received.attitude.get(),
                    );
                }
                self.game_client().send_create_solar(player, &info);
                info.clear();
            }
            PacketType::CreateLoot => {
                self.handle_create_loot(&cast::<ServerCreateLootPacket>(packet));
            }
            PacketType::CreateMine => {
                self.game_client()
                    .send_create_mine(player, &cast::<CreateMinePacket>(packet));
            }
            PacketType::CreateCountermeasure => {
                self.game_client()
                    .send_create_counter_measure(player, &cast::<CreateMinePacket>(packet));
            }
            PacketType::CreateGuided => {
                self.game_client()
                    .send_create_guided(player, &cast::<CreateGuidedPacket>(packet));
            }
            PacketType::ExplodeAsteroidMine => {
                self.game_client()
                    .send_explode_asteroid_mine(player, &cast::<ExplodeAsteroidMinePacket>(packet));
            }
            PacketType::DamageObject => {
                self.handle_damage_object(&cast::<ServerDamageObjectPacket>(packet));
            }
            PacketType::DestroyObject => {
                self.game_client()
                    .send_destroy_object(player, &cast::<DestroyObjectPacket>(packet));
            }
            PacketType::ActivateObject => {
                self.game_client()
                    .send_activate_object(player, &cast::<ActivateObjectPacket>(packet));
            }
            PacketType::ItemTractored => {
                self.game_client()
                    .send_item_tractored(player, &cast::<ItemTractoredPacket>(packet));
            }
            PacketType::SetHullStatus => {
                let value = cast::<ServerSetHullStatusPacket>(packet).base.value.get();
                self.game_client().send_set_hull_status(player, value);
            }
            PacketType::SetCollisionGroups => {
                let groups = cast::<ServerSetCollisionGroupsPacket>(packet)
                    .base
                    .groups
                    .borrow()
                    .clone();
                self.game_client()
                    .send_set_collision_groups(player, &groups);
            }
            PacketType::BurnFuse => {
                self.game_client()
                    .send_burn_fuse(player, &cast::<BurnFusePacket>(packet));
            }
            PacketType::FormationUpdate => {
                let received = cast::<ServerFormationUpdatePacket>(packet);
                let offset = received.offset.get();
                let mut offset = Vector::new(offset.x, offset.y, offset.z);
                self.game_client()
                    .send_formation_update(player, received.ship.get(), &mut offset);
            }
            PacketType::SetDirective => {
                self.game_client()
                    .send_set_directive(player, &cast::<SetDirectivePacket>(packet));
            }
            PacketType::UseItem => {
                self.game_client()
                    .send_use_item(player, &cast::<UseItemPacket>(packet));
            }
            PacketType::MarkObject => {
                let received = cast::<ServerMarkObjectPacket>(packet);
                self.game_client().send_mark_object(
                    player,
                    received.object.get(),
                    received.marked.get(),
                );
            }
            PacketType::MiscellaneousObjectUpdate => {
                self.handle_miscellaneous_object_update(&cast::<
                    ServerMiscellaneousObjectUpdatePacket,
                >(packet));
            }
            PacketType::ObjectCargoUpdate => {
                let received = cast::<ServerObjectCargoUpdatePacket>(packet);
                let item = EquipmentItem::new();
                item.id.set(received.id.get());
                item.archetype_id.set(received.archetype_id.get());
                item.set_count(received.count.get() as i32);
                item.status.set(received.status.get());
                item.make_internal();
                item.equipped.set(false);
                item.temporary.set(received.temporary.get());
                self.game_client()
                    .send_object_cargo_update(player, received.object.get(), &item);
            }
            PacketType::RemoteObjectCargoUpdate => {
                let received = cast::<ServerRemoteObjectCargoUpdatePacket>(packet);
                let cargo = EquipmentItemVector::new();
                ServerStubBase::get_equipment_items(&received.base.equipment, &cargo);
                self.game_client().send_remote_object_cargo_update(
                    player,
                    received.ship.get(),
                    &cargo,
                );
            }
            PacketType::ScanNotify => {
                let received = cast::<ServerScanNotifyPacket>(packet);
                self.game_client().send_scan_notify(
                    player,
                    ObjectId::new(received.base.first.get()),
                    GoodId::new(received.base.second.get()),
                );
            }
            PacketType::Launch => {
                self.game_client()
                    .send_launch(player, &cast::<LaunchPacket>(packet));
            }
            PacketType::Land => {
                self.game_client()
                    .send_land(player, &cast::<LandPacket>(packet));
            }
            PacketType::SystemSwitchOut => {
                self.game_client()
                    .send_system_switch_out(player, &cast::<SystemSwitchOutPacket>(packet));
            }
            PacketType::SystemSwitchIn => {
                self.game_client()
                    .send_system_switch_in(player, &cast::<SystemSwitchInPacket>(packet));
            }
            PacketType::RequestCreateShipResponse => {
                let received = cast::<ServerRequestCreateShipResponsePacket>(packet);
                self.game_client().send_request_create_ship_response(
                    player,
                    received.response.get(),
                    received.ship.get(),
                );
            }
            PacketType::SetShipArchetype => {
                let value = cast::<ServerSetShipArchetypePacket>(packet)
                    .base
                    .value
                    .get();
                self.game_client()
                    .send_set_ship_archetype(player, ArchetypeId::new(value));
            }
            PacketType::SetEquipment => {
                let equipment = EquipmentItemVector::new();
                ServerStubBase::get_equipment_items(
                    &cast::<ServerSetEquipmentPacket>(packet).base.equipment,
                    &equipment,
                );
                self.game_client().send_set_equipment(player, &equipment);
            }
            PacketType::SetAddItem => {
                let received = cast::<ServerSetAddItemPacket>(packet);
                let item = EquipmentItem::new();
                item.archetype_id.set(received.archetype_id.get());
                item.id.set(received.id.get() as u16);
                item.set_count(received.count.get() as i32);
                item.status.set(received.status.get());
                item.equipped.set(received.equipped.get());
                item.temporary.set(received.temporary.get());
                let hardpoint = received.hardpoint.borrow().clone();
                if let Some(hardpoint) = hardpoint {
                    item.set_hardpoint(&CacheString::new_text(Some(&hardpoint)));
                } else {
                    item.make_internal();
                }
                self.game_client()
                    .send_add_item(player, received.combined.get(), &item);
            }
            PacketType::SetRemoveItem => {
                let received = cast::<ServerSetRemoveItemPacket>(packet);
                self.game_client().send_remove_item(
                    player,
                    ItemRemoval(received.base.third.get() as i32),
                    received.base.first.get() as u16,
                    received.base.second.get(),
                );
            }
            PacketType::SetCash => {
                let value = cast::<ServerSetCashPacket>(packet).base.value.get();
                self.game_client().send_set_cash(player, value);
            }
            PacketType::SetReputation => {
                self.handle_set_reputation(&cast::<ServerSetReputationPacket>(packet));
            }
            PacketType::RequestSpaceScript => {
                self.game_client()
                    .send_request_space_script(player, &cast::<RequestSpaceScriptPacket>(packet));
            }
            PacketType::SetMissionObjectiveState => {
                self.game_client().send_set_mission_objective_state(
                    player,
                    &cast::<SetMissionObjectiveStatePacket>(packet),
                );
            }
            PacketType::SetMissionObjectives => {
                self.game_client().send_set_mission_objectives(
                    player,
                    &cast::<SetMissionObjectivesPacket>(packet),
                );
            }
            PacketType::SetMissionMessage => {
                self.game_client()
                    .send_set_mission_message(player, &cast::<SetMissionMessagePacket>(packet));
            }
            PacketType::MissionSaveA => {
                let value = cast::<ServerMissionSaveAPacket>(packet).base.value.get();
                self.game_client()
                    .send_mission_save_a(player, StringId(value));
            }
            PacketType::RequestReturned => {
                let received = cast::<ServerRequestReturnedPacket>(packet);
                if received.request_type.get() == ShipRequest::Formation {
                    self.game_client().send_formation_response(
                        player,
                        received.ship.get(),
                        FormationRequestResult(received.response.get() as i32),
                    );
                } else {
                    self.game_client().send_dock_response(
                        player,
                        received.ship.get(),
                        received.request_type.get(),
                        DockHostResponse(received.response.get() as i32),
                        received.port.get() as i32,
                    );
                }
            }
            PacketType::SetCamera => {
                self.game_client()
                    .send_set_camera(player, &cast::<SetCameraPacket>(packet));
            }
            PacketType::RevertCamera => {
                self.game_client().send_revert_camera(player);
            }
            PacketType::LoadHint => {
                let costume = cast::<ServerLoadHintPacket>(packet)
                    .costume
                    .borrow()
                    .clone();
                self.game_client().send_load_hint(player, costume);
            }
            PacketType::SendComm => {
                let received = cast::<ServerSendCommPacket>(packet);
                let costume = received.costume.borrow().clone();
                let lines = received.lines.borrow().clone();
                let comm = CommMessage {
                    sender: received.sender.get(),
                    receiver: received.receiver.get(),
                    voice: received.voice.get(),
                    costume,
                    name: received.name.get(),
                    lines: &lines,
                    line_count: received.line_count.get() as i32,
                    r#type: received.kind.get(),
                    radio_silence: received.radio_silence.get(),
                };
                self.game_client().send_comm(player, &comm, false);
            }
            PacketType::SendNeuroNetMessage => {
                let value = cast::<ServerSendNeuroNetMessagePacket>(packet)
                    .base
                    .value
                    .get();
                self.game_client().send_neural_net_message(player, value);
            }
            PacketType::SetMusic => {
                let received = cast::<ServerSetMusicPacket>(packet);
                let music = ClientAudioMusicSet {
                    space_music: received.space_music.get(),
                    danger_music: received.danger_music.get(),
                    battle_music: received.battle_music.get(),
                    override_music: received.override_music.get(),
                    play_once: received.play_once.get(),
                    cross_fade_duration: received.cross_fade_duration.get(),
                };
                self.game_client().send_set_music(player, music);
            }
            PacketType::CancelMusic => {
                self.game_client().send_cancel_music(player);
            }
            PacketType::PlaySoundEffect => {
                let value = cast::<ServerPlaySoundEffectPacket>(packet).base.value.get();
                self.game_client().send_play_sound_effect(player, value);
            }
            PacketType::PlayerList => {
                let received = cast::<ServerPlayerListPacket>(packet);
                match received.action.get() {
                    PlayerListAction::Joined => {
                        let name = received.name.borrow().clone();
                        self.game_client().send_player_list(
                            player,
                            name.as_deref(),
                            received.player.get(),
                            received.quiet.get(),
                        );
                    }
                    PlayerListAction::Left => {
                        self.game_client()
                            .player_is_leaving_server(player, received.player.get());
                    }
                    _ => {}
                }
            }
            PacketType::GameflowScriptBehavior => {
                let received = cast::<ServerGameflowScriptBehaviorPacket>(packet);
                self.game_client()
                    .send_script_behavior(player, &received.behavior);
            }
            PacketType::GameflowUpdateMissionComputer => {
                let received = cast::<ServerGameflowUpdateMissionComputerPacket>(packet);
                self.game_client()
                    .send_update_mission_computer(player, &received.mission);
            }
            PacketType::GameflowUpdateNewsBroadcast => {
                let received = cast::<ServerGameflowUpdateNewsBroadcastPacket>(packet);
                self.game_client()
                    .send_update_news_broadcast(player, &received.news);
            }
            PacketType::GameflowUpdateAmbientScript => {
                let received = cast::<ServerGameflowUpdateAmbientScriptPacket>(packet);
                self.game_client()
                    .send_update_ambient_script(player, &received.script);
            }
            PacketType::GameflowMissionVendorAcceptance => {
                let received = cast::<ServerGameflowMissionVendorAcceptancePacket>(packet);
                self.game_client()
                    .send_mission_vendor_acceptance(player, &received.acceptance);
            }
            PacketType::GameflowMissionVendorWhyEmpty => {
                let reason = cast::<ServerGameflowMissionVendorWhyEmptyPacket>(packet)
                    .reason
                    .get();
                self.game_client()
                    .send_mission_vendor_why_empty(player, reason);
            }
            PacketType::GameflowCompleteMissionComputerList => {
                let value = cast::<ServerGameflowCompleteMissionComputerListPacket>(packet)
                    .base
                    .value
                    .get();
                self.game_client()
                    .send_complete_mission_computer_list(player, BaseId::new(value));
            }
            PacketType::GameflowCompleteNewsBroadcastList => {
                let value = cast::<ServerGameflowCompleteNewsBroadcastListPacket>(packet)
                    .base
                    .value
                    .get();
                self.game_client()
                    .send_complete_news_broadcast_list(player, BaseId::new(value));
            }
            PacketType::GameflowCompleteScriptBehaviorList => {
                let value = cast::<ServerGameflowCompleteScriptBehaviorListPacket>(packet)
                    .base
                    .value
                    .get();
                self.game_client()
                    .send_complete_script_behavior_list(player, RoomId::new(value));
            }
            PacketType::GameflowCompleteAmbientScriptList => {
                let value = cast::<ServerGameflowCompleteAmbientScriptListPacket>(packet)
                    .base
                    .value
                    .get();
                self.game_client()
                    .send_complete_ambient_script_list(player, RoomId::new(value));
            }
            PacketType::GameflowDestroyMissionComputer => {
                let received = cast::<ServerGameflowDestroyMissionComputerPacket>(packet);
                self.game_client().send_destroy_mission_computer(
                    player,
                    BaseId::new(received.base.first.get()),
                    received.base.second.get(),
                );
            }
            PacketType::GameflowDestroyNewsBroadcast => {
                let received = cast::<ServerGameflowDestroyNewsBroadcastPacket>(packet);
                self.game_client().send_destroy_news_broadcast(
                    player,
                    BaseId::new(received.base.first.get()),
                    received.base.second.get(),
                );
            }
            PacketType::GameflowDestroyScriptBehavior => {
                let received = cast::<ServerGameflowDestroyScriptBehaviorPacket>(packet);
                self.game_client().send_destroy_script_behavior(
                    player,
                    RoomId::new(received.base.first.get()),
                    received.base.second.get(),
                );
            }
            PacketType::GameflowDestroyAmbientScript => {
                let received = cast::<ServerGameflowDestroyAmbientScriptPacket>(packet);
                self.game_client().send_destroy_ambient_script(
                    player,
                    RoomId::new(received.base.first.get()),
                    received.base.second.get(),
                );
            }
            _ => {}
        }
    }
    fn handle_character_info(&self, packet: &Rc<ServerCharacterInfoPacket>) {
        let info = CharacterListPacket::new();
        let characters = packet.characters.borrow().clone();
        for source in &characters {
            let character = CharacterSetCharacterInfo::new();
            *character.id.borrow_mut() = source.id.borrow().clone();
            character.is_restart.set(source.is_new_game.get());
            character.is_auto_save.set(source.is_auto_save.get());
            character.in_use.set(source.in_use.get());
            *character.name.borrow_mut() = source.name.borrow().clone();
            *character.description.borrow_mut() = source.description.borrow().clone();
            character
                .description_ids
                .set(source.description_string_id.get());
            character.file_time_low.set(source.time_low.get());
            character.file_time_high.set(source.time_high.get());
            character.ship_archetype.set(source.ship.get());
            character.money.set(source.money.get());
            character.hull_status.set(source.hull_status.get());
            character.system.set(source.system.get());
            character.base_2.set(source.base_2.get());
            character.room.set(source.room.get());
            character.voice.set(source.voice.get());
            character.rank.set(source.rank.get());
            let comm_costume = source.comm_costume.borrow().clone();
            if let Some(comm_costume) = comm_costume {
                ServerStubBase::get_costume(
                    &mut character.comm_costume.borrow_mut(),
                    &comm_costume,
                );
            }
            let base_costume = source.base_costume.borrow().clone();
            if let Some(base_costume) = base_costume {
                ServerStubBase::get_costume(
                    &mut character.base_costume.borrow_mut(),
                    &base_costume,
                );
            }

            for item in source.equipment.get_items() {
                let equipment_item = EquipmentItem::new();
                equipment_item.archetype_id.set(item.archetype_id.get());
                equipment_item.set_count(item.count.get());
                equipment_item.id.set(item.sub_object_id.get());
                equipment_item.equipped.set(item.equipped.get());
                equipment_item.status.set(item.status.get());
                equipment_item.temporary.set(item.temporary.get());
                let hardpoint = item.hardpoint.borrow().clone().unwrap_or_default();
                equipment_item.set_hardpoint(&CacheString::new_text(Some(&hardpoint)));
                character.equipment.equip.borrow_mut().push(equipment_item);
            }
            character.collision_groups.borrow_mut().clear();
            let groups = source.collision_groups.borrow().clone();
            character.collision_groups.borrow_mut().extend(groups);

            info.characters.borrow_mut().push(character);
        }
        info.failed_saves.set(packet.failed_saves.get());

        self.game_client()
            .send_character_info(ServerStubBase::player_client_id(), &info);
    }
    fn handle_damage_object(&self, packet: &Rc<ServerDamageObjectPacket>) {
        let damage = DamageList::new();
        packet.get_damage(&damage);
        self.game_client().send_damage_object(
            ServerStubBase::player_client_id(),
            packet.object.get(),
            &damage,
        );
    }
    fn handle_player_trade(&self, packet: &Rc<CommonPlayerTradePacket>) {
        let player = ServerStubBase::player_client_id();
        match packet.event.get() {
            PlayerTradeEvent::Initiate => {
                self.game_client()
                    .player_initiate_trade(player, ObjectId::new(packet.target.get()));
            }
            PlayerTradeEvent::Terminate => {
                self.game_client()
                    .player_terminate_trade(player, packet.reason.get());
            }
            PlayerTradeEvent::Accept => {
                self.game_client().player_accept_trade(
                    player,
                    ObjectId::new(packet.target.get()),
                    packet.accept.get(),
                );
            }
            PlayerTradeEvent::SetMoney => {
                self.game_client().player_set_trade_money(
                    player,
                    ObjectId::new(packet.target.get()),
                    packet.money.get(),
                );
            }
            PlayerTradeEvent::AddEquipment => {
                let item = EquipmentItem::new();
                item.archetype_id.set(packet.archetype_id.get());
                item.set_count(packet.count.get() as i32);
                item.status.set(packet.status.get());
                item.id.set(packet.id.get());
                self.game_client().player_add_trade_equipment(
                    player,
                    ObjectId::new(packet.target.get()),
                    &item,
                );
            }
            PlayerTradeEvent::RemoveEquipment => {
                let item = EquipmentItem::new();
                item.archetype_id.set(packet.archetype_id.get());
                item.set_count(packet.count.get() as i32);
                item.id.set(packet.id.get());
                self.game_client().player_remove_trade_equipment(
                    player,
                    ObjectId::new(packet.target.get()),
                    &item,
                );
            }
            PlayerTradeEvent::Request => {
                self.game_client()
                    .player_request_trade(player, ObjectId::new(packet.target.get()));
            }
            PlayerTradeEvent::StopRequest => {
                self.game_client()
                    .player_stop_trade_request(player, ObjectId::new(packet.target.get()));
            }
            _ => {}
        }
    }
    fn handle_create_loot(&self, packet: &Rc<ServerCreateLootPacket>) {
        let source = packet.items.borrow().clone();
        if source.is_empty() {
            return;
        }

        let mut items: Vec<Rc<CreateLootItem>> =
            (0..source.len()).map(|_| CreateLootItem::new()).collect();
        for (item_index, item) in source.iter().enumerate() {
            let target = &items[item_index];
            target.id.set(item.id);
            target.contents_archetype_id.set(item.contents_archetype_id);
            target.contents_hit_points.set(item.contents_hit_points);
            target.units.set(item.units as u32);
            target.archetype_id.set(item.archetype_id);
            target.hit_points.set(item.hit_points);
            target.name.set(item.name);
            target.position.set(Vector::new(
                item.position.x,
                item.position.y,
                item.position.z,
            ));
            target.velocity.set(Vector::new(
                item.velocity.x,
                item.velocity.y,
                item.velocity.z,
            ));
            target.orientation.set(Quaternion::new(
                item.orientation.w,
                item.orientation.x,
                item.orientation.y,
                item.orientation.z,
            ));
            target.flagged.set(item.flagged);
            target.temporary.set(item.temporary);
        }

        let info = CreateLootPacket::new();
        info.owner_id.set(packet.owner_id.get());
        info.kind.set(packet.reason.get());
        info.count.set(items.len() as u8);
        *info.items.borrow_mut() = std::mem::take(&mut items);
        self.game_client()
            .send_create_loot(ServerStubBase::player_client_id(), &info);
    }
    fn handle_set_reputation(&self, packet: &Rc<ServerSetReputationPacket>) {
        let info = SetReputationPacket::new();
        info.vibe.set(packet.reputation.get() as i32);
        info.attitude.set(packet.attitude.get());
        info.affiliation.set(packet.affiliation.get());
        info.rank.set(0);
        info.first_name.copy_from(&packet.first_name);
        info.second_name.copy_from(&packet.second_name);
        let name = packet.name.borrow().clone();
        if let Some(name) = name {
            *info.name.borrow_mut() = FixedField::text(&name, SetReputationPacket::MAX_NAME_LENGTH);
        }

        let relations = packet.relations.borrow().clone();
        info.relation_count.set(relations.len() as u8);
        *info.relations.borrow_mut() = relations;
        self.game_client()
            .send_set_reputation(ServerStubBase::player_client_id(), &info);
    }
    fn handle_miscellaneous_object_update(
        &self,
        packet: &Rc<ServerMiscellaneousObjectUpdatePacket>,
    ) {
        let player_client = ServerStubBase::player_client_id();
        let ship = packet.ship.get().unwrap_or(ObjectId::none());
        let player = packet.player.get().unwrap_or(ClientId::none());
        if let Some(affiliation) = packet.affiliation.get() {
            self.game_client()
                .send_ship_affiliation(player_client, ship, affiliation);
        }
        if let Some(group) = packet.group.get() {
            if packet.player.get().is_some() {
                self.game_client()
                    .send_player_group(player_client, player, group);
            } else {
                self.game_client()
                    .send_ship_group(player_client, ship, group);
            }
        }
        if let Some((mission, set_by)) = packet.mission.get() {
            self.game_client()
                .send_group_mission(player_client, mission, set_by);
        }
        let message_of_the_day = packet.message_of_the_day.borrow().clone();
        if let Some(message_of_the_day) = message_of_the_day {
            self.game_client()
                .send_message_of_the_day(player_client, message_of_the_day);
        }
        if let Some(rank) = packet.rank.get() {
            self.game_client()
                .send_player_rank(player_client, player, rank as u32);
        }
        if let Some(system) = packet.system.get() {
            self.game_client()
                .send_player_system(player_client, player, system);
        }
        let formation = packet.formation.borrow().clone();
        if let Some(mut formation) = formation {
            self.game_client()
                .send_formation_members(player_client, &mut formation);
            *packet.formation.borrow_mut() = Some(formation);
        }
    }
}

pub fn server_stub_startup<This: ServerStub + ?Sized>(
    _this: &This,
    _startup: &Rc<ServerStartupInfo>,
) -> bool {
    abstract_member("Startup")
}

pub fn server_stub_shutdown<This: ServerStub + ?Sized>(_this: &This) {
    abstract_member("Shutdown")
}

pub fn server_stub_update<This: ServerStub + ?Sized>(_this: &This) {
    abstract_member("Update")
}

pub fn server_stub_elapse_time<This: ServerStub + ?Sized>(_this: &This, _seconds: f32) {
    abstract_member("ElapseTime")
}

pub fn server_stub_connect<This: ServerStub + ?Sized>(
    _this: &This,
    _address: &str,
    _password: Option<&str>,
) {
    abstract_member("Connect")
}

pub fn server_stub_disconnect<This: ServerStub + ?Sized>(_this: &This, _client: ClientId) {
    abstract_member("Disconnect")
}

pub fn server_stub_on_connect<This: ServerStub + ?Sized>(_this: &This, _client: ClientId) {
    abstract_member("OnConnect")
}

pub fn server_stub_get_server_id<This: ServerStub + ?Sized>(_this: &This) -> u32 {
    0
}

pub fn server_stub_get_server_signature<This: ServerStub + ?Sized>(_this: &This) -> Option<String> {
    Some(String::new())
}

pub fn server_stub_fire_weapon<This: ServerStub + ?Sized>(
    this: &This,
    _client: ClientId,
    request: &Rc<FireWeaponRequest>,
) {
    if let Some(packet) = new_packet::<CommonFireWeaponPacket, This>(this, PacketType::FireWeapon) {
        packet.object.set(request.object.get());
        let target = request.target.get();
        packet
            .target
            .set(PacketVector::new(target.x, target.y, target.z));
        packet
            .hardpoint_ids
            .borrow_mut()
            .extend_from_slice(&request.hardpoint_ids.borrow());
        push(this, packet);
    }
}

pub fn server_stub_activate_equipment<This: ServerStub + ?Sized>(
    this: &This,
    _client: ClientId,
    request: &Rc<ActivateEquipmentRequest>,
) {
    if let Some(packet) =
        new_packet::<CommonActivateEquipmentPacket, This>(this, PacketType::ActivateEquipment)
    {
        packet.ship.set(request.ship.get());
        packet.id.set(request.id.get());
        packet.activate.set(request.activate.get());
        push(this, packet);
    }
}

pub fn server_stub_activate_cruise<This: ServerStub + ?Sized>(
    this: &This,
    _client: ClientId,
    request: &Rc<ActivateCruiseRequest>,
) {
    if let Some(packet) =
        new_packet::<CommonActivateCruisePacket, This>(this, PacketType::ActivateCruise)
    {
        packet.ship.set(request.ship.get());
        packet.activate.set(request.activate.get());
        packet.disrupted.set(request.disrupted.get());
        push(this, packet);
    }
}

pub fn server_stub_activate_thrusters<This: ServerStub + ?Sized>(
    this: &This,
    _client: ClientId,
    request: &Rc<ActivateThrustersRequest>,
) {
    if let Some(packet) =
        new_packet::<CommonActivateThrustersPacket, This>(this, PacketType::ActivateThrusters)
    {
        packet.ship.set(request.ship.get());
        packet.activate.set(request.activate.get());
        push(this, packet);
    }
}

pub fn server_stub_set_target<This: ServerStub + ?Sized>(
    this: &This,
    _client: ClientId,
    request: &Rc<SetTargetRequest>,
) {
    if let Some(packet) = new_packet::<CommonSetTargetPacket, This>(this, PacketType::SetTarget) {
        packet.ship.set(request.ship.get());
        packet.target.set(request.target.get());
        packet.slot.set(request.slot.get());
        packet.sub_object_id.set(request.sub_object_id.get());
        push(this, packet);
    }
}

pub fn server_stub_tractor_objects<This: ServerStub + ?Sized>(
    this: &This,
    _client: ClientId,
    request: &Rc<TractorRequest>,
) {
    if let Some(packet) =
        new_packet::<CommonTractorObjectsPacket, This>(this, PacketType::TractorObjects)
    {
        packet.ship.set(request.ship.get());
        packet.tractor.set(request.tractor.get());
        packet
            .objects
            .borrow_mut()
            .extend_from_slice(&request.objects.borrow());
        push(this, packet);
    }
}

pub fn server_stub_go_tradelane<This: ServerStub + ?Sized>(
    this: &This,
    _client: ClientId,
    request: &Rc<GoTradelaneRequest>,
) {
    if let Some(packet) = new_packet::<CommonGoTradelanePacket, This>(this, PacketType::GoTradelane)
    {
        packet.ship.set(request.ship.get());
        packet.first_ring.set(request.first_ring.get());
        packet.second_ring.set(request.second_ring.get());
        packet.instant.set(request.instant.get());
        push(this, packet);
    }
}

pub fn server_stub_stop_tradelane<This: ServerStub + ?Sized>(
    this: &This,
    _client: ClientId,
    ship: ObjectId,
    first_ring: ObjectId,
    second_ring: ObjectId,
) {
    if let Some(packet) =
        new_packet::<CommonStopTradelanePacket, This>(this, PacketType::StopTradelane)
    {
        packet.ship.set(ship);
        packet.first_ring.set(first_ring);
        packet.second_ring.set(second_ring);
        push(this, packet);
    }
}

pub fn server_stub_jettison_cargo<This: ServerStub + ?Sized>(
    this: &This,
    _client: ClientId,
    request: &Rc<JettisonCargoRequest>,
) {
    if let Some(packet) =
        new_packet::<CommonJettisonCargoPacket, This>(this, PacketType::JettisonCargo)
    {
        packet.ship.set(request.ship.get());
        packet.slot.set(request.slot.get());
        packet.count.set(request.count.get());
        push(this, packet);
    }
}

pub fn server_stub_set_maneuver<This: ServerStub + ?Sized>(
    this: &This,
    _client: ClientId,
    request: SetManeuverRequest,
) {
    if let Some(packet) = new_packet::<ClientSetManeuverPacket, This>(this, PacketType::SetManeuver)
    {
        packet.base.first.set(request.target.value);
        packet.base.second.set(request.ship.value);
        packet.base.third.set(request.maneuver.0 as u32);
        push(this, packet);
    }
}

pub fn server_stub_update_object<This: ServerStub + ?Sized>(
    this: &This,
    update: &Rc<ObjectUpdateInfo>,
    _client: ClientId,
) {
    if let Some(packet) =
        new_packet::<CommonUpdateObjectPacket, This>(this, PacketType::UpdateObject)
    {
        let mut data = packet.data.get();
        data.state = update.state.get();
        data.object_id = update.object_id.get();
        let position = update.position.get();
        data.position = PacketVector::new(position.x, position.y, position.z);
        let direction = update.direction.get();
        data.orientation = PacketQuaternion::new_f32_f32_f32_f32(
            direction.w,
            direction.x,
            direction.y,
            direction.z,
        );
        data.timestamp = update.timestamp.get() as f32;
        data.throttle = update.throttle.get();
        packet.data.set(data);
        push(this, packet);
    }
}

pub fn server_stub_munition_collision<This: ServerStub + ?Sized>(
    this: &This,
    collision: &Rc<MunitionCollisionInfo>,
    _client: ClientId,
) {
    if let Some(packet) =
        new_packet::<ClientMunitionCollisionPacket, This>(this, PacketType::MunitionCollision)
    {
        packet.munition.set(collision.munition.get());
        packet.attacker.set(collision.attacker.get());
        packet.target.set(collision.target.get());
        packet.sub_object.set(collision.target_sub_object.get());
        push(this, packet);
    }
}

pub fn server_stub_badlands_collision<This: ServerStub + ?Sized>(
    this: &This,
    collision: BadlandsCollisionInfo,
    _client: ClientId,
) {
    if let Some(packet) = new_packet::<ClientBadlandsObjectCollisionPacket, This>(
        this,
        PacketType::BadlandsObjectCollision,
    ) {
        packet.mine.set(collision.mine);
        packet.object.set(collision.object);
        push(this, packet);
    }
}

pub fn server_stub_object_collision<This: ServerStub + ?Sized>(
    this: &This,
    collision: ObjectCollisionInfo,
    _client: ClientId,
) {
    if let Some(packet) =
        new_packet::<ClientObjectCollisionPacket, This>(this, PacketType::ObjectCollision)
    {
        packet.attacker.set(collision.attacker);
        packet.target.set(collision.target);
        packet.sub_object.set(collision.target_sub_object);
        packet.damage.set(collision.damage);
        push(this, packet);
    }
}

pub fn server_stub_equest_use_item<This: ServerStub + ?Sized>(
    this: &This,
    request: UseItemRequest,
    _client: ClientId,
) {
    if let Some(packet) =
        new_packet::<ClientRequestUseItemPacket, This>(this, PacketType::RequestUseItem)
    {
        packet.ship.set(request.ship);
        packet.id.set(request.id);
        packet.count.set(request.count);
        push(this, packet);
    }
}

pub fn server_stub_equest_invincibility<This: ServerStub + ?Sized>(
    this: &This,
    ship: ObjectId,
    enable: bool,
    reason: InvincibilityReason,
    _client: ClientId,
) {
    if let Some(packet) =
        new_packet::<ClientRequestInvincibilityPacket, This>(this, PacketType::RequestInvincibility)
    {
        packet.ship.set(ship);
        packet.reason.set(reason);
        packet.enable.set(enable);
        push(this, packet);
    }
}

pub fn server_stub_scan_cargo<This: ServerStub + ?Sized>(
    this: &This,
    scanner: ObjectId,
    target: ObjectId,
    _client: ClientId,
) {
    if let Some(packet) = new_packet::<ClientCargoScanPacket, This>(this, PacketType::CargoScan) {
        packet.base.first.set(scanner.value);
        packet.base.second.set(target.value);
        push(this, packet);
    }
}

pub fn server_stub_mine_asteroid<This: ServerStub + ?Sized>(
    this: &This,
    system_id: SystemId,
    position: Vector,
    crate_id: ArchetypeId,
    loot_id: ArchetypeId,
    count: u32,
) {
    if let Some(packet) =
        new_packet::<ClientMineAsteroidPacket, This>(this, PacketType::MineAsteroid)
    {
        packet.system_id.set(system_id);
        packet
            .position
            .set(PacketVector::new(position.x, position.y, position.z));
        packet.crate_id.set(crate_id);
        packet.loot_id.set(loot_id);
        packet.count.set(count);
        push(this, packet);
    }
}

pub fn server_stub_equest_hull_status<This: ServerStub + ?Sized>(
    this: &This,
    status: f32,
    _client: ClientId,
) {
    if let Some(packet) =
        new_packet::<ClientRequestHullStatusPacket, This>(this, PacketType::RequestHullStatus)
    {
        packet.base.value.set(status);
        push(this, packet);
    }
}

pub fn server_stub_equest_collision_groups<This: ServerStub + ?Sized>(
    this: &This,
    groups: &[CollisionGroupState],
    _client: ClientId,
) {
    if let Some(packet) = new_packet::<ClientRequestCollisionGroupsPacket, This>(
        this,
        PacketType::RequestCollisionGroups,
    ) {
        packet.base.groups.borrow_mut().extend_from_slice(groups);
        push(this, packet);
    }
}

pub fn server_stub_equest_difficulty_scale<This: ServerStub + ?Sized>(
    this: &This,
    scale: f32,
    _client: ClientId,
) {
    if let Some(packet) = new_packet::<ClientRequestDifficultyScalePacket, This>(
        this,
        PacketType::RequestDifficultyScale,
    ) {
        packet.base.value.set(scale);
        push(this, packet);
    }
}

pub fn server_stub_login<This: ServerStub + ?Sized>(
    this: &This,
    request: &Rc<LoginRequest>,
    _client: ClientId,
) {
    if let Some(packet) = new_packet::<ClientLoginPacket, This>(this, PacketType::Login) {
        {
            let data = packet.data.borrow();
            *data.account.borrow_mut() = request.account.borrow().clone();
            data.new_account.set(request.new_account.get());
        }
        push(this, packet);
    }
}

pub fn server_stub_equest_character_info<This: ServerStub + ?Sized>(
    this: &This,
    _client: ClientId,
    _no_characters: bool,
) {
    if let Some(packet) =
        new_packet::<ClientRequestCharacterInfoPacket, This>(this, PacketType::RequestCharacterInfo)
    {
        push(this, packet);
    }
}

pub fn server_stub_character_select<This: ServerStub + ?Sized>(
    this: &This,
    id: CharacterId,
    _client: ClientId,
) {
    if let Some(packet) =
        new_packet::<ClientSelectCharacterPacket, This>(this, PacketType::SelectCharacter)
    {
        *packet.base.id.borrow_mut() = id;
        push(this, packet);
    }
}

pub fn server_stub_create_new_character<This: ServerStub + ?Sized>(
    this: &This,
    request: &Rc<NewCharacterRequest>,
    _client: ClientId,
) {
    if let Some(packet) =
        new_packet::<ClientCreateNewCharacterPacket, This>(this, PacketType::CreateNewCharacter)
    {
        packet.data.nickname.set(request.nickname.get());
        packet.data.base_2.set(request.base_2.get());
        packet.data.package.set(request.package.get());
        packet.data.pilot.set(request.pilot.get());
        let name = request.name.borrow().clone();
        *packet.data.name.borrow_mut() =
            FixedField::text(&name, NewCharacterRequest::MAX_NAME_LENGTH);
        push(this, packet);
    }
}

pub fn server_stub_destroy_character<This: ServerStub + ?Sized>(
    this: &This,
    id: CharacterId,
    _client: ClientId,
) {
    if let Some(packet) =
        new_packet::<ClientDestroyCharacterPacket, This>(this, PacketType::DestroyCharacter)
    {
        *packet.base.id.borrow_mut() = id;
        push(this, packet);
    }
}

pub fn server_stub_character_skip_autosave<This: ServerStub + ?Sized>(
    this: &This,
    _client: ClientId,
) {
    if let Some(packet) =
        new_packet::<ClientSkipAutosavePacket, This>(this, PacketType::SkipAutosave)
    {
        push(this, packet);
    }
}

pub fn server_stub_save_game<This: ServerStub + ?Sized>(
    this: &This,
    id: CharacterId,
    description: Option<&str>,
    _client: ClientId,
) {
    if let Some(packet) = new_packet::<ClientSaveGamePacket, This>(this, PacketType::SaveGame) {
        *packet.id.borrow_mut() = id;
        if let Some(description) = description {
            packet.set_description(Some(description));
        }
        push(this, packet);
    }
}

pub fn server_stub_mission_save_b<This: ServerStub + ?Sized>(
    this: &This,
    _client: ClientId,
    save_string_id: StringId,
) {
    if let Some(packet) =
        new_packet::<ClientMissionSaveBPacket, This>(this, PacketType::MissionSaveB)
    {
        packet.base.value.set(save_string_id.0);
        push(this, packet);
    }
}

pub fn server_stub_equest_ship_archetype<This: ServerStub + ?Sized>(
    this: &This,
    archetype_id: ArchetypeId,
    _client: ClientId,
) {
    if let Some(packet) =
        new_packet::<ClientRequestShipArchetypePacket, This>(this, PacketType::RequestShipArchetype)
    {
        packet.base.value.set(archetype_id.value);
        push(this, packet);
    }
}

pub fn server_stub_equest_equipment<This: ServerStub + ?Sized>(
    this: &This,
    equipment: &Rc<EquipmentItemList>,
    _client: ClientId,
) {
    if let Some(packet) =
        new_packet::<ClientRequestEquipmentPacket, This>(this, PacketType::RequestEquipment)
    {
        ServerStubBase::get_packet_items(equipment, &packet.base.equipment);
        push(this, packet);
    }
}

pub fn server_stub_equest_add_item<This: ServerStub + ?Sized>(
    this: &This,
    archetype_id: ArchetypeId,
    hardpoint: Option<&str>,
    count: i32,
    status: f32,
    mounted: bool,
    _client: ClientId,
) {
    if let Some(packet) =
        new_packet::<ClientRequestAddItemPacket, This>(this, PacketType::RequestAddItem)
    {
        packet.archetype_id.set(archetype_id);
        packet.count.set(count);
        packet.status.set(status);
        packet.mounted.set(mounted);
        if let Some(hardpoint) = hardpoint {
            packet.set_hardpoint(hardpoint);
        }
        push(this, packet);
    }
}

pub fn server_stub_equest_remove_item<This: ServerStub + ?Sized>(
    this: &This,
    slot_id: u16,
    count: i32,
    _client: ClientId,
) {
    if let Some(packet) =
        new_packet::<ClientRequestRemoveItemPacket, This>(this, PacketType::RequestRemoveItem)
    {
        packet.base.first.set(slot_id as u32);
        packet.base.second.set(count as u32);
        push(this, packet);
    }
}

pub fn server_stub_equest_modify_item<This: ServerStub + ?Sized>(
    this: &This,
    slot_id: u16,
    hardpoint: Option<&str>,
    count: i32,
    status: f32,
    mounted: bool,
    _client: ClientId,
) {
    if let Some(packet) =
        new_packet::<ClientRequestModifyItemPacket, This>(this, PacketType::RequestModifyItem)
    {
        packet.slot_id.set(slot_id as u32);
        packet.count.set(count);
        packet.status.set(status);
        packet.mounted.set(mounted);
        if let Some(hardpoint) = hardpoint {
            packet.set_hardpoint(hardpoint);
        }
        push(this, packet);
    }
}

pub fn server_stub_equest_set_cash<This: ServerStub + ?Sized>(
    this: &This,
    cash: i32,
    _client: ClientId,
) {
    if let Some(packet) =
        new_packet::<ClientRequestSetCashPacket, This>(this, PacketType::RequestSetCash)
    {
        packet.base.value.set(cash as u32);
        push(this, packet);
    }
}

pub fn server_stub_equest_change_cash<This: ServerStub + ?Sized>(
    this: &This,
    delta: i32,
    _client: ClientId,
) {
    if let Some(packet) =
        new_packet::<ClientRequestChangeCashPacket, This>(this, PacketType::RequestChangeCash)
    {
        packet.base.value.set(delta as u32);
        push(this, packet);
    }
}

pub fn server_stub_base_enter<This: ServerStub + ?Sized>(
    this: &This,
    base_id: BaseId,
    _client: ClientId,
) {
    if let Some(packet) = new_packet::<ClientEnterBasePacket, This>(this, PacketType::EnterBase) {
        packet.base.value.set(base_id.value);
        push(this, packet);
    }
}

pub fn server_stub_base_exit<This: ServerStub + ?Sized>(
    this: &This,
    base_id: BaseId,
    _client: ClientId,
) {
    if let Some(packet) = new_packet::<ClientExitBasePacket, This>(this, PacketType::ExitBase) {
        packet.base.value.set(base_id.value);
        push(this, packet);
    }
}

pub fn server_stub_location_enter<This: ServerStub + ?Sized>(
    this: &This,
    location_id: RoomId,
    _client: ClientId,
) {
    if let Some(packet) =
        new_packet::<ClientEnterLocationPacket, This>(this, PacketType::EnterLocation)
    {
        packet.base.value.set(location_id.value);
        push(this, packet);
    }
}

pub fn server_stub_location_exit<This: ServerStub + ?Sized>(
    this: &This,
    location_id: RoomId,
    _client: ClientId,
) {
    if let Some(packet) =
        new_packet::<ClientExitLocationPacket, This>(this, PacketType::ExitLocation)
    {
        packet.base.value.set(location_id.value);
        push(this, packet);
    }
}

pub fn server_stub_base_info_request<This: ServerStub + ?Sized>(
    this: &This,
    base_id: BaseId,
    _client: ClientId,
    enter: bool,
) {
    if let Some(packet) =
        new_packet::<ClientRequestBaseInfoPacket, This>(this, PacketType::RequestBaseInfo)
    {
        packet.base.id.set(base_id.value);
        packet.base.enter.set(enter);
        push(this, packet);
    }
}

pub fn server_stub_location_info_request<This: ServerStub + ?Sized>(
    this: &This,
    location_id: RoomId,
    _client: ClientId,
    enter: bool,
) {
    if let Some(packet) =
        new_packet::<ClientRequestLocationInfoPacket, This>(this, PacketType::RequestLocationInfo)
    {
        packet.base.id.set(location_id.value);
        packet.base.enter.set(enter);
        push(this, packet);
    }
}

pub fn server_stub_dock<This: ServerStub + ?Sized>(this: &This, base: BaseId, _client: ClientId) {
    if let Some(packet) = new_packet::<ClientDockPacket, This>(this, PacketType::Dock) {
        packet.base.value.set(base.value);
        push(this, packet);
    }
}

pub fn server_stub_equest_create_ship<This: ServerStub + ?Sized>(this: &This, _client: ClientId) {
    if let Some(packet) =
        new_packet::<ClientRequestCreateShipPacket, This>(this, PacketType::RequestCreateShip)
    {
        push(this, packet);
    }
}

pub fn server_stub_player_launch<This: ServerStub + ?Sized>(
    this: &This,
    ship: ObjectId,
    _client: ClientId,
) {
    if let Some(packet) =
        new_packet::<ClientRequestLaunchPacket, This>(this, PacketType::RequestLaunch)
    {
        packet.base.value.set(ship.value);
        push(this, packet);
    }
}

pub fn server_stub_launch_complete<This: ServerStub + ?Sized>(
    this: &This,
    from: ObjectId,
    ship: ObjectId,
    _client: ClientId,
) {
    if let Some(packet) =
        new_packet::<ClientLaunchCompletePacket, This>(this, PacketType::LaunchComplete)
    {
        packet.base.first.set(from.value);
        packet.base.second.set(ship.value);
        push(this, packet);
    }
}

pub fn server_stub_system_switch_out_complete<This: ServerStub + ?Sized>(
    this: &This,
    ship: ObjectId,
    _client: ClientId,
) {
    if let Some(packet) = new_packet::<ClientSystemSwitchOutCompletePacket, This>(
        this,
        PacketType::SystemSwitchOutComplete,
    ) {
        packet.base.value.set(ship.value);
        push(this, packet);
    }
}

pub fn server_stub_jump_in_complete<This: ServerStub + ?Sized>(
    this: &This,
    ship: ObjectId,
    _client: ClientId,
) {
    if let Some(packet) =
        new_packet::<ClientJumpInCompletePacket, This>(this, PacketType::JumpInComplete)
    {
        packet.base.second.set(ship.value);
        push(this, packet);
    }
}

pub fn server_stub_select_gameflow_object<This: ServerStub + ?Sized>(
    this: &This,
    object: u32,
    _client: ClientId,
) {
    if let Some(packet) =
        new_packet::<ClientGameflowSelectObjectPacket, This>(this, PacketType::GameflowSelectObject)
    {
        packet.base.value.set(object);
        push(this, packet);
    }
}

pub fn server_stub_mission_response<This: ServerStub + ?Sized>(
    this: &This,
    id: u32,
    r#type: OfferResponseType,
    accepted: bool,
    _client: ClientId,
) {
    if let Some(packet) =
        new_packet::<ClientMissionResponsePacket, This>(this, PacketType::MissionResponse)
    {
        packet.id.set(id);
        packet.kind.set(r#type);
        packet.accepted.set(accepted);
        push(this, packet);
    }
}

pub fn server_stub_abort_mission<This: ServerStub + ?Sized>(this: &This, _client: ClientId) {
    if let Some(packet) =
        new_packet::<ClientAbortMissionPacket, This>(this, PacketType::AbortMission)
    {
        push(this, packet);
    }
}

pub fn server_stub_equest_event<This: ServerStub + ?Sized>(
    this: &This,
    r#type: ShipRequest,
    ship: ObjectId,
    target: ObjectId,
    next_ring: ObjectId,
    no_timeout: bool,
    _client: ClientId,
) {
    if let Some(packet) =
        new_packet::<ClientRequestEventPacket, This>(this, PacketType::RequestEvent)
    {
        packet.request_type.set(r#type);
        packet.ship.set(ship);
        packet.target.set(target);
        packet.next_ring.set(next_ring);
        packet.no_timeout.set(no_timeout);
        push(this, packet);
    }
}

pub fn server_stub_equest_cancel<This: ServerStub + ?Sized>(
    this: &This,
    r#type: ShipRequest,
    ship: ObjectId,
    target: ObjectId,
    _client: ClientId,
) {
    if let Some(packet) =
        new_packet::<ClientRequestCancelPacket, This>(this, PacketType::RequestCancel)
    {
        packet.request_type.set(r#type);
        packet.ship.set(ship);
        packet.target.set(target);
        push(this, packet);
    }
}

pub fn server_stub_hail<This: ServerStub + ?Sized>(
    this: &This,
    ship: ObjectId,
    target: ObjectId,
    _client: ClientId,
) {
    if let Some(packet) = new_packet::<ClientHailPacket, This>(this, PacketType::Hail) {
        packet.base.first.set(ship.value);
        packet.base.second.set(target.value);
        push(this, packet);
    }
}

pub fn server_stub_comm_complete<This: ServerStub + ?Sized>(
    this: &This,
    sender: ObjectId,
    receiver: ObjectId,
    line: u32,
    result: CommResult,
) {
    if let Some(packet) =
        new_packet::<ClientCommCompletePacket, This>(this, PacketType::CommComplete)
    {
        packet.sender.set(sender);
        packet.receiver.set(receiver);
        packet.line.set(line);
        packet.result.set(result);
        push(this, packet);
    }
}

pub fn server_stub_tc_done<This: ServerStub + ?Sized>(this: &This, scene: u32) {
    if let Some(packet) = new_packet::<ClientRtcDonePacket, This>(this, PacketType::RtcDone) {
        packet.base.value.set(scene);
        push(this, packet);
    }
}

pub fn server_stub_pop_up_dialog<This: ServerStub + ?Sized>(
    this: &This,
    _client: ClientId,
    button: DialogButton,
) {
    if let Some(packet) = new_packet::<CommonPopUpDialogPacket, This>(this, PacketType::PopUpDialog)
    {
        packet.set_button(button);
        push(this, packet);
    }
}

pub fn server_stub_set_weapon_group<This: ServerStub + ?Sized>(
    this: &This,
    _client: ClientId,
    groups: String,
) {
    if let Some(packet) =
        new_packet::<CommonSetWeaponGroupPacket, This>(this, PacketType::SetWeaponGroup)
    {
        *packet.groups.borrow_mut() = groups;
        push(this, packet);
    }
}

pub fn server_stub_set_visited_state<This: ServerStub + ?Sized>(
    this: &This,
    _client: ClientId,
    visits: &[VisitEntry],
) {
    if let Some(packet) =
        new_packet::<CommonSetVisitedStatePacket, This>(this, PacketType::SetVisitedState)
    {
        packet.visits.borrow_mut().extend_from_slice(visits);
        push(this, packet);
    }
}

pub fn server_stub_equest_best_path<This: ServerStub + ?Sized>(
    this: &This,
    _client: ClientId,
    request: &Rc<BestPath>,
) {
    if let Some(packet) =
        new_packet::<CommonRequestBestPathPacket, This>(this, PacketType::RequestBestPath)
    {
        packet.path.copy_from(request);
        push(this, packet);
    }
}

pub fn server_stub_equest_player_stats<This: ServerStub + ?Sized>(this: &This, _client: ClientId) {
    if let Some(packet) =
        new_packet::<CommonRequestPlayerStatsPacket, This>(this, PacketType::RequestPlayerStats)
    {
        push(this, packet);
    }
}

pub fn server_stub_equest_group_positions<This: ServerStub + ?Sized>(
    this: &This,
    _client: ClientId,
) {
    if let Some(packet) = new_packet::<CommonRequestGroupPositionsPacket, This>(
        this,
        PacketType::RequestGroupPositions,
    ) {
        push(this, packet);
    }
}

pub fn server_stub_set_mission_log<This: ServerStub + ?Sized>(
    this: &This,
    _client: ClientId,
    log: &Rc<MissionLogData>,
) {
    if let Some(packet) =
        new_packet::<CommonSetMissionLogPacket, This>(this, PacketType::SetMissionLog)
    {
        packet.log.copy_from(log);
        push(this, packet);
    }
}

pub fn server_stub_set_interface_state<This: ServerStub + ?Sized>(
    this: &This,
    _client: ClientId,
    state: InterfaceState,
) {
    if let Some(packet) =
        new_packet::<CommonSetInterfaceStatePacket, This>(this, PacketType::SetInterfaceState)
    {
        packet.state.set(state);
        push(this, packet);
    }
}

pub fn server_stub_equest_rank_level<This: ServerStub + ?Sized>(this: &This, _client: ClientId) {
    if let Some(packet) =
        new_packet::<CommonRequestRankLevelPacket, This>(this, PacketType::RequestRankLevel)
    {
        push(this, packet);
    }
}

pub fn server_stub_initiate_trade<This: ServerStub + ?Sized>(
    this: &This,
    _client: ClientId,
    target: ClientId,
) {
    if let Some(packet) = new_packet::<CommonPlayerTradePacket, This>(this, PacketType::PlayerTrade)
    {
        packet.event.set(PlayerTradeEvent::Initiate);
        packet.target.set(target.value);
        push(this, packet);
    }
}

pub fn server_stub_terminate_trade<This: ServerStub + ?Sized>(
    this: &This,
    _client: ClientId,
    result: TradeResult,
) {
    if let Some(packet) = new_packet::<CommonPlayerTradePacket, This>(this, PacketType::PlayerTrade)
    {
        packet.event.set(PlayerTradeEvent::Terminate);
        packet.reason.set(result);
        push(this, packet);
    }
}

pub fn server_stub_accept_trade<This: ServerStub + ?Sized>(
    this: &This,
    _client: ClientId,
    accept: bool,
) {
    if let Some(packet) = new_packet::<CommonPlayerTradePacket, This>(this, PacketType::PlayerTrade)
    {
        packet.event.set(PlayerTradeEvent::Accept);
        packet.accept.set(accept);
        push(this, packet);
    }
}

pub fn server_stub_set_trade_money<This: ServerStub + ?Sized>(
    this: &This,
    _client: ClientId,
    money: u32,
) {
    if let Some(packet) = new_packet::<CommonPlayerTradePacket, This>(this, PacketType::PlayerTrade)
    {
        packet.event.set(PlayerTradeEvent::SetMoney);
        packet.money.set(money);
        push(this, packet);
    }
}

pub fn server_stub_add_trade_equipment<This: ServerStub + ?Sized>(
    this: &This,
    _client: ClientId,
    item: &Rc<EquipmentItem>,
) {
    if let Some(packet) = new_packet::<CommonPlayerTradePacket, This>(this, PacketType::PlayerTrade)
    {
        packet.event.set(PlayerTradeEvent::AddEquipment);
        packet.archetype_id.set(item.get_archetype_id());
        packet.count.set(item.get_count() as u32);
        packet.status.set(item.status.get());
        packet.id.set(item.get_id());
        push(this, packet);
    }
}

pub fn server_stub_emove_trade_equipment<This: ServerStub + ?Sized>(
    this: &This,
    _client: ClientId,
    item: &Rc<EquipmentItem>,
) {
    if let Some(packet) = new_packet::<CommonPlayerTradePacket, This>(this, PacketType::PlayerTrade)
    {
        packet.event.set(PlayerTradeEvent::RemoveEquipment);
        packet.archetype_id.set(item.get_archetype_id());
        packet.count.set(item.get_count() as u32);
        packet.id.set(item.get_id());
        push(this, packet);
    }
}

pub fn server_stub_equest_trade<This: ServerStub + ?Sized>(
    this: &This,
    _client: ClientId,
    target: ClientId,
) {
    if let Some(packet) = new_packet::<CommonPlayerTradePacket, This>(this, PacketType::PlayerTrade)
    {
        packet.event.set(PlayerTradeEvent::Request);
        packet.target.set(target.value);
        push(this, packet);
    }
}

pub fn server_stub_stop_trade_request<This: ServerStub + ?Sized>(
    this: &This,
    _client: ClientId,
    requester: ClientId,
) {
    if let Some(packet) = new_packet::<CommonPlayerTradePacket, This>(this, PacketType::PlayerTrade)
    {
        packet.event.set(PlayerTradeEvent::StopRequest);
        packet.target.set(requester.value);
        push(this, packet);
    }
}

pub fn server_stub_submit_chat<This: ServerStub + ?Sized>(
    this: &This,
    _from: ChatId,
    size: u32,
    rdl: Option<Vec<u8>>,
    recipient: ChatId,
    _system: Option<SystemId>,
) {
    if let Some(packet) = new_packet::<CommonChatMessagePacket, This>(this, PacketType::ChatMessage)
    {
        packet.set_message(rdl.as_deref(), size);
        packet.to.set(recipient);
        push(this, packet);
    }
}
