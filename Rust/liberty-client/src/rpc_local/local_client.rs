use crate::rpc_local::PacketQueue;
use crate::rpc_local::RpcLocalModule;
use glam::Vec3;
use liberty_game::common::AmbientScriptProperties;
use liberty_game::common::ArchetypeId;
use liberty_game::common::BaseId;
use liberty_game::common::CharacterProperties;
use liberty_game::common::ClientId;
use liberty_game::common::CollisionGroupState;
use liberty_game::common::Costume;
use liberty_game::common::DamageList;
use liberty_game::common::EquipmentItem;
use liberty_game::common::EquipmentItemVector;
use liberty_game::common::FormationRequestResult;
use liberty_game::common::FormattedText;
use liberty_game::common::GoodId;
use liberty_game::common::ItemRemoval;
use liberty_game::common::MissionVendorAcceptance;
use liberty_game::common::MissionVendorProperties;
use liberty_game::common::NewsBroadcastProperties;
use liberty_game::common::ObjectId;
use liberty_game::common::ReputationGroupId;
use liberty_game::common::RoomId;
use liberty_game::common::ScriptBehavior;
use liberty_game::common::StringId;
use liberty_game::common::SystemId;
use liberty_game::common::ai::BehaviorType;
use liberty_game::network::ClientStub;
use liberty_game::network::ClientStubBase;
use liberty_game::network::Packet;
use liberty_game::network::PacketFactory;
use liberty_game::network::PacketType;
use liberty_game::network::ServerConnectResponsePacket;
use liberty_game::server::ActivateCruiseRequest;
use liberty_game::server::ActivateEquipmentRequest;
use liberty_game::server::ActivateObjectPacket;
use liberty_game::server::ActivateThrustersRequest;
use liberty_game::server::BestPath;
use liberty_game::server::BurnFusePacket;
use liberty_game::server::CharacterListPacket;
use liberty_game::server::CharacterSelectVerifiedPacket;
use liberty_game::server::ChatId;
use liberty_game::server::ClientAudioMusicSet;
use liberty_game::server::CommMessage;
use liberty_game::server::CreateGuidedPacket;
use liberty_game::server::CreateLootPacket;
use liberty_game::server::CreateMinePacket;
use liberty_game::server::DestroyObjectPacket;
use liberty_game::server::DialogButtons;
use liberty_game::server::DockHostResponse;
use liberty_game::server::ExplodeAsteroidMinePacket;
use liberty_game::server::FireWeaponRequest;
use liberty_game::server::GoTradelaneRequest;
use liberty_game::server::GroupPosition;
use liberty_game::server::IChatClient;
use liberty_game::server::IClient;
use liberty_game::server::InterfaceState;
use liberty_game::server::ItemTractoredPacket;
use liberty_game::server::JettisonCargoRequest;
use liberty_game::server::LandPacket;
use liberty_game::server::LaunchPacket;
use liberty_game::server::LoginResponsePacket;
use liberty_game::server::MissionLogData;
use liberty_game::server::MissionVendorEmptyReason;
use liberty_game::server::PlayerStats;
use liberty_game::server::RequestSpaceScriptPacket;
use liberty_game::server::SetCameraPacket;
use liberty_game::server::SetDirectivePacket;
use liberty_game::server::SetMissionMessagePacket;
use liberty_game::server::SetMissionObjectiveStatePacket;
use liberty_game::server::SetMissionObjectivesPacket;
use liberty_game::server::SetReputationPacket;
use liberty_game::server::SetTargetRequest;
use liberty_game::server::ShipCreateInfo;
use liberty_game::server::SimpleObjectUpdateInfo;
use liberty_game::server::SolarCreateInfo;
use liberty_game::server::SystemSwitchInPacket;
use liberty_game::server::SystemSwitchOutPacket;
use liberty_game::server::TractorRequest;
use liberty_game::server::TradeResult;
use liberty_game::server::UseItemPacket;
use liberty_game::server::VisitEntry;
use liberty_game::server::space::ShipRequest;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct LocalClient {
    pub this: Weak<Self>,
    pub base: ClientStubBase,
    pub game_startup_client: RefCell<Option<Rc<dyn IClient>>>,
    pub game_startup_chat_client: RefCell<Option<Rc<dyn IChatClient>>>,
    pub connected: Cell<bool>,
    game_client: RefCell<Option<Rc<dyn IClient>>>,
    connection_answered: Cell<bool>,
    queue: RefCell<Option<Rc<PacketQueue>>>,
}

