use crate::common::AmbientScriptProperties;
use crate::common::ArchetypeId;
use crate::common::BaseId;
use crate::common::CharacterProperties;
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
use crate::common::MissionVendorAcceptance;
use crate::common::MissionVendorProperties;
use crate::common::NewsBroadcastProperties;
use crate::common::ObjectId;
use crate::common::ReputationGroupId;
use crate::common::ReputationVibe;
use crate::common::RoomId;
use crate::common::ScriptBehavior;
use crate::common::StringId;
use crate::common::SystemId;
use crate::common::ai::BehaviorType;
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
use crate::network::ClientRequestCollisionGroupsPacket;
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
use crate::network::EquipmentListPacket;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketCostume;
use crate::network::PacketDirection;
use crate::network::PacketEquipItem;
use crate::network::PacketEquipList;
use crate::network::PacketFactory;
use crate::network::PacketQuaternion;
use crate::network::PacketType;
use crate::network::PacketVector;
use crate::network::PlayerListAction;
use crate::network::PlayerTradeEvent;
use crate::network::ServerCancelMusicPacket;
use crate::network::ServerCharacterInfoPacket;
use crate::network::ServerCharacterInfoPacketCharacter;
use crate::network::ServerCreateLootPacket;
use crate::network::ServerCreateLootPacketItem;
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
use crate::server::ChatId;
use crate::server::ClientAudioMusicSet;
use crate::server::CommMessage;
use crate::server::CreateGuidedPacket;
use crate::server::CreateLootPacket;
use crate::server::CreateMinePacket;
use crate::server::DestroyObjectPacket;
use crate::server::DialogButtons;
use crate::server::DockHostResponse;
use crate::server::EquippedObjectCreateInfo;
use crate::server::ExplodeAsteroidMinePacket;
use crate::server::FireWeaponRequest;
use crate::server::FixedField;
use crate::server::GoTradelaneRequest;
use crate::server::GroupPosition;
use crate::server::IChatClient;
use crate::server::IChatServer;
use crate::server::IClient;
use crate::server::IServer;
use crate::server::InterfaceState;
use crate::server::ItemTractoredPacket;
use crate::server::JettisonCargoRequest;
use crate::server::LandPacket;
use crate::server::LaunchPacket;
use crate::server::LoginRequest;
use crate::server::LoginResponsePacket;
use crate::server::MissionLogData;
use crate::server::MissionVendorEmptyReason;
use crate::server::MunitionCollisionInfo;
use crate::server::ObjectCollisionInfo;
use crate::server::ObjectUpdateInfo;
use crate::server::PlayerStats;
use crate::server::ReputationRelation;
use crate::server::RequestSpaceScriptPacket;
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
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::cell::RefCell;
use std::rc::Rc;

pub struct ClientStubBase {
    pub factory: RefCell<Option<Rc<PacketFactory>>>,
    pub game_server: RefCell<Option<Rc<dyn IServer>>>,
    pub game_chat_server: RefCell<Option<Rc<dyn IChatServer>>>,
}

impl ClientStubBase {
    pub fn new() -> Self {
        Self {
            factory: RefCell::new(None),
            game_server: RefCell::new(None),
            game_chat_server: RefCell::new(None),
        }
    }
    pub fn add_equipment(
        list: &Rc<PacketEquipList>,
        equipment: &Rc<EquipmentItemVector>,
        include_mounted: bool,
    ) {
        let items = equipment.equip.borrow().clone();
        for equipment_item in &items {
            if include_mounted || !equipment_item.is_equipped() {
                list.add(&PacketEquipItem::from_equipment_item(equipment_item));
            }
        }
    }
    pub fn set_create_object(
        packet: &Rc<dyn CreateObjectPacket>,
        info: &Rc<dyn EquippedObjectCreateInfo>,
    ) {
        let object = packet.create_object_packet_base();
        let source = info.equipped_object_create_info_base();
        object.id.set(source.id.get());
        object.archetype_id.set(source.archetype_id.get());
        object.base_2.set(source.base_2.get());
        object.reputation.set(source.vibe.get());
        object.voice_id.set(source.voice_id.get());
        object.hit_points.set(source.hit_points.get());
        object.shield.set(source.shield.get());
        object.loadout.set(source.loadout.get());
        object.costume.copy_from(&source.costume.borrow());
        let position = source.position.get();
        object
            .position
            .set(PacketVector::new(position.x, position.y, position.z));
        let orientation = source.orientation.get();
        object
            .orientation
            .set(PacketQuaternion::new_f32_f32_f32_f32(
                orientation.w,
                orientation.x,
                orientation.y,
                orientation.z,
            ));
        Self::add_equipment(&object.equipment, &source.equipment, true);
        let groups = source.collision_groups.borrow().clone();
        object.groups.borrow_mut().extend_from_slice(&groups);
    }
    pub fn add_relations(
        list: &mut Vec<ReputationRelation>,
        relations: &[ReputationRelation],
        count: u32,
    ) {
        for relation_index in 0..count {
            list.push(relations[relation_index as usize]);
        }
    }
    pub fn get_equipment(list: &Rc<EquipmentItemList>, packet: &Rc<dyn EquipmentListPacket>) {
        for item in packet.equipment_list_packet_base().equipment.get_items() {
            list.equip.borrow_mut().push(EquipmentItem::new());
            let last = list
                .equip
                .borrow()
                .last()
                .cloned()
                .expect("The item was just added.");
            PacketEquipItem::to_equipment_item(&last, &item);
        }
    }
    pub fn get_trade_item(
        packet: &Rc<CommonPlayerTradePacket>,
        with_status: bool,
    ) -> Rc<EquipmentItem> {
        let item = EquipmentItem::new();

        item.archetype_id.set(packet.archetype_id.get());
        item.set_count(packet.count.get() as i32);
        if with_status {
            item.status.set(packet.status.get());
        }
        item.id.set(packet.id.get());
        item
    }
}

