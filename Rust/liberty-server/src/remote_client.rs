use liberty_game::server::ClientAudioMusicSet;
use liberty_game::server::CommMessage;
use std::cell::{Cell, Ref, RefCell};
use std::rc::{Rc, Weak};
use std::sync::Arc;

use indexmap::IndexMap;
use liberty_acme::{AcmeCertificates, AcmeChallenge, AcmeLog, AcmeLogLevel, AcmeSettings};
use liberty_files::file_systems::FileSystem;
use liberty_game::network;
use liberty_game::network::{
    ClientStub, ClientStubBase, PacketDirection, PacketFactory, PacketResult, PacketType,
    ServerConnectResponsePacket,
};
use liberty_game::server::{ChatId, IChatClient, IClient};
use liberty_network::{
    Connection, HostSession, IConnectionHandler, ListedServer, NetworkApplication,
};
use liberty_platform::{Log, LogSeverity};

use crate::{ServerConfig, ServerVersion};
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
use liberty_game::network::Packet;
use liberty_game::server::ActivateCruiseRequest;
use liberty_game::server::ActivateEquipmentRequest;
use liberty_game::server::ActivateObjectPacket;
use liberty_game::server::ActivateThrustersRequest;
use liberty_game::server::BestPath;
use liberty_game::server::BurnFusePacket;
use liberty_game::server::CharacterListPacket;
use liberty_game::server::CharacterSelectVerifiedPacket;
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

pub struct RemoteClient {
    this: Weak<RemoteClient>,
    base: ClientStubBase,
    config: Rc<RefCell<ServerConfig>>,
    session: HostSession,
    connections: RefCell<IndexMap<ClientId, Connection>>,
    send_buffer: RefCell<Vec<u8>>,
    next_slot: Cell<u32>,
    acme: RefCell<Option<AcmeCertificates>>,
    public_addresses: RefCell<Vec<String>>,
}

impl RemoteClient {
    const SEND_BUFFER_SIZE: u32 = 10240;

    const LARGE_SEND_BUFFER_SIZE: u32 = 102400;

    const HTTPS_PORT: i32 = 443;

    const ACME_PROFILE: &str = "shortlived";

    pub fn new(config: Rc<RefCell<ServerConfig>>) -> Rc<RemoteClient> {
        Rc::new_cyclic(|this: &Weak<RemoteClient>| {
            let owner = this.clone();
            RemoteClient {
                this: this.clone(),
                base: ClientStubBase::new(),
                config,
                session: HostSession::new(
                    NetworkApplication::APPLICATION_ID,
                    Box::new(move |connection| match owner.upgrade() {
                        Some(owner) => owner.accept(connection),
                        None => <dyn IConnectionHandler>::none(),
                    }),
                ),
                connections: RefCell::new(IndexMap::new()),
                send_buffer: RefCell::new(vec![0; Self::SEND_BUFFER_SIZE as usize]),
                next_slot: Cell::new(0),
                acme: RefCell::new(None),
                public_addresses: RefCell::new(Vec::new()),
            }
        })
    }

