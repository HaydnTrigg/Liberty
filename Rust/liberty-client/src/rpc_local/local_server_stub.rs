use crate::rpc_local::PacketQueue;
use crate::rpc_local::RpcLocalModule;
use glam::Vec3;
use liberty_game::common::ArchetypeId;
use liberty_game::common::BaseId;
use liberty_game::common::CharacterId;
use liberty_game::common::ClientId;
use liberty_game::common::CollisionGroupState;
use liberty_game::common::EquipmentItem;
use liberty_game::common::EquipmentItemList;
use liberty_game::common::ObjectId;
use liberty_game::common::OfferResponseType;
use liberty_game::common::RoomId;
use liberty_game::common::RunPermission;
use liberty_game::common::Side;
use liberty_game::common::StringId;
use liberty_game::common::SystemId;
use liberty_game::network::Packet;
use liberty_game::network::PacketFactory;
use liberty_game::network::ServerStub;
use liberty_game::network::ServerStubBase;
use liberty_game::server::ActivateCruiseRequest;
use liberty_game::server::ActivateEquipmentRequest;
use liberty_game::server::ActivateThrustersRequest;
use liberty_game::server::BadlandsCollisionInfo;
use liberty_game::server::BestPath;
use liberty_game::server::ChatId;
use liberty_game::server::CommResult;
use liberty_game::server::DialogButton;
use liberty_game::server::FireWeaponRequest;
use liberty_game::server::GoTradelaneRequest;
use liberty_game::server::IChatServer;
use liberty_game::server::IClient;
use liberty_game::server::IServer;
use liberty_game::server::InterfaceState;
use liberty_game::server::InvincibilityReason;
use liberty_game::server::JettisonCargoRequest;
use liberty_game::server::LoginRequest;
use liberty_game::server::MissionLogData;
use liberty_game::server::MunitionCollisionInfo;
use liberty_game::server::NewCharacterRequest;
use liberty_game::server::ObjectCollisionInfo;
use liberty_game::server::ObjectUpdateInfo;
use liberty_game::server::ServerModule;
use liberty_game::server::ServerStartupInfo;
use liberty_game::server::SetManeuverRequest;
use liberty_game::server::SetTargetRequest;
use liberty_game::server::TractorRequest;
use liberty_game::server::TradeResult;
use liberty_game::server::UseItemRequest;
use liberty_game::server::VisitEntry;
use liberty_game::server::space::ShipRequest;
use std::rc::Rc;
use std::rc::Weak;

pub struct LocalServerStub {
    pub this: Weak<Self>,
    pub base: ServerStubBase,
}