impl Default for ClientStubBase {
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

fn new_packet<T: Packet, This: ClientStub + ?Sized>(
    this: &This,
    r#type: PacketType,
) -> Option<Rc<T>> {
    let factory = this.client_stub_base().factory.borrow().clone();
    PacketFactory::new_packet::<T>(factory.as_ref(), r#type)
}

fn send<T: Packet, This: ClientStub + ?Sized>(this: &This, client: ClientId, packet: Rc<T>) {
    let packet: Rc<dyn Packet> = packet;
    this.send_packet(client, Some(&packet));
}

fn abstract_member(name: &str) -> ! {
    panic!("ClientStub.{name} is abstract.")
}

pub trait ClientStub: Any + IClient + IChatClient {
    fn client_stub_base(&self) -> &ClientStubBase;
    fn client_stub_rc(&self) -> Rc<dyn ClientStub>;
    fn game_server(&self) -> Rc<dyn IServer> {
        self.client_stub_base()
            .game_server
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The stub has no game server."))
    }
    fn set_game_server(&self, value: Rc<dyn IServer>) {
        *self.client_stub_base().game_server.borrow_mut() = Some(value);
    }
    fn game_chat_server(&self) -> Rc<dyn IChatServer> {
        self.client_stub_base()
            .game_chat_server
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The stub has no chat server."))
    }
    fn set_game_chat_server(&self, value: Rc<dyn IChatServer>) {
        *self.client_stub_base().game_chat_server.borrow_mut() = Some(value);
    }
    fn send_request_returned(
        &self,
        client: ClientId,
        ship: ObjectId,
        r#type: ShipRequest,
        response: i8,
        port: i8,
    ) {
        if let Some(packet) =
            new_packet::<ServerRequestReturnedPacket, Self>(self, PacketType::RequestReturned)
        {
            packet.ship.set(ship);
            packet.request_type.set(r#type);
            packet.response.set(response);
            packet.port.set(port);
            send(self, client, packet);
        }
    }
    fn handle_packet(&self, client: ClientId, packet: &Rc<dyn Packet>) {
        let direction =
            PacketDirection(packet.packet_base().r#type.get().0 >> PacketBase::DIRECTION_SHIFT);
        if direction == PacketDirection::Common {
            self.handle_common_packet(packet, client);
        } else if direction == PacketDirection::Client {
            self.handle_client_packet(packet, client);
        }
    }
    fn handle_player_trade(&self, packet: &Rc<CommonPlayerTradePacket>, client: ClientId) {
        let event = packet.event.get();
        if event == PlayerTradeEvent::Initiate {
            self.game_server()
                .initiate_trade(client, ClientId::new(packet.target.get()));
        } else if event == PlayerTradeEvent::Terminate {
            self.game_server()
                .terminate_trade(client, packet.reason.get());
        } else if event == PlayerTradeEvent::Accept {
            self.game_server().accept_trade(client, packet.accept.get());
        } else if event == PlayerTradeEvent::SetMoney {
            self.game_server()
                .set_trade_money(client, packet.money.get());
        } else if event == PlayerTradeEvent::AddEquipment {
            self.game_server()
                .add_trade_equipment(client, &ClientStubBase::get_trade_item(packet, true));
        } else if event == PlayerTradeEvent::RemoveEquipment {
            self.game_server()
                .remove_trade_equipment(client, &ClientStubBase::get_trade_item(packet, false));
        } else if event == PlayerTradeEvent::Request {
            self.game_server()
                .request_trade(client, ClientId::new(packet.target.get()));
        } else if event == PlayerTradeEvent::StopRequest {
            self.game_server()
                .stop_trade_request(client, ClientId::new(packet.target.get()));
        }
    }
    fn handle_common_packet(&self, packet: &Rc<dyn Packet>, client: ClientId) {
        let packet_type = packet.packet_base().r#type.get();
        if packet_type == PacketType::TractorObjects {
            let received = cast::<CommonTractorObjectsPacket>(packet);
            let info = TractorRequest::new();

            info.ship.set(received.ship.get());
            info.tractor.set(received.tractor.get());
            *info.objects.borrow_mut() = received.objects.borrow().clone();
            self.game_server().tractor_objects(client, &info);
        } else if packet_type == PacketType::FireWeapon {
            let received = cast::<CommonFireWeaponPacket>(packet);
            let info = FireWeaponRequest::new();

            info.object.set(received.object.get());
            let target = received.target.get();
            info.target.set(Vector::new(target.x, target.y, target.z));
            *info.hardpoint_ids.borrow_mut() = received.hardpoint_ids.borrow().clone();
            self.game_server().fire_weapon(client, &info);
        } else if packet_type == PacketType::SetWeaponGroup {
            let groups = cast::<CommonSetWeaponGroupPacket>(packet)
                .groups
                .borrow()
                .clone();
            self.game_server().set_weapon_group(client, groups);
        } else if packet_type == PacketType::SetVisitedState {
            let visits = cast::<CommonSetVisitedStatePacket>(packet)
                .visits
                .borrow()
                .clone();
            self.game_server().set_visited_state(client, &visits);
        } else if packet_type == PacketType::RequestBestPath {
            self.game_server()
                .request_best_path(client, &cast::<CommonRequestBestPathPacket>(packet).path);
        } else if packet_type == PacketType::RequestPlayerStats {
            self.game_server().request_player_stats(client);
        } else if packet_type == PacketType::PopUpDialog {
            self.game_server()
                .pop_up_dialog(client, cast::<CommonPopUpDialogPacket>(packet).button());
        } else if packet_type == PacketType::RequestGroupPositions {
            self.game_server().request_group_positions(client);
        } else if packet_type == PacketType::SetMissionLog {
            self.game_server()
                .set_mission_log(client, &cast::<CommonSetMissionLogPacket>(packet).log);
        } else if packet_type == PacketType::SetInterfaceState {
            self.game_server().set_interface_state(
                client,
                cast::<CommonSetInterfaceStatePacket>(packet).state.get(),
            );
        } else if packet_type == PacketType::RequestRankLevel {
            self.game_server().request_rank_level(client);
        } else if packet_type == PacketType::PlayerTrade {
            self.handle_player_trade(&cast::<CommonPlayerTradePacket>(packet), client);
        } else if packet_type == PacketType::SetTarget {
            let received = cast::<CommonSetTargetPacket>(packet);
            let info = SetTargetRequest::new();

            info.ship.set(received.ship.get());
            info.target.set(received.target.get());
            info.slot.set(received.slot.get());
            info.sub_object_id.set(received.sub_object_id.get());
            self.game_server().set_target(client, &info);
        } else if packet_type == PacketType::ChatMessage {
            let received = cast::<CommonChatMessagePacket>(packet);
            let message = received.message.borrow().clone();
            self.game_chat_server().submit_chat(
                ChatId::new_client(client),
                received.message_size.get(),
                message,
                received.to.get(),
                None,
            );
        } else if packet_type == PacketType::ActivateEquipment {
            let received = cast::<CommonActivateEquipmentPacket>(packet);
            let info = ActivateEquipmentRequest::new();

            info.ship.set(received.ship.get());
            info.activate.set(received.activate.get());
            info.id.set(received.id.get());
            self.game_server().activate_equipment(client, &info);
        } else if packet_type == PacketType::ActivateCruise {
            let received = cast::<CommonActivateCruisePacket>(packet);
            let info = ActivateCruiseRequest::new();

            info.ship.set(received.ship.get());
            info.activate.set(received.activate.get());
            info.disrupted.set(received.disrupted.get());
            self.game_server().activate_cruise(client, &info);
        } else if packet_type == PacketType::ActivateThrusters {
            let received = cast::<CommonActivateThrustersPacket>(packet);
            let info = ActivateThrustersRequest::new();

            info.ship.set(received.ship.get());
            info.activate.set(received.activate.get());
            self.game_server().activate_thrusters(client, &info);
        } else if packet_type == PacketType::GoTradelane {
            let received = cast::<CommonGoTradelanePacket>(packet);
            let info = GoTradelaneRequest::new();

            info.ship.set(received.ship.get());
            info.first_ring.set(received.first_ring.get());
            info.second_ring.set(received.second_ring.get());
            info.instant.set(received.instant.get());
            self.game_server().go_tradelane(client, &info);
        } else if packet_type == PacketType::StopTradelane {
            let received = cast::<CommonStopTradelanePacket>(packet);
            self.game_server().stop_tradelane(
                client,
                received.ship.get(),
                received.first_ring.get(),
                received.second_ring.get(),
            );
        } else if packet_type == PacketType::JettisonCargo {
            let received = cast::<CommonJettisonCargoPacket>(packet);
            let info = JettisonCargoRequest::new();

            info.ship.set(received.ship.get());
            info.slot.set(received.slot.get());
            info.count.set(received.count.get());
            self.game_server().jettison_cargo(client, &info);
        } else if packet_type == PacketType::UpdateObject {
            let data = cast::<CommonUpdateObjectPacket>(packet).data.get();
            let info = ObjectUpdateInfo::new();

            info.position.set(Vector::new(
                data.position.x,
                data.position.y,
                data.position.z,
            ));
            let mut direction = info.direction.get();
            direction.w = data.orientation.w;
            direction.x = data.orientation.x;
            direction.y = data.orientation.y;
            direction.z = data.orientation.z;
            info.direction.set(direction);
            info.object_id.set(data.object_id);
            info.state.set(data.state);
            info.timestamp.set(data.timestamp as f64);
            info.throttle.set(data.throttle);
            self.game_server().update_object(&info, client);
        }
    }
    fn handle_client_packet(&self, packet: &Rc<dyn Packet>, client: ClientId) {
        let packet_type = packet.packet_base().r#type.get();
        if packet_type == PacketType::CommComplete {
            let received = cast::<ClientCommCompletePacket>(packet);
            self.game_server().comm_complete(
                received.sender.get(),
                received.receiver.get(),
                received.line.get(),
                received.result.get(),
            );
        } else if packet_type == PacketType::Dock {
            self.game_server().dock(
                BaseId::new(cast::<ClientDockPacket>(packet).base.value.get()),
                client,
            );
        } else if packet_type == PacketType::MineAsteroid {
            let received = cast::<ClientMineAsteroidPacket>(packet);
            let position = received.position.get();
            self.game_server().mine_asteroid(
                received.system_id.get(),
                Vector::new(position.x, position.y, position.z),
                received.crate_id.get(),
                received.loot_id.get(),
                received.count.get(),
            );
        } else if packet_type == PacketType::SetManeuver {
            let received = cast::<ClientSetManeuverPacket>(packet);
            let info = SetManeuverRequest {
                target: ObjectId::new(received.base.first.get()),
                ship: ObjectId::new(received.base.second.get()),
                maneuver: BehaviorType(received.base.third.get() as i32),
            };
            self.game_server().set_maneuver(client, info);
        } else if packet_type == PacketType::RequestShipArchetype {
            self.game_server().request_ship_archetype(
                ArchetypeId::new(
                    cast::<ClientRequestShipArchetypePacket>(packet)
                        .base
                        .value
                        .get(),
                ),
                client,
            );
        } else if packet_type == PacketType::RequestEquipment {
            let equipment = EquipmentItemList::new();

            let received: Rc<dyn EquipmentListPacket> =
                cast::<ClientRequestEquipmentPacket>(packet);
            ClientStubBase::get_equipment(&equipment, &received);
            self.game_server().request_equipment(&equipment, client);
        } else if packet_type == PacketType::RequestAddItem {
            let received = cast::<ClientRequestAddItemPacket>(packet);
            let hardpoint = received.hardpoint.borrow().clone();
            self.game_server().request_add_item(
                received.archetype_id.get(),
                hardpoint.as_deref(),
                received.count.get(),
                received.status.get(),
                received.mounted.get(),
                client,
            );
        } else if packet_type == PacketType::RequestRemoveItem {
            let received = cast::<ClientRequestRemoveItemPacket>(packet);
            self.game_server().request_remove_item(
                received.base.first.get() as u16,
                received.base.second.get() as i32,
                client,
            );
        } else if packet_type == PacketType::RequestModifyItem {
            let received = cast::<ClientRequestModifyItemPacket>(packet);
            let hardpoint = received.hardpoint.borrow().clone();
            self.game_server().request_modify_item(
                received.slot_id.get() as u16,
                hardpoint.as_deref(),
                received.count.get(),
                received.status.get(),
                received.mounted.get(),
                client,
            );
        } else if packet_type == PacketType::RequestSetCash {
            self.game_server().request_set_cash(
                cast::<ClientRequestSetCashPacket>(packet).base.value.get() as i32,
                client,
            );
        } else if packet_type == PacketType::SaveGame {
            let received = cast::<ClientSaveGamePacket>(packet);
            let id = received.id.borrow().clone();
            let description = received.description.borrow().clone();
            self.game_server()
                .save_game(id, description.as_deref(), client);
        } else if packet_type == PacketType::MissionSaveB {
            self.game_server().mission_save_b(
                client,
                StringId(cast::<ClientMissionSaveBPacket>(packet).base.value.get()),
            );
        } else if packet_type == PacketType::RequestChangeCash {
            self.game_server().request_change_cash(
                cast::<ClientRequestChangeCashPacket>(packet)
                    .base
                    .value
                    .get() as i32,
                client,
            );
        } else if packet_type == PacketType::Login {
            let data = cast::<ClientLoginPacket>(packet).data.borrow().clone();
            let request = LoginRequest::new();
            *request.account.borrow_mut() =
                FixedField::text(&data.account.borrow(), LoginRequest::MAX_ACCOUNT_LENGTH);
            request.new_account.set(data.new_account.get());
            self.game_server().login(&request, client);
        } else if packet_type == PacketType::RequestCharacterInfo {
            self.game_server().request_character_info(client, false);
        } else if packet_type == PacketType::SkipAutosave {
            self.game_server().character_skip_autosave(client);
        } else if packet_type == PacketType::SelectCharacter {
            let id = cast::<ClientSelectCharacterPacket>(packet)
                .base
                .id
                .borrow()
                .clone();
            self.game_server().character_select(id, client);
        } else if packet_type == PacketType::CreateNewCharacter {
            self.game_server()
                .create_new_character(&cast::<ClientCreateNewCharacterPacket>(packet).data, client);
        } else if packet_type == PacketType::DestroyCharacter {
            let id = cast::<ClientDestroyCharacterPacket>(packet)
                .base
                .id
                .borrow()
                .clone();
            self.game_server().destroy_character(id, client);
        } else if packet_type == PacketType::EnterBase {
            self.game_server().base_enter(
                BaseId::new(cast::<ClientEnterBasePacket>(packet).base.value.get()),
                client,
            );
        } else if packet_type == PacketType::MunitionCollision {
            let received = cast::<ClientMunitionCollisionPacket>(packet);
            let info = MunitionCollisionInfo::new();

            info.munition.set(received.munition.get());
            info.attacker.set(received.attacker.get());
            info.target.set(received.target.get());
            info.target_sub_object.set(received.sub_object.get());
            self.game_server().munition_collision(&info, client);
        } else if packet_type == PacketType::MissionResponse {
            let received = cast::<ClientMissionResponsePacket>(packet);
            self.game_server().mission_response(
                received.id.get(),
                received.kind.get(),
                received.accepted.get(),
                client,
            );
        } else if packet_type == PacketType::GameflowSelectObject {
            self.game_server().select_gameflow_object(
                cast::<ClientGameflowSelectObjectPacket>(packet)
                    .base
                    .value
                    .get(),
                client,
            );
        } else if packet_type == PacketType::BadlandsObjectCollision {
            let received = cast::<ClientBadlandsObjectCollisionPacket>(packet);
            let info = BadlandsCollisionInfo {
                mine: received.mine.get(),
                object: received.object.get(),
            };
            self.game_server().badlands_collision(info, client);
        } else if packet_type == PacketType::ObjectCollision {
            let received = cast::<ClientObjectCollisionPacket>(packet);
            let info = ObjectCollisionInfo {
                attacker: received.attacker.get(),
                target: received.target.get(),
                target_sub_object: received.sub_object.get(),
                damage: received.damage.get(),
            };
            self.game_server().object_collision(info, client);
        } else if packet_type == PacketType::ExitBase {
            self.game_server().base_exit(
                BaseId::new(cast::<ClientExitBasePacket>(packet).base.value.get()),
                client,
            );
        } else if packet_type == PacketType::EnterLocation {
            self.game_server().location_enter(
                RoomId::new(cast::<ClientEnterLocationPacket>(packet).base.value.get()),
                client,
            );
        } else if packet_type == PacketType::ExitLocation {
            self.game_server().location_exit(
                RoomId::new(cast::<ClientExitLocationPacket>(packet).base.value.get()),
                client,
            );
        } else if packet_type == PacketType::RequestBaseInfo {
            let received = cast::<ClientRequestBaseInfoPacket>(packet);
            self.game_server().base_info_request(
                BaseId::new(received.base.id.get()),
                client,
                received.base.enter.get(),
            );
        } else if packet_type == PacketType::RequestLocationInfo {
            let received = cast::<ClientRequestLocationInfoPacket>(packet);
            self.game_server().location_info_request(
                RoomId::new(received.base.id.get()),
                client,
                received.base.enter.get(),
            );
        } else if packet_type == PacketType::RequestEvent {
            let received = cast::<ClientRequestEventPacket>(packet);
            self.game_server().request_event(
                received.request_type.get(),
                received.ship.get(),
                received.target.get(),
                received.next_ring.get(),
                received.no_timeout.get(),
                client,
            );
        } else if packet_type == PacketType::RequestCancel {
            let received = cast::<ClientRequestCancelPacket>(packet);
            self.game_server().request_cancel(
                received.request_type.get(),
                received.ship.get(),
                received.target.get(),
                client,
            );
        } else if packet_type == PacketType::RequestUseItem {
            let received = cast::<ClientRequestUseItemPacket>(packet);
            let info = UseItemRequest {
                ship: received.ship.get(),
                id: received.id.get(),
                count: received.count.get(),
            };
            self.game_server().request_use_item(info, client);
        } else if packet_type == PacketType::RequestInvincibility {
            let received = cast::<ClientRequestInvincibilityPacket>(packet);
            self.game_server().request_invincibility(
                received.ship.get(),
                received.enable.get(),
                received.reason.get(),
                client,
            );
        } else if packet_type == PacketType::CargoScan {
            let received = cast::<ClientCargoScanPacket>(packet);
            self.game_server().scan_cargo(
                ObjectId::new(received.base.first.get()),
                ObjectId::new(received.base.second.get()),
                client,
            );
        } else if packet_type == PacketType::SystemSwitchOutComplete {
            self.game_server().system_switch_out_complete(
                ObjectId::new(
                    cast::<ClientSystemSwitchOutCompletePacket>(packet)
                        .base
                        .value
                        .get(),
                ),
                client,
            );
        } else if packet_type == PacketType::RequestLaunch {
            self.game_server().player_launch(
                ObjectId::new(cast::<ClientRequestLaunchPacket>(packet).base.value.get()),
                client,
            );
        } else if packet_type == PacketType::RequestCreateShip {
            self.game_server().request_create_ship(client);
        } else if packet_type == PacketType::RtcDone {
            self.game_server()
                .rtc_done(cast::<ClientRtcDonePacket>(packet).base.value.get());
        } else if packet_type == PacketType::AbortMission {
            self.game_server().abort_mission(client);
        } else if packet_type == PacketType::LaunchComplete {
            let received = cast::<ClientLaunchCompletePacket>(packet);
            self.game_server().launch_complete(
                ObjectId::new(received.base.first.get()),
                ObjectId::new(received.base.second.get()),
                client,
            );
        } else if packet_type == PacketType::JumpInComplete {
            let received = cast::<ClientJumpInCompletePacket>(packet);
            self.game_server()
                .jump_in_complete(ObjectId::new(received.base.second.get()), client);
        } else if packet_type == PacketType::Hail {
            let received = cast::<ClientHailPacket>(packet);
            self.game_server().hail(
                ObjectId::new(received.base.first.get()),
                ObjectId::new(received.base.second.get()),
                client,
            );
        } else if packet_type == PacketType::RequestCollisionGroups {
            let groups = cast::<ClientRequestCollisionGroupsPacket>(packet)
                .base
                .groups
                .borrow()
                .clone();
            self.game_server().request_collision_groups(&groups, client);
        } else if packet_type == PacketType::RequestHullStatus {
            self.game_server().request_hull_status(
                cast::<ClientRequestHullStatusPacket>(packet)
                    .base
                    .value
                    .get(),
                client,
            );
        } else if packet_type == PacketType::RequestDifficultyScale {
            self.game_server().request_difficulty_scale(
                cast::<ClientRequestDifficultyScalePacket>(packet)
                    .base
                    .value
                    .get(),
                client,
            );
        }
    }
}

pub fn client_stub_send_packet<This: ClientStub + ?Sized>(
    _this: &This,
    _client: ClientId,
    _packet: Option<&Rc<dyn Packet>>,
) {
    abstract_member("SendPacket")
}

pub fn client_stub_startup<This: ClientStub + ?Sized>(
    _this: &This,
    _max_players: u32,
    _port: u32,
) -> bool {
    abstract_member("Startup")
}

pub fn client_stub_shutdown<This: ClientStub + ?Sized>(_this: &This) {
    abstract_member("Shutdown")
}

pub fn client_stub_dispatch_messages<This: ClientStub + ?Sized>(_this: &This) {
    abstract_member("DispatchMessages")
}

pub fn client_stub_drop_client<This: ClientStub + ?Sized>(_this: &This, _client: ClientId) {
    abstract_member("DropClient")
}

pub fn client_stub_get_link_saturation<This: ClientStub + ?Sized>(
    _this: &This,
    _client: ClientId,
) -> f64 {
    abstract_member("GetLinkSaturation")
}

pub fn client_stub_send_fire_weapon<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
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
        send(this, client, packet);
    }
}

pub fn client_stub_send_activate_equipment<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    request: &Rc<ActivateEquipmentRequest>,
) {
    if let Some(packet) =
        new_packet::<CommonActivateEquipmentPacket, This>(this, PacketType::ActivateEquipment)
    {
        packet.ship.set(request.ship.get());
        packet.id.set(request.id.get());
        packet.activate.set(request.activate.get());
        send(this, client, packet);
    }
}

pub fn client_stub_send_activate_cruise<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    request: &Rc<ActivateCruiseRequest>,
) {
    if let Some(packet) =
        new_packet::<CommonActivateCruisePacket, This>(this, PacketType::ActivateCruise)
    {
        packet.ship.set(request.ship.get());
        packet.activate.set(request.activate.get());
        packet.disrupted.set(request.disrupted.get());
        send(this, client, packet);
    }
}

