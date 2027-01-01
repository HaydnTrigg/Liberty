use crate::remote_server::RemoteServerModule;
use glam::Vec3;
use liberty_files::ini::Numbers;
use liberty_game::common::ArchetypeId;
use liberty_game::common::BaseId;
use liberty_game::common::CharacterId;
use liberty_game::common::ClientId;
use liberty_game::common::EquipmentItem;
use liberty_game::common::EquipmentItemList;
use liberty_game::common::GoodId;
use liberty_game::common::NetworkQuality;
use liberty_game::common::ObjectId;
use liberty_game::common::OfferResponseType;
use liberty_game::common::RoomId;
use liberty_game::common::RunPermission;
use liberty_game::common::StringId;
use liberty_game::common::SystemId;
use liberty_game::network::Packet;
use liberty_game::network::PacketDirection;
use liberty_game::network::PacketFactory;
use liberty_game::network::PacketResult;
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
use liberty_game::server::RepairRequest;
use liberty_game::server::ServerStartupInfo;
use liberty_game::server::SetManeuverRequest;
use liberty_game::server::SetTargetRequest;
use liberty_game::server::TractorRequest;
use liberty_game::server::TradeResult;
use liberty_game::server::UseItemRequest;
use liberty_game::server::VisitEntry;
use liberty_game::server::space::ShipRequest;
use liberty_network::ClientSession;
use liberty_network::ConnectResult;
use liberty_network::ConnectionStatistics;
use liberty_network::IClientHandler;
use liberty_network::IConnectionHandler;
use liberty_network::NetworkApplication;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static REMOTE_GAME_SERVER_SOURCE_PORT: Cell<u16> = Cell::new(Default::default());
}

#[cfg(feature = "testing")]
pub type PacketHook = Rc<dyn Fn(RemotePacket, &[u8]) -> bool>;

pub struct RemoteGameServer {
    pub this: Weak<Self>,
    pub base: ServerStubBase,
    session: ClientSession,
    client: RefCell<Option<Rc<dyn IClient>>>,
    #[cfg(feature = "testing")]
    pub packet_hook: RefCell<Option<PacketHook>>,
    #[cfg(feature = "testing")]
    delays: Option<[crate::test::PacketDelay; 2]>,
}

#[cfg(feature = "testing")]
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum RemotePacket {
    Sent,
    Received,
}

impl RemoteGameServer {
    pub const ADDRESS_PREFIX: &str = "tcpip, ";
    pub const HOST_SEPARATOR: u16 = 124;
    pub const MAX_PACKET_SIZE: u32 = 10240;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ServerStubBase::new(),
            session: ClientSession::new(NetworkApplication::APPLICATION_ID),
            client: RefCell::new(None),
            #[cfg(feature = "testing")]
            packet_hook: RefCell::new(None),
            #[cfg(feature = "testing")]
            delays: crate::test::PacketDelay::from_environment(1)
                .zip(crate::test::PacketDelay::from_environment(2))
                .map(|(incoming, outgoing)| [incoming, outgoing]),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn source_port() -> u16 {
        REMOTE_GAME_SERVER_SOURCE_PORT.with(Cell::get)
    }
    pub fn set_source_port(value: u16) {
        REMOTE_GAME_SERVER_SOURCE_PORT.with(|cell| cell.set(value));
    }
    pub fn ping_delay(&self) -> u32 {
        self.session.ping_delay()
    }
    pub fn pings_answered(&self) -> u32 {
        self.session.pings_answered()
    }
    pub fn is_connected(&self) -> bool {
        self.session.is_connected()
    }
    pub fn statistics(&self) -> ConnectionStatistics {
        self.session.statistics()
    }
    pub fn connected(&self, result: ConnectResult) {
        if result != ConnectResult::Ok {
            (RemoteServerModule::current().handle_connect_error)(result);
        }
    }
    pub fn disconnected(&self) {
        let client = self.client.borrow().clone();
        if let Some(client) = client {
            client.drop_client(ClientId::none());
        }
    }
    #[cfg(feature = "testing")]
    fn is_taken(&self, packet: &[u8]) -> bool {
        let hook = self.packet_hook.borrow().clone();
        hook.is_some_and(|hook| !hook(RemotePacket::Received, packet))
    }
    #[cfg(not(feature = "testing"))]
    fn is_taken(&self, _packet: &[u8]) -> bool {
        false
    }
    #[cfg(feature = "testing")]
    fn arrived(&self, message: &[u8]) {
        match &self.delays {
            Some([incoming, _]) => incoming.hold(message),
            None => self.received(message),
        }
    }
    #[cfg(not(feature = "testing"))]
    fn arrived(&self, message: &[u8]) {
        self.received(message);
    }
    #[cfg(feature = "testing")]
    fn release_delayed(&self) {
        if let Some([incoming, outgoing]) = &self.delays {
            while let Some(message) = outgoing.release() {
                self.session.send(&message);
            }
            while let Some(message) = incoming.release() {
                self.received(&message);
            }
        }
    }
    #[cfg(feature = "testing")]
    fn send(&self, message: &[u8]) {
        match &self.delays {
            Some([_, outgoing]) => outgoing.hold(message),
            None => {
                self.session.send(message);
            }
        }
    }
    #[cfg(not(feature = "testing"))]
    fn send(&self, message: &[u8]) {
        self.session.send(message);
    }
    pub fn received(&self, message: &[u8]) {
        let mut position = 0usize;
        while message.len() - position >= 2 {
            let header = u16::from_le_bytes([message[position], message[position + 1]]);
            position += 2;

            let factory = self.base.factory.borrow().clone();
            let Some(packet) = factory.and_then(|factory| {
                factory.create_packet(
                    PacketDirection((header >> 8) as u32),
                    (header & 0xFF) as u32,
                )
            }) else {
                continue;
            };

            let mut read = 0;
            if packet.deserialize(
                &message[position..],
                (message.len() - position) as u32,
                &mut read,
            ) != PacketResult::Ok
            {
                continue;
            }
            let start = position - 2;
            position += read as usize;
            if self.is_taken(&message[start..position]) {
                continue;
            }
            self.handle_packet(&packet);
        }
    }
}

