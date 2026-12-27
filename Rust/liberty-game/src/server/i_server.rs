use crate::common::ArchetypeId;
use crate::common::BaseId;
use crate::common::CharacterId;
use crate::common::ClientId;
use crate::common::CollisionGroupState;
use crate::common::EquipmentItem;
use crate::common::EquipmentItemList;
use crate::common::ObjectId;
use crate::common::OfferResponseType;
use crate::common::RoomId;
use crate::common::StringId;
use crate::common::SystemId;
use crate::server::ActivateCruiseRequest;
use crate::server::ActivateEquipmentRequest;
use crate::server::ActivateThrustersRequest;
use crate::server::BadlandsCollisionInfo;
use crate::server::BestPath;
use crate::server::CommResult;
use crate::server::DialogButton;
use crate::server::FireWeaponRequest;
use crate::server::GoTradelaneRequest;
use crate::server::InterfaceState;
use crate::server::InvincibilityReason;
use crate::server::JettisonCargoRequest;
use crate::server::LoginRequest;
use crate::server::MissionLogData;
use crate::server::MunitionCollisionInfo;
use crate::server::NewCharacterRequest;
use crate::server::ObjectCollisionInfo;
use crate::server::ObjectUpdateInfo;
use crate::server::ServerStartupInfo;
use crate::server::SetManeuverRequest;
use crate::server::SetTargetRequest;
use crate::server::TractorRequest;
use crate::server::TradeResult;
use crate::server::UseItemRequest;
use crate::server::VisitEntry;
use crate::server::space::ShipRequest;
use glam::Vec3;
use std::any::Any;
use std::rc::Rc;