pub fn client_stub_send_activate_thrusters<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    request: &Rc<ActivateThrustersRequest>,
) {
    if let Some(packet) =
        new_packet::<CommonActivateThrustersPacket, This>(this, PacketType::ActivateThrusters)
    {
        packet.ship.set(request.ship.get());
        packet.activate.set(request.activate.get());
        send(this, client, packet);
    }
}

pub fn client_stub_send_set_target<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    request: &Rc<SetTargetRequest>,
) {
    if let Some(packet) = new_packet::<CommonSetTargetPacket, This>(this, PacketType::SetTarget) {
        packet.ship.set(request.ship.get());
        packet.target.set(request.target.get());
        packet.slot.set(request.slot.get());
        packet.sub_object_id.set(request.sub_object_id.get());
        send(this, client, packet);
    }
}

pub fn client_stub_send_tractor_objects<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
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
        send(this, client, packet);
    }
}

pub fn client_stub_send_go_tradelane<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    request: &Rc<GoTradelaneRequest>,
) {
    if let Some(packet) = new_packet::<CommonGoTradelanePacket, This>(this, PacketType::GoTradelane)
    {
        packet.ship.set(request.ship.get());
        packet.first_ring.set(request.first_ring.get());
        packet.second_ring.set(request.second_ring.get());
        packet.instant.set(request.instant.get());
        send(this, client, packet);
    }
}