struct RemoteGameServerHandler<'a>(&'a RemoteGameServer);

impl IConnectionHandler for RemoteGameServerHandler<'_> {
    fn received(&mut self, message: &[u8]) {
        self.0.arrived(message);
    }
    fn disconnected(&mut self) {
        self.0.disconnected();
    }
}

impl IClientHandler for RemoteGameServerHandler<'_> {
    fn connected(&mut self, result: ConnectResult) {
        self.0.connected(result);
    }
}

impl ServerStub for RemoteGameServer {
    fn server_stub_base(&self) -> &ServerStubBase {
        &self.base
    }
    fn server_stub_rc(&self) -> Rc<dyn ServerStub> {
        self.rc()
    }
    fn push_to_server(&self, packet: &Rc<dyn Packet>) {
        let mut buffer = vec![0u8; Self::MAX_PACKET_SIZE as usize];
        let mut written = 0;
        if packet.serialize(&mut buffer, Self::MAX_PACKET_SIZE, &mut written) == PacketResult::Ok {
            #[cfg(feature = "testing")]
            {
                let hook = self.packet_hook.borrow().clone();
                if let Some(hook) = hook {
                    hook(RemotePacket::Sent, &buffer[..written as usize]);
                }
            }
            self.send(&buffer[..written as usize]);
        }
    }
}

impl IServer for RemoteGameServer {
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
        let client = startup.client.borrow().clone();
        *self.client.borrow_mut() = client.clone();
        let Some(client) = client else {
            return false;
        };

        let started = client.startup(startup.session.get().max_players, startup.port.get() as u32);
        if started {
            let factory = PacketFactory::get_or_create(
                &mut RemoteServerModule::current().packet_factory.borrow_mut(),
            );
            *self.base.factory.borrow_mut() = Some(factory.clone());
            PacketFactory::register_client_packets(&factory);
            PacketFactory::register_common_packets(&factory);
            PacketFactory::register_server_packets(&factory);
        }
        started
    }
    fn shutdown(&self) {
        let client = self.client.borrow().clone();
        if let Some(client) = client {
            client.shutdown();
            *self.client.borrow_mut() = None;
        }

        self.session.dispose();

        let factory = self.base.factory.borrow_mut().take();
        if let Some(factory) = factory {
            factory.release(&mut RemoteServerModule::current().packet_factory.borrow_mut());
        }
    }
    fn update(&self) {
        RunPermission::give_server();
        self.session.poll(&mut RemoteGameServerHandler(self));
        #[cfg(feature = "testing")]
        self.release_delayed();
        RunPermission::wait_for_client();
    }
    fn elapse_time(&self, _seconds: f32) {}
    fn connect(&self, address: &str, password: Option<&str>) {
        let Some(colon) = address.rfind(':') else {
            return;
        };
        let host_start = colon.min(Self::ADDRESS_PREFIX.len());
        let hosts: Vec<&str> = address[host_start..colon]
            .split(char::from(Self::HOST_SEPARATOR as u8))
            .collect();

        let mut ports: Vec<u16> = Vec::new();
        let mut end = address.len();
        while end > colon {
            let first = match address[..end].rfind(',') {
                Some(comma) if comma >= colon => comma + 1,
                _ => colon + 1,
            };
            ports.push(Numbers::parse_clamped_int(&address[first..]) as u16);
            end = first - 1;
        }

        self.session
            .connect(&hosts, &ports, password.unwrap_or(""), Self::source_port());
    }
    fn disconnect(&self, _client: ClientId) {
        self.disconnected();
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
    fn buy_ship(&self, package: GoodId, loadout: &Rc<EquipmentItemList>, client: ClientId) {
        liberty_game::network::server_stub_buy_ship(self, package, loadout, client)
    }
    fn buy_good(&self, good: GoodId, count: i32, hardpoint: Option<&str>, client: ClientId) {
        liberty_game::network::server_stub_buy_good(self, good, count, hardpoint, client)
    }
    fn sell_good(&self, slot_id: u16, count: i32, client: ClientId) {
        liberty_game::network::server_stub_sell_good(self, slot_id, count, client)
    }
    fn mount_item(&self, slot_id: u16, hardpoint: &str, client: ClientId) {
        liberty_game::network::server_stub_mount_item(self, slot_id, hardpoint, client)
    }
    fn unmount_item(&self, slot_id: u16, client: ClientId) {
        liberty_game::network::server_stub_unmount_item(self, slot_id, client)
    }
    fn pause(&self, client: ClientId, paused: bool) {
        liberty_game::network::server_stub_pause(self, client, paused)
    }
    fn set_network_quality(&self, client: ClientId, quality: NetworkQuality) {
        liberty_game::network::server_stub_set_network_quality(self, client, quality)
    }
    fn clock_ping(&self, client: ClientId, sent: f64) {
        liberty_game::network::server_stub_clock_ping(self, client, sent)
    }
    fn repair(&self, request: &RepairRequest, client: ClientId) {
        liberty_game::network::server_stub_repair(self, request, client)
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

impl IChatServer for RemoteGameServer {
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