pub trait IServer: Any {
    fn fire_weapon(&self, client: ClientId, request: &Rc<FireWeaponRequest>);
    fn activate_equipment(&self, client: ClientId, request: &Rc<ActivateEquipmentRequest>);
    fn activate_cruise(&self, client: ClientId, request: &Rc<ActivateCruiseRequest>);
    fn activate_thrusters(&self, client: ClientId, request: &Rc<ActivateThrustersRequest>);
    fn set_target(&self, client: ClientId, request: &Rc<SetTargetRequest>);
    fn tractor_objects(&self, client: ClientId, request: &Rc<TractorRequest>);
    fn go_tradelane(&self, client: ClientId, request: &Rc<GoTradelaneRequest>);
    fn stop_tradelane(
        &self,
        client: ClientId,
        ship: ObjectId,
        first_ring: ObjectId,
        second_ring: ObjectId,
    );
    fn jettison_cargo(&self, client: ClientId, request: &Rc<JettisonCargoRequest>);
    fn startup(&self, startup: &Rc<ServerStartupInfo>) -> bool;
    fn shutdown(&self);
    fn update(&self);
    fn elapse_time(&self, seconds: f32);
    fn connect(&self, address: &str, password: Option<&str>);
    fn disconnect(&self, client: ClientId);
    fn on_connect(&self, client: ClientId);
    fn login(&self, request: &Rc<LoginRequest>, client: ClientId);
    fn request_character_info(&self, client: ClientId, no_characters: bool);
    fn character_select(&self, id: CharacterId, client: ClientId);
    fn create_new_character(&self, request: &Rc<NewCharacterRequest>, client: ClientId);
    fn destroy_character(&self, id: CharacterId, client: ClientId);
    fn character_skip_autosave(&self, client: ClientId);
    fn request_ship_archetype(&self, archetype_id: ArchetypeId, client: ClientId);
    fn request_hull_status(&self, status: f32, client: ClientId);
    fn request_collision_groups(&self, groups: &[CollisionGroupState], client: ClientId);
    fn request_equipment(&self, equipment: &Rc<EquipmentItemList>, client: ClientId);
    fn request_add_item(
        &self,
        archetype_id: ArchetypeId,
        hardpoint: Option<&str>,
        count: i32,
        status: f32,
        mounted: bool,
        client: ClientId,
    );
    fn request_remove_item(&self, slot_id: u16, count: i32, client: ClientId);
    fn request_modify_item(
        &self,
        slot_id: u16,
        hardpoint: Option<&str>,
        count: i32,
        status: f32,
        mounted: bool,
        client: ClientId,
    );
    fn request_set_cash(&self, cash: i32, client: ClientId);
    fn request_change_cash(&self, delta: i32, client: ClientId);
    fn base_enter(&self, base_id: BaseId, client: ClientId);
    fn base_exit(&self, base_id: BaseId, client: ClientId);
    fn location_enter(&self, location_id: RoomId, client: ClientId);
    fn location_exit(&self, location_id: RoomId, client: ClientId);
    fn base_info_request(&self, base_id: BaseId, client: ClientId, enter: bool);
    fn location_info_request(&self, location_id: RoomId, client: ClientId, enter: bool);
    fn select_gameflow_object(&self, object: u32, client: ClientId);
    fn mission_response(
        &self,
        id: u32,
        r#type: OfferResponseType,
        accepted: bool,
        client: ClientId,
    );
    fn system_switch_out_complete(&self, ship: ObjectId, client: ClientId);
    fn player_launch(&self, ship: ObjectId, client: ClientId);
    fn launch_complete(&self, from: ObjectId, ship: ObjectId, client: ClientId);
    fn jump_in_complete(&self, ship: ObjectId, client: ClientId);
    fn hail(&self, ship: ObjectId, target: ObjectId, client: ClientId);
    fn update_object(&self, update: &Rc<ObjectUpdateInfo>, client: ClientId);
    fn munition_collision(&self, collision: &Rc<MunitionCollisionInfo>, client: ClientId);
    fn badlands_collision(&self, collision: BadlandsCollisionInfo, client: ClientId);
    fn object_collision(&self, collision: ObjectCollisionInfo, client: ClientId);
    fn request_use_item(&self, request: UseItemRequest, client: ClientId);
    fn request_invincibility(
        &self,
        ship: ObjectId,
        enable: bool,
        reason: InvincibilityReason,
        client: ClientId,
    );
    fn save_game(&self, id: CharacterId, description: Option<&str>, client: ClientId);
    fn mission_save_b(&self, client: ClientId, save_string_id: StringId);
    fn request_event(
        &self,
        r#type: ShipRequest,
        ship: ObjectId,
        target: ObjectId,
        next_ring: ObjectId,
        no_timeout: bool,
        client: ClientId,
    );
    fn request_cancel(
        &self,
        r#type: ShipRequest,
        ship: ObjectId,
        target: ObjectId,
        client: ClientId,
    );
    fn mine_asteroid(
        &self,
        system_id: SystemId,
        position: Vec3,
        crate_id: ArchetypeId,
        loot_id: ArchetypeId,
        count: u32,
    );
    fn comm_complete(&self, sender: ObjectId, receiver: ObjectId, line: u32, result: CommResult);
    fn request_create_ship(&self, client: ClientId);
    fn scan_cargo(&self, scanner: ObjectId, target: ObjectId, client: ClientId);
    fn set_maneuver(&self, client: ClientId, request: SetManeuverRequest);
    fn abort_mission(&self, client: ClientId);
    fn rtc_done(&self, scene: u32);
    #[cfg(feature = "testing")]
    fn test_command(&self, _client: ClientId, _command: crate::TestCommand) {}
    fn set_weapon_group(&self, client: ClientId, groups: String);
    fn set_visited_state(&self, client: ClientId, visits: &[VisitEntry]);
    fn request_best_path(&self, client: ClientId, request: &Rc<BestPath>);
    fn request_player_stats(&self, client: ClientId);
    fn pop_up_dialog(&self, client: ClientId, button: DialogButton);
    fn request_group_positions(&self, client: ClientId);
    fn set_mission_log(&self, client: ClientId, log: &Rc<MissionLogData>);
    fn set_interface_state(&self, client: ClientId, state: InterfaceState);
    fn request_rank_level(&self, client: ClientId);
    fn initiate_trade(&self, client: ClientId, target: ClientId);
    fn terminate_trade(&self, client: ClientId, result: TradeResult);
    fn accept_trade(&self, client: ClientId, accept: bool);
    fn set_trade_money(&self, client: ClientId, money: u32);
    fn add_trade_equipment(&self, client: ClientId, item: &Rc<EquipmentItem>);
    fn remove_trade_equipment(&self, client: ClientId, item: &Rc<EquipmentItem>);
    fn request_trade(&self, client: ClientId, target: ClientId);
    fn stop_trade_request(&self, client: ClientId, requester: ClientId);
    fn request_difficulty_scale(&self, scale: f32, client: ClientId);
    fn get_server_id(&self) -> u32;
    fn get_server_signature(&self) -> Option<String>;
    fn dock(&self, base: BaseId, client: ClientId);
}