pub fn client_stub_send_stop_tradelane<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    ship: ObjectId,
    _first_ring: ObjectId,
) {
    if let Some(packet) =
        new_packet::<CommonStopTradelanePacket, This>(this, PacketType::StopTradelane)
    {
        packet.ship.set(ship);
        send(this, client, packet);
    }
}

pub fn client_stub_send_jettison_cargo<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    request: &Rc<JettisonCargoRequest>,
) {
    if let Some(packet) =
        new_packet::<CommonJettisonCargoPacket, This>(this, PacketType::JettisonCargo)
    {
        packet.ship.set(request.ship.get());
        packet.slot.set(request.slot.get());
        packet.count.set(request.count.get());
        send(this, client, packet);
    }
}

pub fn client_stub_send_update_object<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    update: &Rc<SimpleObjectUpdateInfo>,
) {
    if let Some(packet) =
        new_packet::<CommonUpdateObjectPacket, This>(this, PacketType::UpdateObject)
    {
        let mut data = packet.data.get();
        let direction = update.direction.get();
        data.orientation = PacketQuaternion::new_f32_f32_f32_f32(
            direction.w,
            direction.x,
            direction.y,
            direction.z,
        );
        let position = update.position.get();
        data.position = PacketVector::new(position.x, position.y, position.z);
        data.timestamp = update.timestamp.get();
        data.object_id = update.object_id.get();
        data.state = update.state.get();
        data.throttle = update.throttle.get();
        packet.data.set(data);
        send(this, client, packet);
    }
}

pub fn client_stub_send_set_weapon_group<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    groups: String,
) {
    if let Some(packet) =
        new_packet::<CommonSetWeaponGroupPacket, This>(this, PacketType::SetWeaponGroup)
    {
        *packet.groups.borrow_mut() = groups;
        send(this, client, packet);
    }
}

pub fn client_stub_send_set_visited_state<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    visits: &[VisitEntry],
) {
    if let Some(packet) =
        new_packet::<CommonSetVisitedStatePacket, This>(this, PacketType::SetVisitedState)
    {
        packet.visits.borrow_mut().extend_from_slice(visits);
        send(this, client, packet);
    }
}

pub fn client_stub_send_request_best_path<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    path: &Rc<BestPath>,
) {
    if let Some(packet) =
        new_packet::<CommonRequestBestPathPacket, This>(this, PacketType::RequestBestPath)
    {
        packet.path.copy_from(path);
        send(this, client, packet);
    }
}

pub fn client_stub_send_request_player_stats<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    stats: &Rc<PlayerStats>,
) {
    if let Some(packet) =
        new_packet::<CommonRequestPlayerStatsPacket, This>(this, PacketType::RequestPlayerStats)
    {
        packet.is_answer.set(true);
        packet.stats.copy_from(stats);
        send(this, client, packet);
    }
}

pub fn client_stub_send_pop_up_dialog<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    title: &Rc<FormattedText>,
    text: &Rc<FormattedText>,
    buttons: DialogButtons,
) {
    if let Some(packet) = new_packet::<CommonPopUpDialogPacket, This>(this, PacketType::PopUpDialog)
    {
        packet.title.copy_from(title);
        packet.text.copy_from(text);
        packet.set_buttons(buttons);
        send(this, client, packet);
    }
}

pub fn client_stub_send_request_group_positions<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    positions: &[GroupPosition],
) {
    if let Some(packet) = new_packet::<CommonRequestGroupPositionsPacket, This>(
        this,
        PacketType::RequestGroupPositions,
    ) {
        packet.positions.borrow_mut().extend_from_slice(positions);
        send(this, client, packet);
    }
}

pub fn client_stub_send_set_mission_log<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    log: &Rc<MissionLogData>,
) {
    if let Some(packet) =
        new_packet::<CommonSetMissionLogPacket, This>(this, PacketType::SetMissionLog)
    {
        packet.log.copy_from(log);
        send(this, client, packet);
    }
}

