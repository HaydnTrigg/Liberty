use crate::common::AmbientScriptProperties;
use crate::common::ArchetypeId;
use crate::common::BaseId;
use crate::common::CharacterProperties;
use crate::common::ClientId;
use crate::common::CollisionGroupState;
use crate::common::Costume;
use crate::common::DamageList;
use crate::common::EquipmentItem;
use crate::common::EquipmentItemVector;
use crate::common::FormationRequestResult;
use crate::common::FormattedText;
use crate::common::GoodId;
use crate::common::ItemRemoval;
use crate::common::MissionVendorAcceptance;
use crate::common::MissionVendorProperties;
use crate::common::NewsBroadcastProperties;
use crate::common::ObjectId;
use crate::common::ReputationGroupId;
use crate::common::RoomId;
use crate::common::ScriptBehavior;
use crate::common::StringId;
use crate::common::SystemId;
use crate::common::ai::BehaviorType;
use crate::network::Packet;
use crate::server::ActivateCruiseRequest;
use crate::server::ActivateEquipmentRequest;
use crate::server::ActivateObjectPacket;
use crate::server::ActivateThrustersRequest;
use crate::server::BestPath;
use crate::server::BurnFusePacket;
use crate::server::CharacterListPacket;
use crate::server::CharacterSelectVerifiedPacket;
use crate::server::ClientAudioMusicSet;
use crate::server::CreateGuidedPacket;
use crate::server::CreateLootPacket;
use crate::server::CreateMinePacket;
use crate::server::DestroyObjectPacket;
use crate::server::DialogButtons;
use crate::server::DockHostResponse;
use crate::server::ExplodeAsteroidMinePacket;
use crate::server::FireWeaponRequest;
use crate::server::GoTradelaneRequest;
use crate::server::GroupPosition;
use crate::server::InterfaceState;
use crate::server::ItemTractoredPacket;
use crate::server::JettisonCargoRequest;
use crate::server::LandPacket;
use crate::server::LaunchPacket;
use crate::server::LoginResponsePacket;
use crate::server::MissionLogData;
use crate::server::MissionVendorEmptyReason;
use crate::server::PlayerStats;
use crate::server::RequestSpaceScriptPacket;
use crate::server::SetCameraPacket;
use crate::server::SetDirectivePacket;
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
use crate::server::VisitEntry;
use crate::server::space::ShipRequest;
use glam::Vec3;
use std::any::Any;
use std::rc::Rc;

pub struct CommMessage<'a> {
    pub sender: ObjectId,
    pub receiver: ObjectId,
    pub voice: u32,
    pub costume: Costume,
    pub name: StringId,
    pub lines: &'a [u32],
    pub line_count: i32,
    pub r#type: StringId,
    pub radio_silence: f32,
}