    pub fn connections(&self) -> Ref<'_, IndexMap<ClientId, Connection>> {
        self.connections.borrow()
    }

    pub fn listing(&self) -> ListedServer {
        self.session.info()
    }

    fn factory(&self) -> Option<Rc<PacketFactory>> {
        self.base.factory.borrow().clone()
    }

    fn configure_web_socket(&self) -> bool {
        let (port, certificate, key, acme) = {
            let config = self.config.borrow();
            (
                config.web_socket_port,
                config.web_socket_certificate.clone(),
                config.web_socket_key.clone(),
                config.web_socket_acme,
            )
        };
        self.session.set_web_socket_port(port as u16);
        if port != 0 && acme {
            return self.configure_acme(port);
        }
        if port == 0 || certificate.is_empty() {
            return true;
        }
        let certificate = ServerConfig::local_path(&certificate);
        let key = ServerConfig::local_path(&key);
        let chain = match FileSystem::read_all_bytes(&certificate) {
            Ok(chain) => chain,
            Err(error) => {
                Log::write(
                    LogSeverity::Error,
                    &format!("Cannot read the WebSocket certificate {certificate}: {error}"),
                );
                return false;
            }
        };
        let private_key = match FileSystem::read_all_bytes(&key) {
            Ok(private_key) => private_key,
            Err(error) => {
                Log::write(
                    LogSeverity::Error,
                    &format!("Cannot read the WebSocket key {key}: {error}"),
                );
                return false;
            }
        };
        if !self.session.set_certificate(&chain, &private_key) {
            return false;
        }
        Log::write(
            LogSeverity::Trace1,
            &format!(
                "Serving secure WebSocket clients with the certificate {certificate} and the key {key}."
            ),
        );
        true
    }

    fn configure_acme(&self, port: i32) -> bool {
        let settings = {
            let config = self.config.borrow();
            let root = config.web_socket_acme_root_certificate.clone();
            let root_certificate = if root.is_empty() {
                Vec::new()
            } else {
                let root = ServerConfig::local_path(&root);
                match FileSystem::read_all_bytes(&root) {
                    Ok(bytes) => bytes,
                    Err(error) => {
                        Log::write(
                            LogSeverity::Error,
                            &format!("Cannot read the ACME root certificate {root}: {error}"),
                        );
                        return false;
                    }
                }
            };
            AcmeSettings {
                identifiers: Vec::new(),
                email: config.web_socket_acme_email.clone(),
                directory: config.web_socket_acme_directory.clone(),
                profile: Self::ACME_PROFILE.to_string(),
                cache: ServerConfig::local_path(&config.web_socket_acme_cache),
                root_certificate,
                challenge: if port == Self::HTTPS_PORT {
                    AcmeChallenge::TlsAlpn01
                } else {
                    AcmeChallenge::Http01(config.web_socket_acme_http_port as u16)
                },
            }
        };
        let challenge = match settings.challenge {
            AcmeChallenge::TlsAlpn01 => format!("TLS-ALPN-01 on TCP port {port}"),
            AcmeChallenge::Http01(http_port) => format!("HTTP-01 on TCP port {http_port}"),
        };
        let log: AcmeLog = Arc::new(|level, message| match level {
            AcmeLogLevel::Information => Log::notice(message),
            AcmeLogLevel::Warning => Log::warning(message),
        });
        let acme = AcmeCertificates::start(settings, log);
        match acme.server_config(&[b"http/1.1"]) {
            Ok(config) => self.session.set_server_config(config),
            Err(error) => {
                Log::write(
                    LogSeverity::Error,
                    &format!("Cannot set up secure WebSocket clients: {error}"),
                );
                return false;
            }
        }
        Log::write(
            LogSeverity::Trace1,
            &format!(
                "Serving secure WebSocket clients with ACME certificates for the public addresses ({challenge}); the list server tells the addresses."
            ),
        );
        *self.acme.borrow_mut() = Some(acme);
        true
    }

    pub fn uses_acme(&self) -> bool {
        self.acme.borrow().is_some()
    }

    pub fn set_public_addresses(&self, addresses: Vec<String>) {
        if addresses.is_empty() || *self.public_addresses.borrow() == addresses {
            return;
        }
        if let Some(acme) = self.acme.borrow().as_ref() {
            acme.set_identifiers(addresses.clone());
        }
        *self.public_addresses.borrow_mut() = addresses;
    }

    fn accept(&self, connection: &Connection) -> Box<dyn IConnectionHandler> {
        let max_players = self.session.max_players();
        let mut client = ClientId::none();
        let mut tried = 0;
        while tried < max_players && client == ClientId::none() {
            let next = ClientId::from_slot(self.next_slot.get().wrapping_add(tried) % max_players);
            if !self.connections.borrow().contains_key(&next) {
                client = next;
            }
            tried += 1;
        }
        if client == ClientId::none() {
            connection.disconnect();
            return <dyn IConnectionHandler>::none();
        }

        self.next_slot.set(client.slot().wrapping_add(1));
        self.connections
            .borrow_mut()
            .insert(client, connection.clone());
        if let Some(packet) = PacketFactory::new_packet::<ServerConnectResponsePacket>(
            self.factory().as_ref(),
            PacketType::ConnectResponse,
        ) {
            packet.base.value.set(client.value);
            let packet: Rc<dyn Packet> = packet;
            self.send_packet(client, Some(&packet));
        }
        self.game_server().on_connect(client);
        Box::new(Handler {
            owner: self.this.clone(),
            connection: connection.clone(),
            client,
        })
    }

    fn holds(&self, client: ClientId, connection: &Connection) -> bool {
        self.connections
            .borrow()
            .get(&client)
            .is_some_and(|current| current == connection)
    }

    fn disconnected(&self, connection: &Connection, client: ClientId) {
        if self.holds(client, connection) {
            self.drop_client(client);
        }
    }

    fn receive(&self, connection: &Connection, client: ClientId, data: &[u8]) {
        let mut offset = 0usize;
        while offset < data.len() && self.holds(client, connection) {
            if data.len() - offset < size_of::<u16>() {
                connection.disconnect();
                return;
            }

            let r#type = u16::from_le_bytes([data[offset], data[offset + 1]]);
            offset += size_of::<u16>();

            let mut read = 0u32;
            let packet = self.factory().and_then(|factory| {
                factory.create_packet(
                    PacketDirection((r#type >> 8) as u32),
                    (r#type & 0xFF) as u32,
                )
            });
            let Some(packet) = packet else {
                connection.disconnect();
                return;
            };
            if packet.deserialize(&data[offset..], (data.len() - offset) as u32, &mut read)
                != PacketResult::Ok
            {
                connection.disconnect();
                return;
            }

            self.handle_packet(client, &packet);
            offset += read as usize;
        }
    }

    fn announce(&self) {
        let (allow_pvp, allow_new_players, name, description, has_password, experimental) = {
            let config = self.config.borrow();
            (
                config.allow_pvp,
                config.allow_new_players,
                config.name.clone(),
                config.description.clone(),
                !config.password.is_empty(),
                config.experimental,
            )
        };
        let server = self.game_server();
        let signature = server.get_server_signature();
        self.session.set_info(ListedServer {
            port: self.session.port(),
            name,
            description,
            max_players: self.session.max_players() as i32,
            has_password,
            allow_pvp,
            allow_new_players,
            version: ServerVersion::packed() as u32,
            id: server.get_server_id(),
            key: signature.unwrap_or_default(),
            web_socket_port: self.session.web_socket_port(),
            web_socket_secure: self.session.is_secure(),
            experimental,
            ..ListedServer::default()
        });
    }
}

struct Handler {
    owner: Weak<RemoteClient>,
    connection: Connection,
    client: ClientId,
}

impl IConnectionHandler for Handler {
    fn received(&mut self, message: &[u8]) {
        if let Some(owner) = self.owner.upgrade() {
            owner.receive(&self.connection, self.client, message);
        }
    }

    fn disconnected(&mut self) {
        if let Some(owner) = self.owner.upgrade() {
            owner.disconnected(&self.connection, self.client);
        }
    }
}

impl ClientStub for RemoteClient {
    fn client_stub_base(&self) -> &ClientStubBase {
        &self.base
    }

    fn client_stub_rc(&self) -> Rc<dyn ClientStub> {
        self.this.upgrade().expect("The remote client is alive.")
    }
}

impl IChatClient for RemoteClient {
    fn dispatch_chat(&self, recipient: ChatId, from: ChatId, size: u32, rdl: Option<&mut [u8]>) {
        network::client_stub_dispatch_chat(self, recipient, from, size, rdl)
    }
}

impl IClient for RemoteClient {
    fn startup(&self, max_players: u32, port: u32) -> bool {
        self.session.set_password(&self.config.borrow().password);
        self.session.set_max_players(max_players);
        *self.base.factory.borrow_mut() = Some(PacketFactory::new());

        if !self.configure_web_socket() {
            Log::write(
                LogSeverity::Trace1,
                "RemoteClient.Startup: could not set up the WebSocket clients",
            );
            return false;
        }
        if !self.session.host(port as u16) {
            Log::write(
                LogSeverity::Trace1,
                "RemoteClient.Startup: could not host the session",
            );
            Log::write(
                LogSeverity::Trace1,
                "RemoteClient.Startup: Could not initialize server sockets.",
            );
            return false;
        }

        let factory = self.factory().expect("The factory was just made.");
        PacketFactory::register_common_packets(&factory);
        PacketFactory::register_server_packets(&factory);
        PacketFactory::register_client_packets(&factory);
        self.announce();
        true
    }

    fn shutdown(&self) {
        Log::write(
            LogSeverity::Trace1,
            "RemoteClient.Shutdown: shut down the transmit layer",
        );
        *self.base.factory.borrow_mut() = None;
        self.session.dispose();
        *self.acme.borrow_mut() = None;
    }

    fn dispatch_messages(&self) {
        self.session.poll();
    }

    fn send_packet(&self, client: ClientId, packet: Option<&Rc<dyn Packet>>) {
        let Some(connection) = self.connections.borrow().get(&client).cloned() else {
            return;
        };
        let Some(packet) = packet else {
            connection.disconnect();
            return;
        };

        let mut size = 0u32;
        {
            let mut buffer = self.send_buffer.borrow_mut();
            buffer.fill(0);
            if packet.serialize(&mut buffer, Self::SEND_BUFFER_SIZE, &mut size) == PacketResult::Ok
            {
                connection.send(&buffer[..size as usize]);
                return;
            }
        }

        let mut large = vec![0u8; Self::LARGE_SEND_BUFFER_SIZE as usize];
        if packet.serialize(&mut large, Self::LARGE_SEND_BUFFER_SIZE, &mut size) == PacketResult::Ok
        {
            connection.send(&large[..size as usize]);
        }
    }

    fn drop_client(&self, client: ClientId) {
        let connection = self.connections.borrow().get(&client).cloned();
        if let Some(connection) = connection {
            connection.disconnect();
        }
        self.game_server().disconnect(client);
        self.connections.borrow_mut().shift_remove(&client);
    }

    fn get_link_saturation(&self, client: ClientId) -> f64 {
        self.connections
            .borrow()
            .get(&client)
            .map_or(0.0, |connection| connection.link_saturation())
    }

    fn send_fire_weapon(&self, client: ClientId, request: &Rc<FireWeaponRequest>) {
        network::client_stub_send_fire_weapon(self, client, request)
    }

    fn send_activate_equipment(&self, client: ClientId, request: &Rc<ActivateEquipmentRequest>) {
        network::client_stub_send_activate_equipment(self, client, request)
    }

    fn send_activate_cruise(&self, client: ClientId, request: &Rc<ActivateCruiseRequest>) {
        network::client_stub_send_activate_cruise(self, client, request)
    }

    fn send_activate_thrusters(&self, client: ClientId, request: &Rc<ActivateThrustersRequest>) {
        network::client_stub_send_activate_thrusters(self, client, request)
    }

    fn send_set_target(&self, client: ClientId, request: &Rc<SetTargetRequest>) {
        network::client_stub_send_set_target(self, client, request)
    }

    fn send_tractor_objects(&self, client: ClientId, request: &Rc<TractorRequest>) {
        network::client_stub_send_tractor_objects(self, client, request)
    }

    fn send_go_tradelane(&self, client: ClientId, request: &Rc<GoTradelaneRequest>) {
        network::client_stub_send_go_tradelane(self, client, request)
    }

    fn send_stop_tradelane(&self, client: ClientId, ship: ObjectId, first_ring: ObjectId) {
        network::client_stub_send_stop_tradelane(self, client, ship, first_ring)
    }

    fn send_jettison_cargo(&self, client: ClientId, request: &Rc<JettisonCargoRequest>) {
        network::client_stub_send_jettison_cargo(self, client, request)
    }

    fn connect_response(&self, client: ClientId) {
        network::client_stub_connect_response(self, client)
    }

    fn send_login_response(&self, client: ClientId, packet: &Rc<LoginResponsePacket>) {
        network::client_stub_send_login_response(self, client, packet)
    }

    fn send_character_info(&self, client: ClientId, packet: &Rc<CharacterListPacket>) {
        network::client_stub_send_character_info(self, client, packet)
    }

    fn send_character_select_verified(
        &self,
        client: ClientId,
        packet: &Rc<CharacterSelectVerifiedPacket>,
    ) {
        network::client_stub_send_character_select_verified(self, client, packet)
    }

    fn send_set_ship_archetype(&self, client: ClientId, archetype_id: ArchetypeId) {
        network::client_stub_send_set_ship_archetype(self, client, archetype_id)
    }

    fn send_set_hull_status(&self, client: ClientId, status: f32) {
        network::client_stub_send_set_hull_status(self, client, status)
    }

    fn send_set_collision_groups(&self, client: ClientId, groups: &[CollisionGroupState]) {
        network::client_stub_send_set_collision_groups(self, client, groups)
    }

    fn send_set_equipment(&self, client: ClientId, equipment: &Rc<EquipmentItemVector>) {
        network::client_stub_send_set_equipment(self, client, equipment)
    }

    fn send_add_item(&self, client: ClientId, combined: bool, item: &Rc<EquipmentItem>) {
        network::client_stub_send_add_item(self, client, combined, item)
    }

    fn send_remove_item(&self, client: ClientId, result: ItemRemoval, id: u16, count: u32) {
        network::client_stub_send_remove_item(self, client, result, id, count)
    }

    fn send_set_start_room(&self, client: ClientId, base: BaseId, room: RoomId) {
        network::client_stub_send_set_start_room(self, client, base, room)
    }

    fn send_destroy_character(&self, client: ClientId, room: RoomId, id: u32) {
        network::client_stub_send_destroy_character(self, client, room, id)
    }

    fn send_update_character(&self, client: ClientId, character: &Rc<CharacterProperties>) {
        network::client_stub_send_update_character(self, client, character)
    }

    fn send_complete_character_list(&self, client: ClientId, room: RoomId) {
        network::client_stub_send_complete_character_list(self, client, room)
    }

    fn send_script_behavior(&self, client: ClientId, behavior: &Rc<ScriptBehavior>) {
        network::client_stub_send_script_behavior(self, client, behavior)
    }

    fn send_destroy_script_behavior(&self, client: ClientId, room: RoomId, id: u32) {
        network::client_stub_send_destroy_script_behavior(self, client, room, id)
    }

    fn send_complete_script_behavior_list(&self, client: ClientId, room: RoomId) {
        network::client_stub_send_complete_script_behavior_list(self, client, room)
    }

    fn send_update_ambient_script(&self, client: ClientId, script: &Rc<AmbientScriptProperties>) {
        network::client_stub_send_update_ambient_script(self, client, script)
    }

    fn send_destroy_ambient_script(&self, client: ClientId, room: RoomId, id: u32) {
        network::client_stub_send_destroy_ambient_script(self, client, room, id)
    }

    fn send_complete_ambient_script_list(&self, client: ClientId, room: RoomId) {
        network::client_stub_send_complete_ambient_script_list(self, client, room)
    }

    fn send_destroy_mission_computer(&self, client: ClientId, base: BaseId, id: u32) {
        network::client_stub_send_destroy_mission_computer(self, client, base, id)
    }

    fn send_update_mission_computer(
        &self,
        client: ClientId,
        mission: &Rc<MissionVendorProperties>,
    ) {
        network::client_stub_send_update_mission_computer(self, client, mission)
    }

    fn send_complete_mission_computer_list(&self, client: ClientId, base: BaseId) {
        network::client_stub_send_complete_mission_computer_list(self, client, base)
    }

    fn send_mission_vendor_acceptance(
        &self,
        client: ClientId,
        acceptance: &Rc<MissionVendorAcceptance>,
    ) {
        network::client_stub_send_mission_vendor_acceptance(self, client, acceptance)
    }

    fn send_mission_vendor_why_empty(&self, client: ClientId, reason: MissionVendorEmptyReason) {
        network::client_stub_send_mission_vendor_why_empty(self, client, reason)
    }

    fn send_destroy_news_broadcast(&self, client: ClientId, base: BaseId, id: u32) {
        network::client_stub_send_destroy_news_broadcast(self, client, base, id)
    }

    fn send_update_news_broadcast(&self, client: ClientId, news: &Rc<NewsBroadcastProperties>) {
        network::client_stub_send_update_news_broadcast(self, client, news)
    }

    fn send_complete_news_broadcast_list(&self, client: ClientId, base: BaseId) {
        network::client_stub_send_complete_news_broadcast_list(self, client, base)
    }

    fn send_create_solar(&self, client: ClientId, creation: &Rc<SolarCreateInfo>) {
        network::client_stub_send_create_solar(self, client, creation)
    }

    fn send_create_ship(&self, client: ClientId, creation: &Rc<ShipCreateInfo>) {
        network::client_stub_send_create_ship(self, client, creation)
    }

    fn send_create_loot(&self, client: ClientId, packet: &Rc<CreateLootPacket>) {
        network::client_stub_send_create_loot(self, client, packet)
    }

    fn send_create_mine(&self, client: ClientId, packet: &Rc<CreateMinePacket>) {
        network::client_stub_send_create_mine(self, client, packet)
    }

    fn send_create_guided(&self, client: ClientId, packet: &Rc<CreateGuidedPacket>) {
        network::client_stub_send_create_guided(self, client, packet)
    }

    fn send_create_counter_measure(&self, client: ClientId, packet: &Rc<CreateMinePacket>) {
        network::client_stub_send_create_counter_measure(self, client, packet)
    }

    fn send_explode_asteroid_mine(&self, client: ClientId, packet: &Rc<ExplodeAsteroidMinePacket>) {
        network::client_stub_send_explode_asteroid_mine(self, client, packet)
    }

    fn send_server_time(&self, client: ClientId, time: f64) {
        network::client_stub_send_server_time(self, client, time)
    }
    fn send_clock_pong(&self, client: ClientId, sent: f64, time: f64) {
        network::client_stub_send_clock_pong(self, client, sent, time)
    }
    fn send_set_maneuvers(&self, client: ClientId, locked: bool, disabled: &[BehaviorType]) {
        network::client_stub_send_set_maneuvers(self, client, locked, disabled)
    }

    fn send_update_object(&self, client: ClientId, update: &Rc<SimpleObjectUpdateInfo>) {
        network::client_stub_send_update_object(self, client, update)
    }

    fn send_destroy_object(&self, client: ClientId, packet: &Rc<DestroyObjectPacket>) {
        network::client_stub_send_destroy_object(self, client, packet)
    }

    fn send_activate_object(&self, client: ClientId, packet: &Rc<ActivateObjectPacket>) {
        network::client_stub_send_activate_object(self, client, packet)
    }

    fn send_system_switch_out(&self, client: ClientId, packet: &Rc<SystemSwitchOutPacket>) {
        network::client_stub_send_system_switch_out(self, client, packet)
    }

    fn send_system_switch_in(&self, client: ClientId, packet: &Rc<SystemSwitchInPacket>) {
        network::client_stub_send_system_switch_in(self, client, packet)
    }

    fn send_land(&self, client: ClientId, packet: &Rc<LandPacket>) {
        network::client_stub_send_land(self, client, packet)
    }

    fn send_launch(&self, client: ClientId, packet: &Rc<LaunchPacket>) {
        network::client_stub_send_launch(self, client, packet)
    }

    fn send_request_create_ship_response(&self, client: ClientId, response: bool, ship: ObjectId) {
        network::client_stub_send_request_create_ship_response(self, client, response, ship)
    }

    fn send_request_space_script(&self, client: ClientId, packet: &Rc<RequestSpaceScriptPacket>) {
        network::client_stub_send_request_space_script(self, client, packet)
    }

    fn send_damage_object(&self, client: ClientId, object: ObjectId, damage: &Rc<DamageList>) {
        network::client_stub_send_damage_object(self, client, object, damage)
    }

    fn send_item_tractored(&self, client: ClientId, packet: &Rc<ItemTractoredPacket>) {
        network::client_stub_send_item_tractored(self, client, packet)
    }

    fn send_use_item(&self, client: ClientId, packet: &Rc<UseItemPacket>) {
        network::client_stub_send_use_item(self, client, packet)
    }

    fn send_set_reputation(&self, client: ClientId, packet: &Rc<SetReputationPacket>) {
        network::client_stub_send_set_reputation(self, client, packet)
    }

    fn send_comm(&self, client: ClientId, comm: &CommMessage, to_player_ship: bool) {
        network::client_stub_send_comm(self, client, comm, to_player_ship)
    }

    fn send_neural_net_message(&self, client: ClientId, message: u32) {
        network::client_stub_send_neural_net_message(self, client, message)
    }

    fn send_set_mission_message(&self, client: ClientId, packet: &Rc<SetMissionMessagePacket>) {
        network::client_stub_send_set_mission_message(self, client, packet)
    }

    fn send_set_mission_objectives(
        &self,
        client: ClientId,
        packet: &Rc<SetMissionObjectivesPacket>,
    ) {
        network::client_stub_send_set_mission_objectives(self, client, packet)
    }

    fn send_set_mission_objective_state(
        &self,
        client: ClientId,
        packet: &Rc<SetMissionObjectiveStatePacket>,
    ) {
        network::client_stub_send_set_mission_objective_state(self, client, packet)
    }

    fn send_mission_save_a(&self, client: ClientId, save_string_id: StringId) {
        network::client_stub_send_mission_save_a(self, client, save_string_id)
    }

    fn send_mark_object(&self, client: ClientId, object: ObjectId, marked: bool) {
        network::client_stub_send_mark_object(self, client, object, marked)
    }

    fn send_bought_items(&self, client: ClientId, items: &[u16]) {
        network::client_stub_send_bought_items(self, client, items)
    }
    fn send_set_cash(&self, client: ClientId, cash: u32) {
        network::client_stub_send_set_cash(self, client, cash)
    }

    fn send_load_hint(&self, client: ClientId, costume: Costume) {
        network::client_stub_send_load_hint(self, client, costume)
    }

    fn send_dock_response(
        &self,
        client: ClientId,
        ship: ObjectId,
        r#type: ShipRequest,
        response: DockHostResponse,
        port: i32,
    ) {
        network::client_stub_send_dock_response(self, client, ship, r#type, response, port)
    }

    fn send_formation_response(
        &self,
        client: ClientId,
        ship: ObjectId,
        response: FormationRequestResult,
    ) {
        network::client_stub_send_formation_response(self, client, ship, response)
    }

    fn send_remote_object_cargo_update(
        &self,
        client: ClientId,
        ship_id: ObjectId,
        cargo: &Rc<EquipmentItemVector>,
    ) {
        network::client_stub_send_remote_object_cargo_update(self, client, ship_id, cargo)
    }

    fn send_object_cargo_update(
        &self,
        client: ClientId,
        object: ObjectId,
        item: &Rc<EquipmentItem>,
    ) {
        network::client_stub_send_object_cargo_update(self, client, object, item)
    }

    fn send_burn_fuse(&self, client: ClientId, packet: &Rc<BurnFusePacket>) {
        network::client_stub_send_burn_fuse(self, client, packet)
    }

    fn send_set_camera(&self, client: ClientId, packet: &Rc<SetCameraPacket>) {
        network::client_stub_send_set_camera(self, client, packet)
    }

    fn send_revert_camera(&self, client: ClientId) {
        network::client_stub_send_revert_camera(self, client)
    }

    fn send_set_weapon_group(&self, client: ClientId, groups: String) {
        network::client_stub_send_set_weapon_group(self, client, groups)
    }

    fn send_set_visited_state(&self, client: ClientId, visits: &[VisitEntry]) {
        network::client_stub_send_set_visited_state(self, client, visits)
    }

    fn send_request_best_path(&self, client: ClientId, path: &Rc<BestPath>) {
        network::client_stub_send_request_best_path(self, client, path)
    }

    fn send_request_player_stats(&self, client: ClientId, stats: &Rc<PlayerStats>) {
        network::client_stub_send_request_player_stats(self, client, stats)
    }

    fn send_pop_up_dialog(
        &self,
        client: ClientId,
        title: &Rc<FormattedText>,
        text: &Rc<FormattedText>,
        buttons: DialogButtons,
    ) {
        network::client_stub_send_pop_up_dialog(self, client, title, text, buttons)
    }

    fn send_request_group_positions(&self, client: ClientId, positions: &[GroupPosition]) {
        network::client_stub_send_request_group_positions(self, client, positions)
    }

    fn send_set_mission_log(&self, client: ClientId, log: &Rc<MissionLogData>) {
        network::client_stub_send_set_mission_log(self, client, log)
    }

    fn send_set_interface_state(&self, client: ClientId, state: InterfaceState) {
        network::client_stub_send_set_interface_state(self, client, state)
    }

    fn send_request_rank_level(&self, client: ClientId, level: i32) {
        network::client_stub_send_request_rank_level(self, client, level)
    }

    fn send_set_directive(&self, client: ClientId, packet: &Rc<SetDirectivePacket>) {
        network::client_stub_send_set_directive(self, client, packet)
    }

    fn player_initiate_trade(&self, client: ClientId, target: ObjectId) {
        network::client_stub_player_initiate_trade(self, client, target)
    }

    fn player_terminate_trade(&self, client: ClientId, result: TradeResult) {
        network::client_stub_player_terminate_trade(self, client, result)
    }

    fn player_accept_trade(&self, client: ClientId, target: ObjectId, accept: bool) {
        network::client_stub_player_accept_trade(self, client, target, accept)
    }

    fn player_set_trade_money(&self, client: ClientId, target: ObjectId, money: u32) {
        network::client_stub_player_set_trade_money(self, client, target, money)
    }

    fn player_add_trade_equipment(
        &self,
        client: ClientId,
        target: ObjectId,
        item: &Rc<EquipmentItem>,
    ) {
        network::client_stub_player_add_trade_equipment(self, client, target, item)
    }

    fn player_remove_trade_equipment(
        &self,
        client: ClientId,
        target: ObjectId,
        item: &Rc<EquipmentItem>,
    ) {
        network::client_stub_player_remove_trade_equipment(self, client, target, item)
    }

    fn player_request_trade(&self, client: ClientId, target: ObjectId) {
        network::client_stub_player_request_trade(self, client, target)
    }

    fn player_stop_trade_request(&self, client: ClientId, target: ObjectId) {
        network::client_stub_player_stop_trade_request(self, client, target)
    }

    fn send_scan_notify(&self, client: ClientId, scanner: ObjectId, good: GoodId) {
        network::client_stub_send_scan_notify(self, client, scanner, good)
    }

    fn send_player_list(
        &self,
        client: ClientId,
        name: Option<&str>,
        player: ClientId,
        quiet: bool,
    ) {
        network::client_stub_send_player_list(self, client, name, player, quiet)
    }

    fn player_is_leaving_server(&self, client: ClientId, player: ClientId) {
        network::client_stub_player_is_leaving_server(self, client, player)
    }

    fn send_ship_group(&self, client: ClientId, ship_id: ObjectId, group_id: u32) {
        network::client_stub_send_ship_group(self, client, ship_id, group_id)
    }

    fn send_group_mission(&self, client: ClientId, mission: u32, set_by: ClientId) {
        network::client_stub_send_group_mission(self, client, mission, set_by)
    }

    fn send_message_of_the_day(&self, client: ClientId, motd: String) {
        network::client_stub_send_message_of_the_day(self, client, motd)
    }

    fn send_ship_affiliation(
        &self,
        client: ClientId,
        ship_id: ObjectId,
        affiliation: ReputationGroupId,
    ) {
        network::client_stub_send_ship_affiliation(self, client, ship_id, affiliation)
    }

    fn send_player_rank(&self, client: ClientId, player: ClientId, rank: u32) {
        network::client_stub_send_player_rank(self, client, player, rank)
    }

    fn send_player_group(&self, client: ClientId, player: ClientId, group_id: u32) {
        network::client_stub_send_player_group(self, client, player, group_id)
    }

    fn send_player_system(&self, client: ClientId, player: ClientId, system: SystemId) {
        network::client_stub_send_player_system(self, client, player, system)
    }

    fn send_formation_members(&self, client: ClientId, members: &mut Vec<ObjectId>) {
        network::client_stub_send_formation_members(self, client, members)
    }

    fn send_formation_update(&self, client: ClientId, ship: ObjectId, offset: &mut Vec3) {
        network::client_stub_send_formation_update(self, client, ship, offset)
    }

    fn send_set_music(&self, client: ClientId, music: ClientAudioMusicSet) {
        network::client_stub_send_set_music(self, client, music)
    }

    fn send_cancel_music(&self, client: ClientId) {
        network::client_stub_send_cancel_music(self, client)
    }

    fn send_play_sound_effect(&self, client: ClientId, sound: u32) {
        network::client_stub_send_play_sound_effect(self, client, sound)
    }
}