pub fn client_stub_send_set_interface_state<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    state: InterfaceState,
) {
    if let Some(packet) =
        new_packet::<CommonSetInterfaceStatePacket, This>(this, PacketType::SetInterfaceState)
    {
        packet.state.set(state);
        send(this, client, packet);
    }
}

pub fn client_stub_send_request_rank_level<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    level: i32,
) {
    if let Some(packet) =
        new_packet::<CommonRequestRankLevelPacket, This>(this, PacketType::RequestRankLevel)
    {
        packet.level.set(level);
        send(this, client, packet);
    }
}

pub fn client_stub_player_initiate_trade<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    target: ObjectId,
) {
    if let Some(packet) = new_packet::<CommonPlayerTradePacket, This>(this, PacketType::PlayerTrade)
    {
        packet.event.set(PlayerTradeEvent::Initiate);
        packet.target.set(target.value);
        send(this, client, packet);
    }
}

pub fn client_stub_player_terminate_trade<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    result: TradeResult,
) {
    if let Some(packet) = new_packet::<CommonPlayerTradePacket, This>(this, PacketType::PlayerTrade)
    {
        packet.event.set(PlayerTradeEvent::Terminate);
        packet.reason.set(result);
        send(this, client, packet);
    }
}

pub fn client_stub_player_accept_trade<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    target: ObjectId,
    accept: bool,
) {
    if let Some(packet) = new_packet::<CommonPlayerTradePacket, This>(this, PacketType::PlayerTrade)
    {
        packet.event.set(PlayerTradeEvent::Accept);
        packet.target.set(target.value);
        packet.accept.set(accept);
        send(this, client, packet);
    }
}

pub fn client_stub_player_set_trade_money<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    target: ObjectId,
    money: u32,
) {
    if let Some(packet) = new_packet::<CommonPlayerTradePacket, This>(this, PacketType::PlayerTrade)
    {
        packet.event.set(PlayerTradeEvent::SetMoney);
        packet.money.set(money);
        packet.target.set(target.value);
        send(this, client, packet);
    }
}

pub fn client_stub_player_add_trade_equipment<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    target: ObjectId,
    item: &Rc<EquipmentItem>,
) {
    if let Some(packet) = new_packet::<CommonPlayerTradePacket, This>(this, PacketType::PlayerTrade)
    {
        packet.event.set(PlayerTradeEvent::AddEquipment);
        packet.archetype_id.set(item.get_archetype_id());
        packet.count.set(item.get_count() as u32);
        packet.status.set(item.status.get());
        packet.target.set(target.value);
        packet.id.set(item.get_id());
        send(this, client, packet);
    }
}

pub fn client_stub_player_remove_trade_equipment<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    target: ObjectId,
    item: &Rc<EquipmentItem>,
) {
    if let Some(packet) = new_packet::<CommonPlayerTradePacket, This>(this, PacketType::PlayerTrade)
    {
        packet.event.set(PlayerTradeEvent::RemoveEquipment);
        packet.archetype_id.set(item.get_archetype_id());
        packet.count.set(item.get_count() as u32);
        packet.target.set(target.value);
        packet.id.set(item.get_id());
        send(this, client, packet);
    }
}

pub fn client_stub_player_request_trade<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    target: ObjectId,
) {
    if let Some(packet) = new_packet::<CommonPlayerTradePacket, This>(this, PacketType::PlayerTrade)
    {
        packet.event.set(PlayerTradeEvent::Request);
        packet.target.set(target.value);
        send(this, client, packet);
    }
}

pub fn client_stub_player_stop_trade_request<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    target: ObjectId,
) {
    if let Some(packet) = new_packet::<CommonPlayerTradePacket, This>(this, PacketType::PlayerTrade)
    {
        packet.event.set(PlayerTradeEvent::StopRequest);
        packet.target.set(target.value);
        send(this, client, packet);
    }
}

pub fn client_stub_connect_response<This: ClientStub + ?Sized>(_this: &This, _client: ClientId) {}

pub fn client_stub_send_login_response<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    packet: &Rc<LoginResponsePacket>,
) {
    send(this, client, packet.clone());
}

pub fn client_stub_send_character_info<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    packet: &Rc<CharacterListPacket>,
) {
    let Some(sent) = new_packet::<ServerCharacterInfoPacket, This>(this, PacketType::CharacterInfo)
    else {
        return;
    };

    let mut characters = Vec::new();

    let infos = packet.characters.borrow().clone();
    for from in &infos {
        let copy = ServerCharacterInfoPacketCharacter::new();

        *copy.id.borrow_mut() = from.id.borrow().clone();
        copy.is_new_game.set(from.is_restart.get());
        copy.is_auto_save.set(from.is_auto_save.get());
        copy.in_use.set(from.in_use.get());
        *copy.name.borrow_mut() = from.name.borrow().clone();
        *copy.description.borrow_mut() = from.description.borrow().clone();
        copy.description_string_id.set(from.description_ids.get());
        copy.time_low.set(from.file_time_low.get());
        copy.time_high.set(from.file_time_high.get());
        copy.ship.set(from.ship_archetype.get());
        copy.money.set(from.money.get());
        copy.system.set(from.system.get());
        copy.base_2.set(from.base_2.get());
        copy.room.set(from.room.get());
        copy.voice.set(from.voice.get());
        copy.rank.set(from.rank.get());
        copy.hull_status.set(from.hull_status.get());

        let comm_costume = PacketCostume::new();
        *copy.comm_costume.borrow_mut() = Some(comm_costume.clone());
        comm_costume.copy_from(&from.comm_costume.borrow());
        let base_costume = PacketCostume::new();
        *copy.base_costume.borrow_mut() = Some(base_costume.clone());
        base_costume.copy_from(&from.base_costume.borrow());

        let equipment = from.equipment.equip.borrow().clone();
        for equipment_item in &equipment {
            let item = PacketEquipItem::from_equipment_item(equipment_item);

            item.temporary.set(equipment_item.temporary.get());
            if item.hardpoint.borrow().is_none() {
                PacketEquipItem::set_hardpoint(&item, &equipment_item.get_hardpoint().value());
            }
            copy.equipment.add(&item);
        }

        copy.collision_groups
            .borrow_mut()
            .extend_from_slice(&from.collision_groups.borrow());
        characters.push(copy);
    }

    sent.set_characters(&characters);
    sent.failed_saves.set(packet.failed_saves.get());
    send(this, client, sent);
}

pub fn client_stub_send_character_select_verified<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    packet: &Rc<CharacterSelectVerifiedPacket>,
) {
    send(this, client, packet.clone());
}

pub fn client_stub_send_set_start_room<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    base: BaseId,
    room: RoomId,
) {
    if let Some(packet) =
        new_packet::<ServerSetStartRoomPacket, This>(this, PacketType::SetStartRoom)
    {
        packet.base.first.set(base.value);
        packet.base.second.set(room.value);
        send(this, client, packet);
    }
}

pub fn client_stub_send_destroy_character<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    room: RoomId,
    id: u32,
) {
    if let Some(packet) = new_packet::<ServerGameflowDestroyCharacterPacket, This>(
        this,
        PacketType::GameflowDestroyCharacter,
    ) {
        packet.base.first.set(room.value);
        packet.base.second.set(id);
        send(this, client, packet);
    }
}

pub fn client_stub_send_update_character<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    character: &Rc<CharacterProperties>,
) {
    if let Some(packet) = new_packet::<ServerGameflowUpdateCharacterPacket, This>(
        this,
        PacketType::GameflowUpdateCharacter,
    ) {
        packet.character.copy_from(character);
        send(this, client, packet);
    }
}

pub fn client_stub_send_complete_character_list<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    room: RoomId,
) {
    if let Some(packet) = new_packet::<ServerGameflowCompleteCharacterListPacket, This>(
        this,
        PacketType::GameflowCompleteCharacterList,
    ) {
        packet.base.value.set(room.value);
        send(this, client, packet);
    }
}

pub fn client_stub_send_script_behavior<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    behavior: &Rc<ScriptBehavior>,
) {
    if let Some(packet) = new_packet::<ServerGameflowScriptBehaviorPacket, This>(
        this,
        PacketType::GameflowScriptBehavior,
    ) {
        packet.behavior.copy_from(behavior);
        send(this, client, packet);
    }
}

pub fn client_stub_send_destroy_script_behavior<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    room: RoomId,
    id: u32,
) {
    if let Some(packet) = new_packet::<ServerGameflowDestroyScriptBehaviorPacket, This>(
        this,
        PacketType::GameflowDestroyScriptBehavior,
    ) {
        packet.base.first.set(room.value);
        packet.base.second.set(id);
        send(this, client, packet);
    }
}