impl LocalServerStub {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ServerStubBase::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ServerStub for LocalServerStub {
    fn server_stub_base(&self) -> &ServerStubBase {
        &self.base
    }
    fn server_stub_rc(&self) -> Rc<dyn ServerStub> {
        self.rc()
    }
    fn push_to_server(&self, packet: &Rc<dyn Packet>) {
        let queue = RpcLocalModule::get_connection();
        if let Some(queue) = queue {
            queue.push_to_server(packet);
        }
    }
}

impl IServer for LocalServerStub {
    fn fire_weapon(&self, client: ClientId, request: &Rc<FireWeaponRequest>) {
        liberty_game::network::server_stub_fire_weapon(self, client, request)
    }
    fn activate_equipment(&self, client: ClientId, request: &Rc<ActivateEquipmentRequest>) {
        liberty_game::network::server_stub_activate_equipment(self, client, request)
    }
    fn activate_cruise(&self, client: ClientId, request: &Rc<ActivateCruiseRequest>) {
        liberty_game::network::server_stub_activate_cruise(self, client, request)
    }
    fn activate_thrusters(&self, client: ClientId, request: &Rc<ActivateThrustersRequest>) {
        liberty_game::network::server_stub_activate_thrusters(self, client, request)
    }
    fn set_target(&self, client: ClientId, request: &Rc<SetTargetRequest>) {
        liberty_game::network::server_stub_set_target(self, client, request)
    }
    fn tractor_objects(&self, client: ClientId, request: &Rc<TractorRequest>) {
        liberty_game::network::server_stub_tractor_objects(self, client, request)
    }
    fn go_tradelane(&self, client: ClientId, request: &Rc<GoTradelaneRequest>) {
        liberty_game::network::server_stub_go_tradelane(self, client, request)
    }
    fn stop_tradelane(
        &self,
        client: ClientId,
        ship: ObjectId,
        first_ring: ObjectId,
        second_ring: ObjectId,
    ) {
        liberty_game::network::server_stub_stop_tradelane(
            self,
            client,
            ship,
            first_ring,
            second_ring,
        )
    }
    fn jettison_cargo(&self, client: ClientId, request: &Rc<JettisonCargoRequest>) {
        liberty_game::network::server_stub_jettison_cargo(self, client, request)
    }
    fn startup(&self, startup: &Rc<ServerStartupInfo>) -> bool {
        let module = RpcLocalModule::current();
        *module.client.game_startup_client.borrow_mut() = startup.client.borrow().clone();
        *module.client.game_startup_chat_client.borrow_mut() = startup.chat_client.borrow().clone();

        let server_module = Side::Server.run(ServerModule::load);
        *module.server_module.borrow_mut() = Some(server_module.clone());
        let server: Rc<dyn IServer> = server_module.server.clone();
        *module.server.borrow_mut() = Some(server.clone());
        let chat_server: Rc<dyn IChatServer> = server_module.server.clone();

        let local = ServerStartupInfo::duplicate(startup);
        *local.client.borrow_mut() = Some(module.client.clone());
        *local.chat_client.borrow_mut() = Some(module.client.clone());

        if !Side::Server.run(|| server.startup(&local)) {
            return false;
        }

        *module.client.base.game_server.borrow_mut() = Some(server);
        *module.client.base.game_chat_server.borrow_mut() = Some(chat_server);

        let factory = PacketFactory::get_or_create(&mut module.packet_factory.borrow_mut());
        *self.base.factory.borrow_mut() = Some(factory.clone());
        PacketFactory::register_client_packets(&factory);
        PacketFactory::register_common_packets(&factory);
        true
    }
    fn shutdown(&self) {
        let module = RpcLocalModule::current();
        if module.queue.borrow().is_none() {
            return;
        }

        let server = module.server.borrow().clone();
        if let Some(server) = server {
            Side::Server.run(|| server.shutdown());
            *module.server.borrow_mut() = None;
        }

        *module.client.base.game_server.borrow_mut() = None;
        *module.client.base.game_chat_server.borrow_mut() = None;

        let server_module = module.server_module.borrow_mut().take();
        if let Some(server_module) = server_module {
            Side::Server.run(|| server_module.free());
        }

        *module.queue.borrow_mut() = None;

        let factory = self.base.factory.borrow_mut().take();
        if let Some(factory) = factory {
            factory.release(&mut module.packet_factory.borrow_mut());
        }

        module.client.close_connection();
    }
    fn update(&self) {
        RunPermission::give_server();
        let module = RpcLocalModule::current();

        loop {
            let Some(queue) = module.queue.borrow().clone() else {
                break;
            };
            let Some(packet) = queue.pop_for_client() else {
                break;
            };
            self.handle_packet(&packet);
        }

        RunPermission::wait_for_client();

        Side::Server.run(|| module.client.dispatch_messages());
    }
    fn elapse_time(&self, seconds: f32) {
        let server = RpcLocalModule::current().server.borrow().clone();
        if let Some(server) = server {
            Side::Server.run(|| server.elapse_time(seconds));
        }
    }
    fn connect(&self, address: &str, password: Option<&str>) {
        let module = RpcLocalModule::current();
        if module.queue.borrow().is_none() {
            *module.queue.borrow_mut() = Some(PacketQueue::new());
            module.client.connected.set(true);
        }

        let server = module.server.borrow().clone();
        if let Some(server) = server {
            Side::Server.run(|| server.connect(address, password));
        }
    }
    fn disconnect(&self, client: ClientId) {
        let module = RpcLocalModule::current();
        let server = module.server.borrow().clone();
        if let Some(server) = server {
            Side::Server.run(|| server.disconnect(client));
        }

        module.client.connected.set(false);
    }
    fn on_connect(&self, _client: ClientId) {}
    fn login(&self, request: &Rc<LoginRequest>, client: ClientId) {
        liberty_game::network::server_stub_login(self, request, client)
    }
    fn request_character_info(&self, client: ClientId, no_characters: bool) {
        liberty_game::network::server_stub_equest_character_info(self, client, no_characters)
    }
    fn character_select(&self, id: CharacterId, client: ClientId) {
        liberty_game::network::server_stub_character_select(self, id, client)
    }
    fn create_new_character(&self, request: &Rc<NewCharacterRequest>, client: ClientId) {
        liberty_game::network::server_stub_create_new_character(self, request, client)
    }
    fn destroy_character(&self, id: CharacterId, client: ClientId) {
        liberty_game::network::server_stub_destroy_character(self, id, client)
    }
    fn character_skip_autosave(&self, client: ClientId) {
        liberty_game::network::server_stub_character_skip_autosave(self, client)
    }
    fn request_ship_archetype(&self, archetype_id: ArchetypeId, client: ClientId) {
        liberty_game::network::server_stub_equest_ship_archetype(self, archetype_id, client)
    }
    fn request_hull_status(&self, status: f32, client: ClientId) {
        liberty_game::network::server_stub_equest_hull_status(self, status, client)
    }
    fn request_collision_groups(&self, groups: &[CollisionGroupState], client: ClientId) {
        liberty_game::network::server_stub_equest_collision_groups(self, groups, client)
    }
    fn request_equipment(&self, equipment: &Rc<EquipmentItemList>, client: ClientId) {
        liberty_game::network::server_stub_equest_equipment(self, equipment, client)
    }
    fn request_add_item(
        &self,
        archetype_id: ArchetypeId,
        hardpoint: Option<&str>,
        count: i32,
        status: f32,
        mounted: bool,
        client: ClientId,
    ) {
        liberty_game::network::server_stub_equest_add_item(
            self,
            archetype_id,
            hardpoint,
            count,
            status,
            mounted,
            client,
        )
    }
    fn request_remove_item(&self, slot_id: u16, count: i32, client: ClientId) {
        liberty_game::network::server_stub_equest_remove_item(self, slot_id, count, client)
    }
    fn request_modify_item(
        &self,
        slot_id: u16,
        hardpoint: Option<&str>,
        count: i32,
        status: f32,
        mounted: bool,
        client: ClientId,
    ) {
        liberty_game::network::server_stub_equest_modify_item(
            self, slot_id, hardpoint, count, status, mounted, client,
        )
    }
    fn request_set_cash(&self, cash: i32, client: ClientId) {
        liberty_game::network::server_stub_equest_set_cash(self, cash, client)
    }
    fn request_change_cash(&self, delta: i32, client: ClientId) {
        liberty_game::network::server_stub_equest_change_cash(self, delta, client)
    }
    fn base_enter(&self, base_id: BaseId, client: ClientId) {
        liberty_game::network::server_stub_base_enter(self, base_id, client)
    }
    fn base_exit(&self, base_id: BaseId, client: ClientId) {
        liberty_game::network::server_stub_base_exit(self, base_id, client)
    }
    fn location_enter(&self, location_id: RoomId, client: ClientId) {
        liberty_game::network::server_stub_location_enter(self, location_id, client)
    }
    fn location_exit(&self, location_id: RoomId, client: ClientId) {
        liberty_game::network::server_stub_location_exit(self, location_id, client)
    }
    fn base_info_request(&self, base_id: BaseId, client: ClientId, enter: bool) {
        liberty_game::network::server_stub_base_info_request(self, base_id, client, enter)
    }
    fn location_info_request(&self, location_id: RoomId, client: ClientId, enter: bool) {
        liberty_game::network::server_stub_location_info_request(self, location_id, client, enter)
    }
    fn select_gameflow_object(&self, object: u32, client: ClientId) {
        liberty_game::network::server_stub_select_gameflow_object(self, object, client)
    }
    fn mission_response(
        &self,
        id: u32,
        r#type: OfferResponseType,
        accepted: bool,
        client: ClientId,
    ) {
        liberty_game::network::server_stub_mission_response(self, id, r#type, accepted, client)
    }
    fn system_switch_out_complete(&self, ship: ObjectId, client: ClientId) {
        liberty_game::network::server_stub_system_switch_out_complete(self, ship, client)
    }
    fn player_launch(&self, ship: ObjectId, client: ClientId) {
        liberty_game::network::server_stub_player_launch(self, ship, client)
    }
    fn launch_complete(&self, from: ObjectId, ship: ObjectId, client: ClientId) {
        liberty_game::network::server_stub_launch_complete(self, from, ship, client)
    }
    fn jump_in_complete(&self, ship: ObjectId, client: ClientId) {
        liberty_game::network::server_stub_jump_in_complete(self, ship, client)
    }
    fn hail(&self, ship: ObjectId, target: ObjectId, client: ClientId) {
        liberty_game::network::server_stub_hail(self, ship, target, client)
    }
    fn update_object(&self, update: &Rc<ObjectUpdateInfo>, client: ClientId) {
        liberty_game::network::server_stub_update_object(self, update, client)
    }
    fn munition_collision(&self, collision: &Rc<MunitionCollisionInfo>, client: ClientId) {
        liberty_game::network::server_stub_munition_collision(self, collision, client)
    }
    fn badlands_collision(&self, collision: BadlandsCollisionInfo, client: ClientId) {
        liberty_game::network::server_stub_badlands_collision(self, collision, client)
    }
    fn object_collision(&self, collision: ObjectCollisionInfo, client: ClientId) {
        liberty_game::network::server_stub_object_collision(self, collision, client)
    }
    fn request_use_item(&self, request: UseItemRequest, client: ClientId) {
        liberty_game::network::server_stub_equest_use_item(self, request, client)
    }
    fn request_invincibility(
        &self,
        ship: ObjectId,
        enable: bool,
        reason: InvincibilityReason,
        client: ClientId,
    ) {
        liberty_game::network::server_stub_equest_invincibility(self, ship, enable, reason, client)
    }
    fn save_game(&self, id: CharacterId, description: Option<&str>, client: ClientId) {
        liberty_game::network::server_stub_save_game(self, id, description, client)
    }
    fn mission_save_b(&self, client: ClientId, save_string_id: StringId) {
        liberty_game::network::server_stub_mission_save_b(self, client, save_string_id)
    }
    fn request_event(
        &self,
        r#type: ShipRequest,
        ship: ObjectId,
        target: ObjectId,
        next_ring: ObjectId,
        no_timeout: bool,
        client: ClientId,
    ) {
        liberty_game::network::server_stub_equest_event(
            self, r#type, ship, target, next_ring, no_timeout, client,
        )
    }
    fn request_cancel(
        &self,
        r#type: ShipRequest,
        ship: ObjectId,
        target: ObjectId,
        client: ClientId,
    ) {
        liberty_game::network::server_stub_equest_cancel(self, r#type, ship, target, client)
    }
    fn mine_asteroid(
        &self,
        system_id: SystemId,
        position: Vec3,
        crate_id: ArchetypeId,
        loot_id: ArchetypeId,
        count: u32,
    ) {
        liberty_game::network::server_stub_mine_asteroid(
            self, system_id, position, crate_id, loot_id, count,
        )
    }
    fn comm_complete(&self, sender: ObjectId, receiver: ObjectId, line: u32, result: CommResult) {
        liberty_game::network::server_stub_comm_complete(self, sender, receiver, line, result)
    }
    fn request_create_ship(&self, client: ClientId) {
        liberty_game::network::server_stub_equest_create_ship(self, client)
    }
    fn scan_cargo(&self, scanner: ObjectId, target: ObjectId, client: ClientId) {
        liberty_game::network::server_stub_scan_cargo(self, scanner, target, client)
    }
    fn set_maneuver(&self, client: ClientId, request: SetManeuverRequest) {
        liberty_game::network::server_stub_set_maneuver(self, client, request)
    }
    fn abort_mission(&self, client: ClientId) {
        liberty_game::network::server_stub_abort_mission(self, client)
    }
    fn rtc_done(&self, scene: u32) {
        liberty_game::network::server_stub_tc_done(self, scene)
    }
    #[cfg(feature = "testing")]
    fn test_command(&self, client: ClientId, command: liberty_game::TestCommand) {
        liberty_game::network::server_stub_test_command(self, client, command)
    }
    fn set_weapon_group(&self, client: ClientId, groups: String) {
        liberty_game::network::server_stub_set_weapon_group(self, client, groups)
    }
    fn set_visited_state(&self, client: ClientId, visits: &[VisitEntry]) {
        liberty_game::network::server_stub_set_visited_state(self, client, visits)
    }
    fn request_best_path(&self, client: ClientId, request: &Rc<BestPath>) {
        liberty_game::network::server_stub_equest_best_path(self, client, request)
    }
    fn request_player_stats(&self, client: ClientId) {
        liberty_game::network::server_stub_equest_player_stats(self, client)
    }
    fn pop_up_dialog(&self, client: ClientId, button: DialogButton) {
        liberty_game::network::server_stub_pop_up_dialog(self, client, button)
    }
    fn request_group_positions(&self, client: ClientId) {
        liberty_game::network::server_stub_equest_group_positions(self, client)
    }
    fn set_mission_log(&self, client: ClientId, log: &Rc<MissionLogData>) {
        liberty_game::network::server_stub_set_mission_log(self, client, log)
    }
    fn set_interface_state(&self, client: ClientId, state: InterfaceState) {
        liberty_game::network::server_stub_set_interface_state(self, client, state)
    }
    fn request_rank_level(&self, client: ClientId) {
        liberty_game::network::server_stub_equest_rank_level(self, client)
    }
    fn initiate_trade(&self, client: ClientId, target: ClientId) {
        liberty_game::network::server_stub_initiate_trade(self, client, target)
    }
    fn terminate_trade(&self, client: ClientId, result: TradeResult) {
        liberty_game::network::server_stub_terminate_trade(self, client, result)
    }
    fn accept_trade(&self, client: ClientId, accept: bool) {
        liberty_game::network::server_stub_accept_trade(self, client, accept)
    }
    fn set_trade_money(&self, client: ClientId, money: u32) {
        liberty_game::network::server_stub_set_trade_money(self, client, money)
    }
    fn add_trade_equipment(&self, client: ClientId, item: &Rc<EquipmentItem>) {
        liberty_game::network::server_stub_add_trade_equipment(self, client, item)
    }
    fn remove_trade_equipment(&self, client: ClientId, item: &Rc<EquipmentItem>) {
        liberty_game::network::server_stub_emove_trade_equipment(self, client, item)
    }
    fn request_trade(&self, client: ClientId, target: ClientId) {
        liberty_game::network::server_stub_equest_trade(self, client, target)
    }
    fn stop_trade_request(&self, client: ClientId, requester: ClientId) {
        liberty_game::network::server_stub_stop_trade_request(self, client, requester)
    }
    fn request_difficulty_scale(&self, scale: f32, client: ClientId) {
        liberty_game::network::server_stub_equest_difficulty_scale(self, scale, client)
    }
    fn get_server_id(&self) -> u32 {
        liberty_game::network::server_stub_get_server_id(self)
    }
    fn get_server_signature(&self) -> Option<String> {
        liberty_game::network::server_stub_get_server_signature(self)
    }
    fn dock(&self, base: BaseId, client: ClientId) {
        liberty_game::network::server_stub_dock(self, base, client)
    }
}

impl IChatServer for LocalServerStub {
    fn submit_chat(
        &self,
        from: ChatId,
        size: u32,
        rdl: Option<Vec<u8>>,
        recipient: ChatId,
        system: Option<SystemId>,
    ) {
        liberty_game::network::server_stub_submit_chat(self, from, size, rdl, recipient, system)
    }
}