impl LocalClient {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ClientStubBase::new(),
            game_startup_client: RefCell::new(None),
            game_startup_chat_client: RefCell::new(None),
            connected: Cell::new(false),
            game_client: RefCell::new(None),
            connection_answered: Cell::new(false),
            queue: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn close_connection(&self) {
        *self.queue.borrow_mut() = None;
        *self.base.factory.borrow_mut() = None;
        self.connection_answered.set(false);
        self.connected.set(false);
    }
}

impl ClientStub for LocalClient {
    fn client_stub_base(&self) -> &ClientStubBase {
        &self.base
    }
    fn client_stub_rc(&self) -> Rc<dyn ClientStub> {
        self.rc()
    }
}

impl IClient for LocalClient {
    fn send_fire_weapon(&self, client: ClientId, request: &Rc<FireWeaponRequest>) {
        liberty_game::network::client_stub_send_fire_weapon(self, client, request)
    }
    fn send_activate_equipment(&self, client: ClientId, request: &Rc<ActivateEquipmentRequest>) {
        liberty_game::network::client_stub_send_activate_equipment(self, client, request)
    }
    fn send_activate_cruise(&self, client: ClientId, request: &Rc<ActivateCruiseRequest>) {
        liberty_game::network::client_stub_send_activate_cruise(self, client, request)
    }
    fn send_activate_thrusters(&self, client: ClientId, request: &Rc<ActivateThrustersRequest>) {
        liberty_game::network::client_stub_send_activate_thrusters(self, client, request)
    }
    fn send_set_target(&self, client: ClientId, request: &Rc<SetTargetRequest>) {
        liberty_game::network::client_stub_send_set_target(self, client, request)
    }
    fn send_tractor_objects(&self, client: ClientId, request: &Rc<TractorRequest>) {
        liberty_game::network::client_stub_send_tractor_objects(self, client, request)
    }
    fn send_go_tradelane(&self, client: ClientId, request: &Rc<GoTradelaneRequest>) {
        liberty_game::network::client_stub_send_go_tradelane(self, client, request)
    }
    fn send_stop_tradelane(&self, client: ClientId, ship: ObjectId, first_ring: ObjectId) {
        liberty_game::network::client_stub_send_stop_tradelane(self, client, ship, first_ring)
    }
    fn send_jettison_cargo(&self, client: ClientId, request: &Rc<JettisonCargoRequest>) {
        liberty_game::network::client_stub_send_jettison_cargo(self, client, request)
    }
    fn send_packet(&self, _client: ClientId, packet: Option<&Rc<dyn Packet>>) {
        let Some(packet) = packet else {
            return;
        };

        let queue = self.queue.borrow().clone();
        if let Some(queue) = queue {
            queue.push_to_client(packet);
        }
    }
    fn startup(&self, max_players: u32, port: u32) -> bool {
        let game_client = self.game_startup_client.borrow().clone();
        *self.game_client.borrow_mut() = game_client.clone();
        let chat_client = self.game_startup_chat_client.borrow().clone();

        let Some(game_client) = game_client else {
            return false;
        };

        let module = RpcLocalModule::current();
        *module.server_stub.base.game_client.borrow_mut() = Some(game_client.clone());
        *module.server_stub.base.game_chat_client.borrow_mut() = chat_client;

        if !game_client.startup(max_players, port) {
            return false;
        }

        let factory = PacketFactory::get_or_create(&mut module.packet_factory.borrow_mut());
        *self.base.factory.borrow_mut() = Some(factory.clone());
        PacketFactory::register_server_packets(&factory);
        PacketFactory::register_common_packets(&factory);
        true
    }
    fn connect_response(&self, client: ClientId) {
        liberty_game::network::client_stub_connect_response(self, client)
    }
    fn send_login_response(&self, client: ClientId, packet: &Rc<LoginResponsePacket>) {
        liberty_game::network::client_stub_send_login_response(self, client, packet)
    }
    fn send_character_info(&self, client: ClientId, packet: &Rc<CharacterListPacket>) {
        liberty_game::network::client_stub_send_character_info(self, client, packet)
    }
    fn send_character_select_verified(
        &self,
        client: ClientId,
        packet: &Rc<CharacterSelectVerifiedPacket>,
    ) {
        liberty_game::network::client_stub_send_character_select_verified(self, client, packet)
    }
    fn shutdown(&self) {
        let game_client = self.game_client.borrow_mut().take();
        if let Some(game_client) = game_client {
            game_client.shutdown();
        }
    }
    fn dispatch_messages(&self) {
        if !self.connection_answered.get() {
            if !self.connected.get() {
                return;
            }

            *self.queue.borrow_mut() = RpcLocalModule::get_connection();
            self.connection_answered.set(true);

            let factory = self.base.factory.borrow().clone();
            if factory.is_some()
                && let Some(packet) = PacketFactory::new_packet::<ServerConnectResponsePacket>(
                    factory.as_ref(),
                    PacketType::ConnectResponse,
                )
            {
                packet.base.value.set(ClientId::single_player().value);
                self.send_packet(ClientId::single_player(), Some(&(packet as Rc<dyn Packet>)));
            }
        }

        if self.connected.get() {
            loop {
                let Some(queue) = self.queue.borrow().clone() else {
                    break;
                };
                let Some(packet) = queue.pop_for_server() else {
                    break;
                };
                self.handle_packet(ClientId::single_player(), &packet);
            }
        }
    }
    fn drop_client(&self, _client: ClientId) {
        self.connection_answered.set(false);
        self.connected.set(false);
    }
    fn get_link_saturation(&self, _client: ClientId) -> f64 {
        0.0
    }
    fn is_local(&self, _client: ClientId) -> bool {
        true
    }
    fn send_set_ship_archetype(&self, client: ClientId, archetype_id: ArchetypeId) {
        liberty_game::network::client_stub_send_set_ship_archetype(self, client, archetype_id)
    }
    fn send_set_hull_status(&self, client: ClientId, status: f32) {
        liberty_game::network::client_stub_send_set_hull_status(self, client, status)
    }
    fn send_set_collision_groups(&self, client: ClientId, groups: &[CollisionGroupState]) {
        liberty_game::network::client_stub_send_set_collision_groups(self, client, groups)
    }
    fn send_set_equipment(&self, client: ClientId, equipment: &Rc<EquipmentItemVector>) {
        liberty_game::network::client_stub_send_set_equipment(self, client, equipment)
    }
    fn send_add_item(&self, client: ClientId, combined: bool, item: &Rc<EquipmentItem>) {
        liberty_game::network::client_stub_send_add_item(self, client, combined, item)
    }
    fn send_remove_item(&self, client: ClientId, result: ItemRemoval, id: u16, count: u32) {
        liberty_game::network::client_stub_send_remove_item(self, client, result, id, count)
    }
    fn send_set_start_room(&self, client: ClientId, base: BaseId, room: RoomId) {
        liberty_game::network::client_stub_send_set_start_room(self, client, base, room)
    }
    fn send_destroy_character(&self, client: ClientId, room: RoomId, id: u32) {
        liberty_game::network::client_stub_send_destroy_character(self, client, room, id)
    }
    fn send_update_character(&self, client: ClientId, character: &Rc<CharacterProperties>) {
        liberty_game::network::client_stub_send_update_character(self, client, character)
    }
    fn send_complete_character_list(&self, client: ClientId, room: RoomId) {
        liberty_game::network::client_stub_send_complete_character_list(self, client, room)
    }
    fn send_script_behavior(&self, client: ClientId, behavior: &Rc<ScriptBehavior>) {
        liberty_game::network::client_stub_send_script_behavior(self, client, behavior)
    }
    fn send_destroy_script_behavior(&self, client: ClientId, room: RoomId, id: u32) {
        liberty_game::network::client_stub_send_destroy_script_behavior(self, client, room, id)
    }
    fn send_complete_script_behavior_list(&self, client: ClientId, room: RoomId) {
        liberty_game::network::client_stub_send_complete_script_behavior_list(self, client, room)
    }
    fn send_update_ambient_script(&self, client: ClientId, script: &Rc<AmbientScriptProperties>) {
        liberty_game::network::client_stub_send_update_ambient_script(self, client, script)
    }
    fn send_destroy_ambient_script(&self, client: ClientId, room: RoomId, id: u32) {
        liberty_game::network::client_stub_send_destroy_ambient_script(self, client, room, id)
    }
    fn send_complete_ambient_script_list(&self, client: ClientId, room: RoomId) {
        liberty_game::network::client_stub_send_complete_ambient_script_list(self, client, room)
    }
    fn send_destroy_mission_computer(&self, client: ClientId, base: BaseId, id: u32) {
        liberty_game::network::client_stub_send_destroy_mission_computer(self, client, base, id)
    }
    fn send_update_mission_computer(
        &self,
        client: ClientId,
        mission: &Rc<MissionVendorProperties>,
    ) {
        liberty_game::network::client_stub_send_update_mission_computer(self, client, mission)
    }
    fn send_complete_mission_computer_list(&self, client: ClientId, base: BaseId) {
        liberty_game::network::client_stub_send_complete_mission_computer_list(self, client, base)
    }
    fn send_mission_vendor_acceptance(
        &self,
        client: ClientId,
        acceptance: &Rc<MissionVendorAcceptance>,
    ) {
        liberty_game::network::client_stub_send_mission_vendor_acceptance(self, client, acceptance)
    }
    fn send_mission_vendor_why_empty(&self, client: ClientId, reason: MissionVendorEmptyReason) {
        liberty_game::network::client_stub_send_mission_vendor_why_empty(self, client, reason)
    }
    fn send_destroy_news_broadcast(&self, client: ClientId, base: BaseId, id: u32) {
        liberty_game::network::client_stub_send_destroy_news_broadcast(self, client, base, id)
    }
    fn send_update_news_broadcast(&self, client: ClientId, news: &Rc<NewsBroadcastProperties>) {
        liberty_game::network::client_stub_send_update_news_broadcast(self, client, news)
    }
    fn send_complete_news_broadcast_list(&self, client: ClientId, base: BaseId) {
        liberty_game::network::client_stub_send_complete_news_broadcast_list(self, client, base)
    }
    fn send_create_solar(&self, client: ClientId, creation: &Rc<SolarCreateInfo>) {
        liberty_game::network::client_stub_send_create_solar(self, client, creation)
    }
    fn send_create_ship(&self, client: ClientId, creation: &Rc<ShipCreateInfo>) {
        liberty_game::network::client_stub_send_create_ship(self, client, creation)
    }
    fn send_create_loot(&self, client: ClientId, packet: &Rc<CreateLootPacket>) {
        liberty_game::network::client_stub_send_create_loot(self, client, packet)
    }
    fn send_create_mine(&self, client: ClientId, packet: &Rc<CreateMinePacket>) {
        liberty_game::network::client_stub_send_create_mine(self, client, packet)
    }
    fn send_create_guided(&self, client: ClientId, packet: &Rc<CreateGuidedPacket>) {
        liberty_game::network::client_stub_send_create_guided(self, client, packet)
    }
    fn send_create_counter_measure(&self, client: ClientId, packet: &Rc<CreateMinePacket>) {
        liberty_game::network::client_stub_send_create_counter_measure(self, client, packet)
    }
    fn send_explode_asteroid_mine(&self, client: ClientId, packet: &Rc<ExplodeAsteroidMinePacket>) {
        liberty_game::network::client_stub_send_explode_asteroid_mine(self, client, packet)
    }
    fn send_server_time(&self, client: ClientId, time: f64) {
        liberty_game::network::client_stub_send_server_time(self, client, time)
    }
    fn send_clock_pong(&self, client: ClientId, sent: f64, time: f64) {
        liberty_game::network::client_stub_send_clock_pong(self, client, sent, time)
    }
    fn send_set_maneuvers(&self, client: ClientId, locked: bool, disabled: &[BehaviorType]) {
        liberty_game::network::client_stub_send_set_maneuvers(self, client, locked, disabled)
    }
    fn send_update_object(&self, client: ClientId, update: &Rc<SimpleObjectUpdateInfo>) {
        liberty_game::network::client_stub_send_update_object(self, client, update)
    }
    fn send_destroy_object(&self, client: ClientId, packet: &Rc<DestroyObjectPacket>) {
        liberty_game::network::client_stub_send_destroy_object(self, client, packet)
    }
    fn send_activate_object(&self, client: ClientId, packet: &Rc<ActivateObjectPacket>) {
        liberty_game::network::client_stub_send_activate_object(self, client, packet)
    }
    fn send_system_switch_out(&self, client: ClientId, packet: &Rc<SystemSwitchOutPacket>) {
        liberty_game::network::client_stub_send_system_switch_out(self, client, packet)
    }
    fn send_system_switch_in(&self, client: ClientId, packet: &Rc<SystemSwitchInPacket>) {
        liberty_game::network::client_stub_send_system_switch_in(self, client, packet)
    }
    fn send_land(&self, client: ClientId, packet: &Rc<LandPacket>) {
        liberty_game::network::client_stub_send_land(self, client, packet)
    }
    fn send_launch(&self, client: ClientId, packet: &Rc<LaunchPacket>) {
        liberty_game::network::client_stub_send_launch(self, client, packet)
    }
    fn send_request_create_ship_response(&self, client: ClientId, response: bool, ship: ObjectId) {
        liberty_game::network::client_stub_send_request_create_ship_response(
            self, client, response, ship,
        )
    }
    fn send_request_space_script(&self, client: ClientId, packet: &Rc<RequestSpaceScriptPacket>) {
        liberty_game::network::client_stub_send_request_space_script(self, client, packet)
    }
    fn send_damage_object(&self, client: ClientId, object: ObjectId, damage: &Rc<DamageList>) {
        liberty_game::network::client_stub_send_damage_object(self, client, object, damage)
    }
    fn send_item_tractored(&self, client: ClientId, packet: &Rc<ItemTractoredPacket>) {
        liberty_game::network::client_stub_send_item_tractored(self, client, packet)
    }
    fn send_use_item(&self, client: ClientId, packet: &Rc<UseItemPacket>) {
        liberty_game::network::client_stub_send_use_item(self, client, packet)
    }
    fn send_set_reputation(&self, client: ClientId, packet: &Rc<SetReputationPacket>) {
        liberty_game::network::client_stub_send_set_reputation(self, client, packet)
    }
    fn send_comm(&self, client: ClientId, comm: &CommMessage, to_player_ship: bool) {
        liberty_game::network::client_stub_send_comm(self, client, comm, to_player_ship)
    }
    fn send_neural_net_message(&self, client: ClientId, message: u32) {
        liberty_game::network::client_stub_send_neural_net_message(self, client, message)
    }
    fn send_set_mission_message(&self, client: ClientId, packet: &Rc<SetMissionMessagePacket>) {
        liberty_game::network::client_stub_send_set_mission_message(self, client, packet)
    }
    fn send_set_mission_objectives(
        &self,
        client: ClientId,
        packet: &Rc<SetMissionObjectivesPacket>,
    ) {
        liberty_game::network::client_stub_send_set_mission_objectives(self, client, packet)
    }
    fn send_set_mission_objective_state(
        &self,
        client: ClientId,
        packet: &Rc<SetMissionObjectiveStatePacket>,
    ) {
        liberty_game::network::client_stub_send_set_mission_objective_state(self, client, packet)
    }
    fn send_mission_save_a(&self, client: ClientId, save_string_id: StringId) {
        liberty_game::network::client_stub_send_mission_save_a(self, client, save_string_id)
    }
    fn send_mark_object(&self, client: ClientId, object: ObjectId, marked: bool) {
        liberty_game::network::client_stub_send_mark_object(self, client, object, marked)
    }
    fn send_bought_items(&self, client: ClientId, items: &[u16]) {
        liberty_game::network::client_stub_send_bought_items(self, client, items)
    }
    fn send_set_cash(&self, client: ClientId, cash: u32) {
        liberty_game::network::client_stub_send_set_cash(self, client, cash)
    }
    fn send_load_hint(&self, client: ClientId, costume: Costume) {
        liberty_game::network::client_stub_send_load_hint(self, client, costume)
    }
    fn send_dock_response(
        &self,
        client: ClientId,
        ship: ObjectId,
        r#type: ShipRequest,
        response: DockHostResponse,
        port: i32,
    ) {
        liberty_game::network::client_stub_send_dock_response(
            self, client, ship, r#type, response, port,
        )
    }
    fn send_formation_response(
        &self,
        client: ClientId,
        ship: ObjectId,
        response: FormationRequestResult,
    ) {
        liberty_game::network::client_stub_send_formation_response(self, client, ship, response)
    }
    fn send_remote_object_cargo_update(
        &self,
        client: ClientId,
        ship_id: ObjectId,
        cargo: &Rc<EquipmentItemVector>,
    ) {
        liberty_game::network::client_stub_send_remote_object_cargo_update(
            self, client, ship_id, cargo,
        )
    }
    fn send_object_cargo_update(
        &self,
        client: ClientId,
        object: ObjectId,
        item: &Rc<EquipmentItem>,
    ) {
        liberty_game::network::client_stub_send_object_cargo_update(self, client, object, item)
    }
    fn send_burn_fuse(&self, client: ClientId, packet: &Rc<BurnFusePacket>) {
        liberty_game::network::client_stub_send_burn_fuse(self, client, packet)
    }
    fn send_set_camera(&self, client: ClientId, packet: &Rc<SetCameraPacket>) {
        liberty_game::network::client_stub_send_set_camera(self, client, packet)
    }
    fn send_revert_camera(&self, client: ClientId) {
        liberty_game::network::client_stub_send_revert_camera(self, client)
    }
    fn send_set_weapon_group(&self, client: ClientId, groups: String) {
        liberty_game::network::client_stub_send_set_weapon_group(self, client, groups)
    }
    fn send_set_visited_state(&self, client: ClientId, visits: &[VisitEntry]) {
        liberty_game::network::client_stub_send_set_visited_state(self, client, visits)
    }
    fn send_request_best_path(&self, client: ClientId, path: &Rc<BestPath>) {
        liberty_game::network::client_stub_send_request_best_path(self, client, path)
    }
    fn send_request_player_stats(&self, client: ClientId, stats: &Rc<PlayerStats>) {
        liberty_game::network::client_stub_send_request_player_stats(self, client, stats)
    }
    fn send_pop_up_dialog(
        &self,
        client: ClientId,
        title: &Rc<FormattedText>,
        text: &Rc<FormattedText>,
        buttons: DialogButtons,
    ) {
        liberty_game::network::client_stub_send_pop_up_dialog(self, client, title, text, buttons)
    }
    fn send_request_group_positions(&self, client: ClientId, positions: &[GroupPosition]) {
        liberty_game::network::client_stub_send_request_group_positions(self, client, positions)
    }
    fn send_set_mission_log(&self, client: ClientId, log: &Rc<MissionLogData>) {
        liberty_game::network::client_stub_send_set_mission_log(self, client, log)
    }
    fn send_set_interface_state(&self, client: ClientId, state: InterfaceState) {
        liberty_game::network::client_stub_send_set_interface_state(self, client, state)
    }
    fn send_request_rank_level(&self, client: ClientId, level: i32) {
        liberty_game::network::client_stub_send_request_rank_level(self, client, level)
    }
    fn send_set_directive(&self, client: ClientId, packet: &Rc<SetDirectivePacket>) {
        liberty_game::network::client_stub_send_set_directive(self, client, packet)
    }
    fn player_initiate_trade(&self, client: ClientId, target: ObjectId) {
        liberty_game::network::client_stub_player_initiate_trade(self, client, target)
    }
    fn player_terminate_trade(&self, client: ClientId, result: TradeResult) {
        liberty_game::network::client_stub_player_terminate_trade(self, client, result)
    }
    fn player_accept_trade(&self, client: ClientId, target: ObjectId, accept: bool) {
        liberty_game::network::client_stub_player_accept_trade(self, client, target, accept)
    }
    fn player_set_trade_money(&self, client: ClientId, target: ObjectId, money: u32) {
        liberty_game::network::client_stub_player_set_trade_money(self, client, target, money)
    }
    fn player_add_trade_equipment(
        &self,
        client: ClientId,
        target: ObjectId,
        item: &Rc<EquipmentItem>,
    ) {
        liberty_game::network::client_stub_player_add_trade_equipment(self, client, target, item)
    }
    fn player_remove_trade_equipment(
        &self,
        client: ClientId,
        target: ObjectId,
        item: &Rc<EquipmentItem>,
    ) {
        liberty_game::network::client_stub_player_remove_trade_equipment(self, client, target, item)
    }
    fn player_request_trade(&self, client: ClientId, target: ObjectId) {
        liberty_game::network::client_stub_player_request_trade(self, client, target)
    }
    fn player_stop_trade_request(&self, client: ClientId, target: ObjectId) {
        liberty_game::network::client_stub_player_stop_trade_request(self, client, target)
    }
    fn send_scan_notify(&self, client: ClientId, scanner: ObjectId, good: GoodId) {
        liberty_game::network::client_stub_send_scan_notify(self, client, scanner, good)
    }
    fn send_player_list(
        &self,
        client: ClientId,
        name: Option<&str>,
        player: ClientId,
        quiet: bool,
    ) {
        liberty_game::network::client_stub_send_player_list(self, client, name, player, quiet)
    }
    fn player_is_leaving_server(&self, client: ClientId, player: ClientId) {
        liberty_game::network::client_stub_player_is_leaving_server(self, client, player)
    }
    fn send_ship_group(&self, client: ClientId, ship_id: ObjectId, group_id: u32) {
        liberty_game::network::client_stub_send_ship_group(self, client, ship_id, group_id)
    }
    fn send_group_mission(&self, client: ClientId, mission: u32, set_by: ClientId) {
        liberty_game::network::client_stub_send_group_mission(self, client, mission, set_by)
    }
    fn send_message_of_the_day(&self, client: ClientId, motd: String) {
        liberty_game::network::client_stub_send_message_of_the_day(self, client, motd)
    }
    fn send_ship_affiliation(
        &self,
        client: ClientId,
        ship_id: ObjectId,
        affiliation: ReputationGroupId,
    ) {
        liberty_game::network::client_stub_send_ship_affiliation(self, client, ship_id, affiliation)
    }
    fn send_player_rank(&self, client: ClientId, player: ClientId, rank: u32) {
        liberty_game::network::client_stub_send_player_rank(self, client, player, rank)
    }
    fn send_player_group(&self, client: ClientId, player: ClientId, group_id: u32) {
        liberty_game::network::client_stub_send_player_group(self, client, player, group_id)
    }
    fn send_player_system(&self, client: ClientId, player: ClientId, system: SystemId) {
        liberty_game::network::client_stub_send_player_system(self, client, player, system)
    }
    fn send_formation_members(&self, client: ClientId, members: &mut Vec<ObjectId>) {
        liberty_game::network::client_stub_send_formation_members(self, client, members)
    }
    fn send_formation_update(&self, client: ClientId, ship: ObjectId, offset: &mut Vec3) {
        liberty_game::network::client_stub_send_formation_update(self, client, ship, offset)
    }
    fn send_set_music(&self, client: ClientId, music: ClientAudioMusicSet) {
        liberty_game::network::client_stub_send_set_music(self, client, music)
    }
    fn send_cancel_music(&self, client: ClientId) {
        liberty_game::network::client_stub_send_cancel_music(self, client)
    }
    fn send_play_sound_effect(&self, client: ClientId, sound: u32) {
        liberty_game::network::client_stub_send_play_sound_effect(self, client, sound)
    }
}

impl IChatClient for LocalClient {
    fn dispatch_chat(&self, recipient: ChatId, from: ChatId, size: u32, rdl: Option<&mut [u8]>) {
        liberty_game::network::client_stub_dispatch_chat(self, recipient, from, size, rdl)
    }
}