pub fn client_stub_send_complete_script_behavior_list<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    room: RoomId,
) {
    if let Some(packet) = new_packet::<ServerGameflowCompleteScriptBehaviorListPacket, This>(
        this,
        PacketType::GameflowCompleteScriptBehaviorList,
    ) {
        packet.base.value.set(room.value);
        send(this, client, packet);
    }
}

pub fn client_stub_send_update_ambient_script<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    script: &Rc<AmbientScriptProperties>,
) {
    if let Some(packet) = new_packet::<ServerGameflowUpdateAmbientScriptPacket, This>(
        this,
        PacketType::GameflowUpdateAmbientScript,
    ) {
        packet.script.copy_from(script);
        send(this, client, packet);
    }
}

pub fn client_stub_send_destroy_ambient_script<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    room: RoomId,
    id: u32,
) {
    if let Some(packet) = new_packet::<ServerGameflowDestroyAmbientScriptPacket, This>(
        this,
        PacketType::GameflowDestroyAmbientScript,
    ) {
        packet.base.first.set(room.value);
        packet.base.second.set(id);
        send(this, client, packet);
    }
}

pub fn client_stub_send_complete_ambient_script_list<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    room: RoomId,
) {
    if let Some(packet) = new_packet::<ServerGameflowCompleteAmbientScriptListPacket, This>(
        this,
        PacketType::GameflowCompleteAmbientScriptList,
    ) {
        packet.base.value.set(room.value);
        send(this, client, packet);
    }
}

pub fn client_stub_send_destroy_mission_computer<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    base: BaseId,
    id: u32,
) {
    if let Some(packet) = new_packet::<ServerGameflowDestroyMissionComputerPacket, This>(
        this,
        PacketType::GameflowDestroyMissionComputer,
    ) {
        packet.base.first.set(base.value);
        packet.base.second.set(id);
        send(this, client, packet);
    }
}

pub fn client_stub_send_update_mission_computer<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    mission: &Rc<MissionVendorProperties>,
) {
    if let Some(packet) = new_packet::<ServerGameflowUpdateMissionComputerPacket, This>(
        this,
        PacketType::GameflowUpdateMissionComputer,
    ) {
        packet.mission.copy_from(mission);
        send(this, client, packet);
    }
}

pub fn client_stub_send_complete_mission_computer_list<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    base: BaseId,
) {
    if let Some(packet) = new_packet::<ServerGameflowCompleteMissionComputerListPacket, This>(
        this,
        PacketType::GameflowCompleteMissionComputerList,
    ) {
        packet.base.value.set(base.value);
        send(this, client, packet);
    }
}

pub fn client_stub_send_mission_vendor_acceptance<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    acceptance: &Rc<MissionVendorAcceptance>,
) {
    if let Some(packet) = new_packet::<ServerGameflowMissionVendorAcceptancePacket, This>(
        this,
        PacketType::GameflowMissionVendorAcceptance,
    ) {
        packet.acceptance.copy_from(acceptance);
        send(this, client, packet);
    }
}

pub fn client_stub_send_mission_vendor_why_empty<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    reason: MissionVendorEmptyReason,
) {
    if let Some(packet) = new_packet::<ServerGameflowMissionVendorWhyEmptyPacket, This>(
        this,
        PacketType::GameflowMissionVendorWhyEmpty,
    ) {
        packet.reason.set(reason);
        send(this, client, packet);
    }
}

pub fn client_stub_send_destroy_news_broadcast<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    base: BaseId,
    id: u32,
) {
    if let Some(packet) = new_packet::<ServerGameflowDestroyNewsBroadcastPacket, This>(
        this,
        PacketType::GameflowDestroyNewsBroadcast,
    ) {
        packet.base.first.set(base.value);
        packet.base.second.set(id);
        send(this, client, packet);
    }
}

pub fn client_stub_send_update_news_broadcast<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    news: &Rc<NewsBroadcastProperties>,
) {
    if let Some(packet) = new_packet::<ServerGameflowUpdateNewsBroadcastPacket, This>(
        this,
        PacketType::GameflowUpdateNewsBroadcast,
    ) {
        packet.news.copy_from(news);
        send(this, client, packet);
    }
}

pub fn client_stub_send_complete_news_broadcast_list<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    base: BaseId,
) {
    if let Some(packet) = new_packet::<ServerGameflowCompleteNewsBroadcastListPacket, This>(
        this,
        PacketType::GameflowCompleteNewsBroadcastList,
    ) {
        packet.base.value.set(base.value);
        send(this, client, packet);
    }
}

pub fn client_stub_send_create_solar<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    creation: &Rc<SolarCreateInfo>,
) {
    let Some(packet) = new_packet::<ServerCreateSolarPacket, This>(this, PacketType::CreateSolar)
    else {
        return;
    };

    let object: Rc<dyn CreateObjectPacket> = packet.clone();
    let info: Rc<dyn EquippedObjectCreateInfo> = creation.clone();
    ClientStubBase::set_create_object(&object, &info);
    packet.flagged.set(creation.base.flagged.get());

    if !GameMode::is_single_player() {
        let reputation = packet.base.reputation.get();
        let mut affiliation = packet.affiliation.get();
        ReputationVibe::get_affiliation(reputation, &mut affiliation, false);
        packet.affiliation.set(affiliation);
        let mut attitude = packet.attitude.get();
        ReputationVibe::attitude_towards(
            reputation,
            creation.observer_reputation.get(),
            &mut attitude,
        );
        packet.attitude.set(attitude);

        let mut name = None;
        ReputationVibe::get_name(
            reputation,
            &packet.first_name,
            &packet.second_name,
            &mut name,
        );
    }

    send(this, client, packet);
}

pub fn client_stub_send_create_ship<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    creation: &Rc<ShipCreateInfo>,
) {
    let Some(packet) = new_packet::<ServerCreateShipPacket, This>(this, PacketType::CreateShip)
    else {
        return;
    };

    let object: Rc<dyn CreateObjectPacket> = packet.clone();
    let info: Rc<dyn EquippedObjectCreateInfo> = creation.clone();
    ClientStubBase::set_create_object(&object, &info);
    packet.using_tradelane.set(creation.using_tradelane.get());
    packet.owner_player.set(creation.owner_player.get());
    packet.rank.set(creation.rank.get() as u8);
    let velocity = creation.velocity.get();
    packet
        .velocity
        .set(PacketVector::new(velocity.x, velocity.y, velocity.z));
    packet.flagged.set(creation.base.flagged.get());
    packet.group_id.set(creation.group_id.get() as u16);

    if !GameMode::is_single_player() {
        let first_name = FormattedText::new();
        let second_name = FormattedText::new();
        let mut name = None;

        let reputation = packet.base.reputation.get();
        ReputationVibe::get_name(reputation, &first_name, &second_name, &mut name);
        if name.as_deref().is_some_and(|name| !name.is_empty()) {
            packet.set_name(name.as_deref());
        } else {
            packet.first_name.copy_from(&first_name);
            packet.second_name.copy_from(&second_name);
        }

        let mut affiliation = packet.affiliation.get();
        ReputationVibe::get_affiliation(reputation, &mut affiliation, false);
        packet.affiliation.set(affiliation);
        let mut attitude = packet.attitude.get();
        ReputationVibe::attitude_towards(reputation, creation.player_vibe.get(), &mut attitude);
        packet.attitude.set(attitude);
    }

    send(this, client, packet);
}

pub fn client_stub_send_create_loot<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    packet: &Rc<CreateLootPacket>,
) {
    let Some(sent) = new_packet::<ServerCreateLootPacket, This>(this, PacketType::CreateLoot)
    else {
        return;
    };

    sent.owner_id.set(packet.owner_id.get());
    sent.reason.set(packet.kind.get());

    let items = packet.items.borrow().clone();
    for item_index in 0..packet.count.get() as u32 {
        let from = &items[item_index as usize];
        let mut item = ServerCreateLootPacketItem::new();

        item.id = from.id.get();
        item.contents_archetype_id = from.contents_archetype_id.get();
        item.contents_hit_points = from.contents_hit_points.get();
        item.units = from.units.get() as u16;
        item.archetype_id = from.archetype_id.get();
        item.hit_points = from.hit_points.get();
        item.name = from.name.get();
        let position = from.position.get();
        item.position = PacketVector::new(position.x, position.y, position.z);
        let velocity = from.velocity.get();
        item.velocity = PacketVector::new(velocity.x, velocity.y, velocity.z);
        let orientation = from.orientation.get();
        item.orientation = PacketQuaternion::new_f32_f32_f32_f32(
            orientation.w,
            orientation.y,
            orientation.x,
            orientation.z,
        );
        item.flagged = from.flagged.get();
        item.temporary = from.temporary.get();
        sent.add_item(item);
    }

    send(this, client, sent);
}