pub trait IClient: Any {
    fn send_fire_weapon(&self, client: ClientId, request: &Rc<FireWeaponRequest>);
    fn send_activate_equipment(&self, client: ClientId, request: &Rc<ActivateEquipmentRequest>);
    fn send_activate_cruise(&self, client: ClientId, request: &Rc<ActivateCruiseRequest>);
    fn send_activate_thrusters(&self, client: ClientId, request: &Rc<ActivateThrustersRequest>);
    fn send_set_target(&self, client: ClientId, request: &Rc<SetTargetRequest>);
    fn send_tractor_objects(&self, client: ClientId, request: &Rc<TractorRequest>);
    fn send_go_tradelane(&self, client: ClientId, request: &Rc<GoTradelaneRequest>);
    fn send_stop_tradelane(&self, client: ClientId, ship: ObjectId, first_ring: ObjectId);
    fn send_jettison_cargo(&self, client: ClientId, request: &Rc<JettisonCargoRequest>);
    fn send_packet(&self, client: ClientId, packet: Option<&Rc<dyn Packet>>);
    fn startup(&self, max_players: u32, port: u32) -> bool;
    fn connect_response(&self, client: ClientId);
    fn send_login_response(&self, client: ClientId, packet: &Rc<LoginResponsePacket>);
    fn send_character_info(&self, client: ClientId, packet: &Rc<CharacterListPacket>);
    fn send_character_select_verified(
        &self,
        client: ClientId,
        packet: &Rc<CharacterSelectVerifiedPacket>,
    );
    fn shutdown(&self);
    fn dispatch_messages(&self);
    fn drop_client(&self, client: ClientId);
    fn get_link_saturation(&self, client: ClientId) -> f64;
    fn is_local(&self, _client: ClientId) -> bool {
        false
    }
    fn send_set_ship_archetype(&self, client: ClientId, archetype_id: ArchetypeId);
    fn send_set_hull_status(&self, client: ClientId, status: f32);
    fn send_set_collision_groups(&self, client: ClientId, groups: &[CollisionGroupState]);
    fn send_set_equipment(&self, client: ClientId, equipment: &Rc<EquipmentItemVector>);
    fn send_add_item(&self, client: ClientId, combined: bool, item: &Rc<EquipmentItem>);
    fn send_remove_item(&self, client: ClientId, result: ItemRemoval, id: u16, count: u32);
    fn send_set_start_room(&self, client: ClientId, base: BaseId, room: RoomId);
    fn send_destroy_character(&self, client: ClientId, room: RoomId, id: u32);
    fn send_update_character(&self, client: ClientId, character: &Rc<CharacterProperties>);
    fn send_complete_character_list(&self, client: ClientId, room: RoomId);
    fn send_script_behavior(&self, client: ClientId, behavior: &Rc<ScriptBehavior>);
    fn send_destroy_script_behavior(&self, client: ClientId, room: RoomId, id: u32);
    fn send_complete_script_behavior_list(&self, client: ClientId, room: RoomId);
    fn send_update_ambient_script(&self, client: ClientId, script: &Rc<AmbientScriptProperties>);
    fn send_destroy_ambient_script(&self, client: ClientId, room: RoomId, id: u32);
    fn send_complete_ambient_script_list(&self, client: ClientId, room: RoomId);
    fn send_destroy_mission_computer(&self, client: ClientId, base: BaseId, id: u32);
    fn send_update_mission_computer(&self, client: ClientId, mission: &Rc<MissionVendorProperties>);
    fn send_complete_mission_computer_list(&self, client: ClientId, base: BaseId);
    fn send_mission_vendor_acceptance(
        &self,
        client: ClientId,
        acceptance: &Rc<MissionVendorAcceptance>,
    );
    fn send_mission_vendor_why_empty(&self, client: ClientId, reason: MissionVendorEmptyReason);
    fn send_destroy_news_broadcast(&self, client: ClientId, base: BaseId, id: u32);
    fn send_update_news_broadcast(&self, client: ClientId, news: &Rc<NewsBroadcastProperties>);
    fn send_complete_news_broadcast_list(&self, client: ClientId, base: BaseId);
    fn send_create_solar(&self, client: ClientId, creation: &Rc<SolarCreateInfo>);
    fn send_create_ship(&self, client: ClientId, creation: &Rc<ShipCreateInfo>);
    fn send_create_loot(&self, client: ClientId, packet: &Rc<CreateLootPacket>);
    fn send_create_mine(&self, client: ClientId, packet: &Rc<CreateMinePacket>);
    fn send_create_guided(&self, client: ClientId, packet: &Rc<CreateGuidedPacket>);
    fn send_create_counter_measure(&self, client: ClientId, packet: &Rc<CreateMinePacket>);
    fn send_explode_asteroid_mine(&self, client: ClientId, packet: &Rc<ExplodeAsteroidMinePacket>);
    fn send_server_time(&self, client: ClientId, time: f64);
    fn send_clock_pong(&self, client: ClientId, sent: f64, time: f64);
    fn send_set_maneuvers(&self, client: ClientId, locked: bool, disabled: &[BehaviorType]);
    fn send_update_object(&self, client: ClientId, update: &Rc<SimpleObjectUpdateInfo>);
    fn send_destroy_object(&self, client: ClientId, packet: &Rc<DestroyObjectPacket>);
    fn send_activate_object(&self, client: ClientId, packet: &Rc<ActivateObjectPacket>);
    fn send_system_switch_out(&self, client: ClientId, packet: &Rc<SystemSwitchOutPacket>);
    fn send_system_switch_in(&self, client: ClientId, packet: &Rc<SystemSwitchInPacket>);
    fn send_land(&self, client: ClientId, packet: &Rc<LandPacket>);
    fn send_launch(&self, client: ClientId, packet: &Rc<LaunchPacket>);
    fn send_request_create_ship_response(&self, client: ClientId, response: bool, ship: ObjectId);
    fn send_request_space_script(&self, client: ClientId, packet: &Rc<RequestSpaceScriptPacket>);
    fn send_damage_object(&self, client: ClientId, object: ObjectId, damage: &Rc<DamageList>);
    fn send_item_tractored(&self, client: ClientId, packet: &Rc<ItemTractoredPacket>);
    fn send_use_item(&self, client: ClientId, packet: &Rc<UseItemPacket>);
    fn send_set_reputation(&self, client: ClientId, packet: &Rc<SetReputationPacket>);
    fn send_comm(&self, client: ClientId, comm: &CommMessage, to_player_ship: bool);
    fn send_neural_net_message(&self, client: ClientId, message: u32);
    fn send_set_mission_message(&self, client: ClientId, packet: &Rc<SetMissionMessagePacket>);
    fn send_set_mission_objectives(
        &self,
        client: ClientId,
        packet: &Rc<SetMissionObjectivesPacket>,
    );
    fn send_set_mission_objective_state(
        &self,
        client: ClientId,
        packet: &Rc<SetMissionObjectiveStatePacket>,
    );
    fn send_mission_save_a(&self, client: ClientId, save_string_id: StringId);
    fn send_mark_object(&self, client: ClientId, object: ObjectId, marked: bool);
    fn send_set_cash(&self, client: ClientId, cash: u32);
    fn send_bought_items(&self, client: ClientId, items: &[u16]);
    fn send_load_hint(&self, client: ClientId, costume: Costume);
    fn send_dock_response(
        &self,
        client: ClientId,
        ship: ObjectId,
        r#type: ShipRequest,
        response: DockHostResponse,
        port: i32,
    );
    fn send_formation_response(
        &self,
        client: ClientId,
        ship: ObjectId,
        response: FormationRequestResult,
    );
    fn send_remote_object_cargo_update(
        &self,
        client: ClientId,
        ship_id: ObjectId,
        cargo: &Rc<EquipmentItemVector>,
    );
    fn send_object_cargo_update(
        &self,
        client: ClientId,
        object: ObjectId,
        item: &Rc<EquipmentItem>,
    );
    fn send_burn_fuse(&self, client: ClientId, packet: &Rc<BurnFusePacket>);
    fn send_set_camera(&self, client: ClientId, packet: &Rc<SetCameraPacket>);
    fn send_revert_camera(&self, client: ClientId);
    fn send_set_weapon_group(&self, client: ClientId, groups: String);
    fn send_set_visited_state(&self, client: ClientId, visits: &[VisitEntry]);
    fn send_request_best_path(&self, client: ClientId, path: &Rc<BestPath>);
    fn send_request_player_stats(&self, client: ClientId, stats: &Rc<PlayerStats>);
    fn send_pop_up_dialog(
        &self,
        client: ClientId,
        title: &Rc<FormattedText>,
        text: &Rc<FormattedText>,
        buttons: DialogButtons,
    );
    fn send_request_group_positions(&self, client: ClientId, positions: &[GroupPosition]);
    fn send_set_mission_log(&self, client: ClientId, log: &Rc<MissionLogData>);
    fn send_set_interface_state(&self, client: ClientId, state: InterfaceState);
    fn send_request_rank_level(&self, client: ClientId, level: i32);
    fn send_set_directive(&self, client: ClientId, packet: &Rc<SetDirectivePacket>);
    fn player_initiate_trade(&self, client: ClientId, target: ObjectId);
    fn player_terminate_trade(&self, client: ClientId, result: TradeResult);
    fn player_accept_trade(&self, client: ClientId, target: ObjectId, accept: bool);
    fn player_set_trade_money(&self, client: ClientId, target: ObjectId, money: u32);
    fn player_add_trade_equipment(
        &self,
        client: ClientId,
        target: ObjectId,
        item: &Rc<EquipmentItem>,
    );
    fn player_remove_trade_equipment(
        &self,
        client: ClientId,
        target: ObjectId,
        item: &Rc<EquipmentItem>,
    );
    fn player_request_trade(&self, client: ClientId, target: ObjectId);
    fn player_stop_trade_request(&self, client: ClientId, target: ObjectId);
    fn send_scan_notify(&self, client: ClientId, scanner: ObjectId, good: GoodId);
    fn send_player_list(&self, client: ClientId, name: Option<&str>, player: ClientId, quiet: bool);
    fn player_is_leaving_server(&self, client: ClientId, player: ClientId);
    fn send_ship_group(&self, client: ClientId, ship_id: ObjectId, group_id: u32);
    fn send_group_mission(&self, client: ClientId, mission: u32, set_by: ClientId);
    fn send_message_of_the_day(&self, client: ClientId, motd: String);
    fn send_ship_affiliation(
        &self,
        client: ClientId,
        ship_id: ObjectId,
        affiliation: ReputationGroupId,
    );
    fn send_player_rank(&self, client: ClientId, player: ClientId, rank: u32);
    fn send_player_group(&self, client: ClientId, player: ClientId, group_id: u32);
    fn send_player_system(&self, client: ClientId, player: ClientId, system: SystemId);
    fn send_formation_members(&self, client: ClientId, members: &mut Vec<ObjectId>);
    fn send_formation_update(&self, client: ClientId, ship: ObjectId, offset: &mut Vec3);
    fn send_set_music(&self, client: ClientId, music: ClientAudioMusicSet);
    fn send_cancel_music(&self, client: ClientId);
    fn send_play_sound_effect(&self, client: ClientId, sound: u32);
}