pub fn client_stub_send_create_mine<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    packet: &Rc<CreateMinePacket>,
) {
    send(this, client, packet.clone());
}

pub fn client_stub_send_create_guided<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    packet: &Rc<CreateGuidedPacket>,
) {
    send(this, client, packet.clone());
}

pub fn client_stub_send_create_counter_measure<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    packet: &Rc<CreateMinePacket>,
) {
    packet.set_type(PacketType::CreateCountermeasure);
    send(this, client, packet.clone());
}

pub fn client_stub_send_explode_asteroid_mine<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    packet: &Rc<ExplodeAsteroidMinePacket>,
) {
    send(this, client, packet.clone());
}

pub fn client_stub_send_destroy_object<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    packet: &Rc<DestroyObjectPacket>,
) {
    send(this, client, packet.clone());
}

pub fn client_stub_send_activate_object<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    packet: &Rc<ActivateObjectPacket>,
) {
    send(this, client, packet.clone());
}

pub fn client_stub_send_damage_object<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    object: ObjectId,
    damage: &Rc<DamageList>,
) {
    if let Some(packet) =
        new_packet::<ServerDamageObjectPacket, This>(this, PacketType::DamageObject)
    {
        packet.object.set(object);
        packet.set_damage(damage);
        send(this, client, packet);
    }
}

pub fn client_stub_send_item_tractored<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    packet: &Rc<ItemTractoredPacket>,
) {
    send(this, client, packet.clone());
}

pub fn client_stub_send_use_item<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    packet: &Rc<UseItemPacket>,
) {
    send(this, client, packet.clone());
}

pub fn client_stub_send_set_hull_status<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    status: f32,
) {
    if let Some(packet) =
        new_packet::<ServerSetHullStatusPacket, This>(this, PacketType::SetHullStatus)
    {
        packet.base.value.set(status);
        send(this, client, packet);
    }
}

pub fn client_stub_send_set_collision_groups<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    groups: &[CollisionGroupState],
) {
    if let Some(packet) =
        new_packet::<ServerSetCollisionGroupsPacket, This>(this, PacketType::SetCollisionGroups)
    {
        packet.base.groups.borrow_mut().extend_from_slice(groups);
        send(this, client, packet);
    }
}

pub fn client_stub_send_burn_fuse<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    packet: &Rc<BurnFusePacket>,
) {
    send(this, client, packet.clone());
}

pub fn client_stub_send_formation_update<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    ship: ObjectId,
    offset: &mut Vector,
) {
    if let Some(packet) =
        new_packet::<ServerFormationUpdatePacket, This>(this, PacketType::FormationUpdate)
    {
        packet.ship.set(ship);
        packet
            .offset
            .set(PacketVector::new(offset.x, offset.y, offset.z));
        send(this, client, packet);
    }
}

pub fn client_stub_send_set_directive<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    packet: &Rc<SetDirectivePacket>,
) {
    send(this, client, packet.clone());
}

pub fn client_stub_send_mark_object<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    object: ObjectId,
    marked: bool,
) {
    if let Some(packet) = new_packet::<ServerMarkObjectPacket, This>(this, PacketType::MarkObject) {
        packet.object.set(object);
        packet.marked.set(marked);
        send(this, client, packet);
    }
}

pub fn client_stub_send_remote_object_cargo_update<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    ship_id: ObjectId,
    cargo: &Rc<EquipmentItemVector>,
) {
    if let Some(packet) = new_packet::<ServerRemoteObjectCargoUpdatePacket, This>(
        this,
        PacketType::RemoteObjectCargoUpdate,
    ) {
        packet.ship.set(ship_id);
        ClientStubBase::add_equipment(&packet.base.equipment, cargo, false);
        send(this, client, packet);
    }
}

pub fn client_stub_send_object_cargo_update<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    object: ObjectId,
    item: &Rc<EquipmentItem>,
) {
    if let Some(packet) =
        new_packet::<ServerObjectCargoUpdatePacket, This>(this, PacketType::ObjectCargoUpdate)
    {
        packet.object.set(object);
        packet.id.set(item.get_id());
        packet.archetype_id.set(item.get_archetype_id());
        packet.count.set(item.get_count() as u16);
        packet.status.set(item.status.get());
        packet.temporary.set(item.temporary.get());
        send(this, client, packet);
    }
}

pub fn client_stub_send_scan_notify<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    scanner: ObjectId,
    good: GoodId,
) {
    if let Some(packet) = new_packet::<ServerScanNotifyPacket, This>(this, PacketType::ScanNotify) {
        packet.base.first.set(scanner.value);
        packet.base.second.set(good.value);
        send(this, client, packet);
    }
}

pub fn client_stub_send_system_switch_out<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    packet: &Rc<SystemSwitchOutPacket>,
) {
    send(this, client, packet.clone());
}

pub fn client_stub_send_system_switch_in<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    packet: &Rc<SystemSwitchInPacket>,
) {
    send(this, client, packet.clone());
}

pub fn client_stub_send_land<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    packet: &Rc<LandPacket>,
) {
    send(this, client, packet.clone());
}

pub fn client_stub_send_launch<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    packet: &Rc<LaunchPacket>,
) {
    send(this, client, packet.clone());
}

pub fn client_stub_send_request_create_ship_response<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    response: bool,
    ship: ObjectId,
) {
    if let Some(packet) = new_packet::<ServerRequestCreateShipResponsePacket, This>(
        this,
        PacketType::RequestCreateShipResponse,
    ) {
        packet.ship.set(ship);
        packet.response.set(response);
        send(this, client, packet);
    }
}

pub fn client_stub_send_set_ship_archetype<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    archetype_id: ArchetypeId,
) {
    if let Some(packet) =
        new_packet::<ServerSetShipArchetypePacket, This>(this, PacketType::SetShipArchetype)
    {
        packet.base.value.set(archetype_id.value);
        send(this, client, packet);
    }
}

pub fn client_stub_send_set_equipment<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    equipment: &Rc<EquipmentItemVector>,
) {
    if let Some(packet) =
        new_packet::<ServerSetEquipmentPacket, This>(this, PacketType::SetEquipment)
    {
        ClientStubBase::add_equipment(&packet.base.equipment, equipment, true);
        send(this, client, packet);
    }
}

pub fn client_stub_send_add_item<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    combined: bool,
    item: &Rc<EquipmentItem>,
) {
    if let Some(packet) = new_packet::<ServerSetAddItemPacket, This>(this, PacketType::SetAddItem) {
        packet.archetype_id.set(item.get_archetype_id());
        packet.id.set(item.get_id() as u32);
        packet.status.set(item.status.get());
        packet.count.set(item.get_count() as u32);
        packet.equipped.set(item.is_equipped());
        packet.temporary.set(item.temporary.get());
        packet.combined.set(combined);
        if !item.is_internal() {
            packet.set_hardpoint(&item.get_hardpoint().value());
        }
        send(this, client, packet);
    }
}

pub fn client_stub_send_remove_item<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    result: ItemRemoval,
    id: u16,
    count: u32,
) {
    if let Some(packet) =
        new_packet::<ServerSetRemoveItemPacket, This>(this, PacketType::SetRemoveItem)
    {
        packet.base.third.set(result.0 as u32);
        packet.base.first.set(id as u32);
        packet.base.second.set(count);
        send(this, client, packet);
    }
}

pub fn client_stub_send_set_cash<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    cash: u32,
) {
    if let Some(packet) = new_packet::<ServerSetCashPacket, This>(this, PacketType::SetCash) {
        packet.base.value.set(cash);
        send(this, client, packet);
    }
}

pub fn client_stub_send_set_reputation<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    packet: &Rc<SetReputationPacket>,
) {
    if let Some(sent) =
        new_packet::<ServerSetReputationPacket, This>(this, PacketType::SetReputation)
    {
        sent.reputation.set(packet.vibe.get() as u32);
        sent.affiliation.set(packet.affiliation.get());
        sent.first_name.copy_from(&packet.first_name);
        sent.second_name.copy_from(&packet.second_name);
        sent.set_name(packet.name.borrow().clone());
        ClientStubBase::add_relations(
            &mut sent.relations.borrow_mut(),
            &packet.relations.borrow(),
            packet.relation_count.get() as u32,
        );
        sent.attitude.set(packet.attitude.get());
        send(this, client, sent);
    }
}

pub fn client_stub_send_request_space_script<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    packet: &Rc<RequestSpaceScriptPacket>,
) {
    send(this, client, packet.clone());
}

pub fn client_stub_send_comm<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    comm: &CommMessage,
    to_player_ship: bool,
) {
    if let Some(packet) = new_packet::<ServerSendCommPacket, This>(this, PacketType::SendComm) {
        packet.sender.set(comm.sender);
        packet.receiver.set(comm.receiver);
        packet.voice.set(comm.voice);
        *packet.costume.borrow_mut() = comm.costume.clone();
        packet.name.set(comm.name);
        packet.set_lines(comm.lines, comm.line_count);
        packet.kind.set(comm.r#type);
        packet.radio_silence.set(comm.radio_silence);
        packet.has_costume.set(to_player_ship);
        send(this, client, packet);
    }
}

pub fn client_stub_send_neural_net_message<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    message: u32,
) {
    if let Some(packet) =
        new_packet::<ServerSendNeuroNetMessagePacket, This>(this, PacketType::SendNeuroNetMessage)
    {
        packet.base.value.set(message);
        send(this, client, packet);
    }
}

pub fn client_stub_send_set_mission_message<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    packet: &Rc<SetMissionMessagePacket>,
) {
    send(this, client, packet.clone());
}

pub fn client_stub_send_set_mission_objectives<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    packet: &Rc<SetMissionObjectivesPacket>,
) {
    send(this, client, packet.clone());
}

pub fn client_stub_send_set_mission_objective_state<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    packet: &Rc<SetMissionObjectiveStatePacket>,
) {
    send(this, client, packet.clone());
}

pub fn client_stub_send_mission_save_a<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    save_string_id: StringId,
) {
    if let Some(packet) =
        new_packet::<ServerMissionSaveAPacket, This>(this, PacketType::MissionSaveA)
    {
        packet.base.value.set(save_string_id.0);
        send(this, client, packet);
    }
}

pub fn client_stub_send_load_hint<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    costume: Costume,
) {
    if let Some(packet) = new_packet::<ServerLoadHintPacket, This>(this, PacketType::LoadHint) {
        *packet.costume.borrow_mut() = costume;
        send(this, client, packet);
    }
}

pub fn client_stub_send_dock_response<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    ship: ObjectId,
    r#type: ShipRequest,
    response: DockHostResponse,
    port: i32,
) {
    this.send_request_returned(client, ship, r#type, response.0 as i8, port as i8);
}

pub fn client_stub_send_formation_response<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    ship: ObjectId,
    response: FormationRequestResult,
) {
    this.send_request_returned(client, ship, ShipRequest::Formation, response.0 as i8, 0);
}

pub fn client_stub_send_set_camera<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    packet: &Rc<SetCameraPacket>,
) {
    send(this, client, packet.clone());
}

pub fn client_stub_send_revert_camera<This: ClientStub + ?Sized>(this: &This, client: ClientId) {
    if let Some(packet) =
        new_packet::<ServerRevertCameraPacket, This>(this, PacketType::RevertCamera)
    {
        send(this, client, packet);
    }
}

pub fn client_stub_send_set_music<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    music: ClientAudioMusicSet,
) {
    if let Some(packet) = new_packet::<ServerSetMusicPacket, This>(this, PacketType::SetMusic) {
        packet.space_music.set(music.space_music);
        packet.danger_music.set(music.danger_music);
        packet.battle_music.set(music.battle_music);
        packet.override_music.set(music.override_music);
        packet.play_once.set(music.play_once);
        packet.cross_fade_duration.set(music.cross_fade_duration);
        send(this, client, packet);
    }
}

pub fn client_stub_send_cancel_music<This: ClientStub + ?Sized>(this: &This, client: ClientId) {
    if let Some(packet) = new_packet::<ServerCancelMusicPacket, This>(this, PacketType::CancelMusic)
    {
        send(this, client, packet);
    }
}

pub fn client_stub_send_play_sound_effect<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    sound: u32,
) {
    if let Some(packet) =
        new_packet::<ServerPlaySoundEffectPacket, This>(this, PacketType::PlaySoundEffect)
    {
        packet.base.value.set(sound);
        send(this, client, packet);
    }
}

pub fn client_stub_send_player_list<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    name: Option<&str>,
    player: ClientId,
    quiet: bool,
) {
    if let Some(packet) = new_packet::<ServerPlayerListPacket, This>(this, PacketType::PlayerList) {
        packet.action.set(PlayerListAction::Joined);
        packet.quiet.set(quiet);
        packet.set_name(name, player);
        send(this, client, packet);
    }
}

pub fn client_stub_player_is_leaving_server<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    player: ClientId,
) {
    if let Some(packet) = new_packet::<ServerPlayerListPacket, This>(this, PacketType::PlayerList) {
        packet.action.set(PlayerListAction::Left);
        packet.set_name(None, player);
        send(this, client, packet);
    }
}

pub fn client_stub_send_ship_group<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    ship_id: ObjectId,
    group_id: u32,
) {
    if let Some(packet) = new_packet::<ServerMiscellaneousObjectUpdatePacket, This>(
        this,
        PacketType::MiscellaneousObjectUpdate,
    ) {
        packet.ship.set(Some(ship_id));
        packet.group.set(Some(group_id));
        send(this, client, packet);
    }
}

pub fn client_stub_send_group_mission<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    mission: u32,
    set_by: ClientId,
) {
    if let Some(packet) = new_packet::<ServerMiscellaneousObjectUpdatePacket, This>(
        this,
        PacketType::MiscellaneousObjectUpdate,
    ) {
        packet.mission.set(Some((mission, set_by)));
        send(this, client, packet);
    }
}

pub fn client_stub_send_message_of_the_day<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    motd: String,
) {
    if let Some(packet) = new_packet::<ServerMiscellaneousObjectUpdatePacket, This>(
        this,
        PacketType::MiscellaneousObjectUpdate,
    ) {
        *packet.message_of_the_day.borrow_mut() = Some(motd);
        send(this, client, packet);
    }
}

pub fn client_stub_send_ship_affiliation<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    ship_id: ObjectId,
    affiliation: ReputationGroupId,
) {
    if let Some(packet) = new_packet::<ServerMiscellaneousObjectUpdatePacket, This>(
        this,
        PacketType::MiscellaneousObjectUpdate,
    ) {
        packet.ship.set(Some(ship_id));
        packet.affiliation.set(Some(affiliation));
        send(this, client, packet);
    }
}

pub fn client_stub_send_player_rank<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    player: ClientId,
    rank: u32,
) {
    if let Some(packet) = new_packet::<ServerMiscellaneousObjectUpdatePacket, This>(
        this,
        PacketType::MiscellaneousObjectUpdate,
    ) {
        packet.player.set(Some(player));
        packet.rank.set(Some(rank as u16));
        send(this, client, packet);
    }
}

pub fn client_stub_send_player_group<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    player: ClientId,
    group_id: u32,
) {
    if let Some(packet) = new_packet::<ServerMiscellaneousObjectUpdatePacket, This>(
        this,
        PacketType::MiscellaneousObjectUpdate,
    ) {
        packet.player.set(Some(player));
        packet.group.set(Some(group_id));
        send(this, client, packet);
    }
}

pub fn client_stub_send_player_system<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    player: ClientId,
    system: SystemId,
) {
    if let Some(packet) = new_packet::<ServerMiscellaneousObjectUpdatePacket, This>(
        this,
        PacketType::MiscellaneousObjectUpdate,
    ) {
        packet.player.set(Some(player));
        packet.system.set(Some(system));
        send(this, client, packet);
    }
}

pub fn client_stub_send_formation_members<This: ClientStub + ?Sized>(
    this: &This,
    client: ClientId,
    members: &mut [ObjectId],
) {
    if let Some(packet) = new_packet::<ServerMiscellaneousObjectUpdatePacket, This>(
        this,
        PacketType::MiscellaneousObjectUpdate,
    ) {
        if !members.is_empty() {
            *packet.formation.borrow_mut() = Some(members.to_owned());
        }
        send(this, client, packet);
    }
}

pub fn client_stub_dispatch_chat<This: ClientStub + ?Sized>(
    this: &This,
    recipient: ChatId,
    from: ChatId,
    size: u32,
    rdl: Option<&mut [u8]>,
) {
    if let Some(packet) = new_packet::<CommonChatMessagePacket, This>(this, PacketType::ChatMessage)
    {
        packet.set_message(rdl.as_deref(), size);
        packet.to.set(recipient);
        packet.from.set(from);
        send(this, recipient.client(), packet);
    }
}
