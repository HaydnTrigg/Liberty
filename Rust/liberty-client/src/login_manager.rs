use crate::ClientConfig;
use crate::ClientMain;
use crate::ListServer;
use crate::Modal;
use crate::ModalDialog;
use crate::PerformanceOptions;
use crate::PerformanceOptionsEnumOptionType;
use crate::ServerInfo;
use crate::ServerLocation;
use crate::WaitResult;
use crate::common::DisplayManager;
use crate::common::FrameTiming;
use crate::interface::Intro;
use crate::interface::IntroReturnMode;
use crate::interface::KeyMap;
use crate::interface::ServerFilterBase;
use crate::interface::UserCommand;
use crate::interface::WindowManager;
use crate::network::LoginList;
use crate::remote_server::RemoteGameServer;
use crate::screens::GeneralDialogs;
use crate::screens::Player;
use liberty_files::text::AsciiLowerCaseComparer;
use liberty_game::common::BaseId;
use liberty_game::common::CharacterId;
use liberty_game::common::ClientId;
use liberty_game::common::NetworkQuality;
use liberty_game::common::NewCharacterOptions;
use liberty_game::common::NewCharacterOptionsFaction;
use liberty_game::common::ReputationVibe;
use liberty_game::common::SystemId;
use liberty_game::common::Timing;
use liberty_game::server::CharacterListPacket;
use liberty_game::server::CharacterSelectVerifiedPacket;
use liberty_game::server::CharacterSetCharacterInfo;
use liberty_game::server::FixedField;
use liberty_game::server::LoginRequest;
use liberty_game::server::LoginResponseCode;
use liberty_game::server::LoginResponsePacket;
use liberty_game::server::NewCharacterRequest;
use liberty_game::server::Saves;
use liberty_game::server::SessionSettings;
use liberty_network::AddressFamily;
use liberty_network::ConnectResult;
use liberty_network::Guid;
use liberty_network::HostAnswer;
use liberty_network::ListServerClient;
use liberty_network::ListServerRequest;
use liberty_network::ListedServer;
use liberty_network::NetworkAddress;
use liberty_network::NetworkApplication;
use liberty_network::ServerFinder;
use liberty_network::ServerQuery;
use liberty_platform::ListSort;
use liberty_platform::Log;
use liberty_platform::clock;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::cmp::Ordering;
use std::net::IpAddr;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static LOGIN_MANAGER_USE_INTERNET: Cell<bool> = const { Cell::new(true) };
    static LOGIN_MANAGER_LIST_SERVER_ADDRESS: RefCell<String> = RefCell::new("".to_string());
    static LOGIN_MANAGER_ENUMERATE_LAN: Cell<bool> = const { Cell::new(true) };
    static LOGIN_MANAGER_CONNECT_ERROR: Cell<ConnectResult> = Cell::new(Default::default());
    static LOGIN_MANAGER_INSTANCE: RefCell<Option<Rc<LoginManager>>> = const { RefCell::new(None) };
    static LOGIN_MANAGER_LAST_LIST_CHANGE_TIME: Cell<i64> = Cell::new(Default::default());
}

pub struct LoginManager {
    pub this: Weak<Self>,
    pub server: Rc<ServerInfo>,
    pub server_password: RefCell<String>,
    pub servers: RefCell<Vec<Rc<ServerInfo>>>,
    pub address_servers: RefCell<Vec<Rc<ServerInfo>>>,
    pub enumerations: RefCell<Vec<Rc<ServerInfo>>>,
    pub enumeration_queue: RefCell<Vec<Rc<ServerInfo>>>,
    pub client_id_received: Cell<bool>,
    pub account_name: RefCell<String>,
    pub new_player: Cell<bool>,
    pub login_answered: Cell<bool>,
    pub login_response: Cell<LoginResponseCode>,
    pub characters: RefCell<Vec<Rc<CharacterSetCharacterInfo>>>,
    pub failed_saves: Cell<u32>,
    pub characters_answered: Cell<bool>,
    pub new_character_factions: RefCell<Vec<Rc<NewCharacterOptionsFaction>>>,
    pub character_name: RefCell<String>,
    pub character_answered: Cell<bool>,
    pub character_accepted: Cell<bool>,
    pub lists_changed: Cell<bool>,
    pub logins: Rc<LoginList>,
    pub pending_enumeration_count: Cell<u32>,
    finder: RefCell<ServerFinder>,
    listing: RefCell<Option<ListServerRequest<Vec<ListedServer>>>>,
    queries: RefCell<Vec<(Rc<ServerInfo>, ListServerRequest<HostAnswer>)>>,
}

impl LoginManager {
    fn network_quality() -> NetworkQuality {
        #[cfg(feature = "testing")]
        if let Some(quality) = crate::test::TestDriver::variable("LIBERTY_TEST_NETWORK_QUALITY")
            .and_then(|name| NetworkQuality::parse(&name))
        {
            return quality;
        }
        PerformanceOptions::network_quality()
    }
    pub const ANSWER_NOTICE_TIME: f32 = 5.0;
    pub const ANSWER_TIMEOUT: f32 = 60.0;
    pub fn use_internet() -> bool {
        LOGIN_MANAGER_USE_INTERNET.with(Cell::get)
    }
    pub fn set_use_internet(value: bool) {
        LOGIN_MANAGER_USE_INTERNET.with(|cell| cell.set(value));
    }
    pub fn with_list_server_address<R>(f: impl FnOnce(&RefCell<String>) -> R) -> R {
        LOGIN_MANAGER_LIST_SERVER_ADDRESS.with(f)
    }
    pub fn enumerate_lan() -> bool {
        LOGIN_MANAGER_ENUMERATE_LAN.with(Cell::get)
    }
    pub fn set_enumerate_lan(value: bool) {
        LOGIN_MANAGER_ENUMERATE_LAN.with(|cell| cell.set(value));
    }
    pub fn connect_error() -> ConnectResult {
        LOGIN_MANAGER_CONNECT_ERROR.with(Cell::get)
    }
    pub fn set_connect_error(value: ConnectResult) {
        LOGIN_MANAGER_CONNECT_ERROR.with(|cell| cell.set(value));
    }
    pub const MAX_ENUMERATION_TRIES: u32 = 5;
    pub const MAX_ENUMERATIONS: u32 = 5;
    pub fn last_list_change_time() -> i64 {
        LOGIN_MANAGER_LAST_LIST_CHANGE_TIME.with(Cell::get)
    }
    pub fn set_last_list_change_time(value: i64) {
        LOGIN_MANAGER_LAST_LIST_CHANGE_TIME.with(|cell| cell.set(value));
    }
    pub fn new() -> Rc<Self> {
        let manager = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            server: ServerInfo::new(),
            server_password: RefCell::new(String::new()),
            servers: RefCell::new(Vec::new()),
            address_servers: RefCell::new(Vec::new()),
            enumerations: RefCell::new(Vec::new()),
            enumeration_queue: RefCell::new(Vec::new()),
            client_id_received: Cell::new(false),
            account_name: RefCell::new("SinglePlayer".to_string()),
            new_player: Cell::new(false),
            login_answered: Cell::new(false),
            login_response: Cell::new(LoginResponseCode::None),
            characters: RefCell::new(Vec::new()),
            failed_saves: Cell::new(0),
            characters_answered: Cell::new(false),
            new_character_factions: RefCell::new(Vec::new()),
            character_name: RefCell::new(String::new()),
            character_answered: Cell::new(false),
            character_accepted: Cell::new(false),
            lists_changed: Cell::new(false),
            logins: LoginList::new(),
            pending_enumeration_count: Cell::new(0),
            finder: RefCell::new(ServerFinder::new(NetworkApplication::APPLICATION_ID)),
            listing: RefCell::new(None),
            queries: RefCell::new(Vec::new()),
        });
        manager.logins.load();
        manager
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_character_count(&self) -> i32 {
        self.characters.borrow().len() as i32
    }
    pub fn character_refused(&self) -> bool {
        self.character_answered.get() && !self.character_accepted.get()
    }
    pub fn get_server(&self) -> Rc<ServerInfo> {
        ServerInfo::duplicate(&self.server)
    }
    pub fn reset(&self) {
        self.reset_server_lists();
        self.login_answered.set(false);
        self.characters_answered.set(false);
        self.character_answered.set(false);
        self.character_accepted.set(false);
    }
    pub fn save_login(&self) {
        self.logins.current.set(self.server.id.get());
        self.logins.set_account(self.account_name.borrow().clone());
        self.logins.set_time(Self::unix_time_seconds() as i32);
        self.logins.save();
    }
    pub fn has_login(&self, server: Option<&Rc<ServerInfo>>) -> bool {
        self.logins.has(
            server
                .expect("Value cannot be null. (Parameter 'server')")
                .id
                .get(),
        )
    }
    pub fn get_login_time(&self, server: Option<&Rc<ServerInfo>>) -> i32 {
        self.logins.get_time(
            server
                .expect("Value cannot be null. (Parameter 'server')")
                .id
                .get(),
        )
    }
    pub async fn join_server(&self, logout_first: bool) -> WaitResult {
        if logout_first && self.client_id_received.get() {
            self.logout();
        }
        self.client_id_received.set(false);

        let address = if ListServer::location() == ServerLocation::Local {
            Log::notice("Starting single player game.");
            self.set_local_server();
            "localpass".to_string()
        } else {
            Log::notice(&format!(
                "MP Connect: Server {}, IP {}",
                self.server.name.borrow(),
                self.server.address.borrow()
            ));
            let separator = char::from(RemoteGameServer::HOST_SEPARATOR as u8).to_string();
            let ports: Vec<String> = self
                .server
                .session_ports()
                .iter()
                .map(|port| port.to_string())
                .collect();
            format!(
                "{}{}:{}",
                RemoteGameServer::ADDRESS_PREFIX,
                self.server.session_hosts().join(&separator),
                ports.join(",")
            )
        };

        let password = self.server_password.borrow().clone();
        ClientMain::server().connect(
            &address,
            if password.is_empty() {
                None
            } else {
                Some(&password)
            },
        );
        Self::wait_for_answer(
            &|| self.client_id_received.get(),
            Self::ANSWER_NOTICE_TIME,
            Self::ANSWER_TIMEOUT,
        )
        .await
    }
    pub fn on_connected(&self, client: ClientId) {
        Player::set_client_id(client);
        self.client_id_received.set(true);
    }
    pub fn set_server(&self, server: Option<&Rc<ServerInfo>>) -> bool {
        if !Self::is_server_valid(server) {
            return false;
        }
        if let Some(server) = server {
            self.server.copy_from(server);
        }
        true
    }
    pub fn set_local_server(&self) {
        if self.client_id_received.get() {
            return;
        }

        *self.server.address.borrow_mut() = "localpass".to_string();
        *self.server.fallback_address.borrow_mut() = String::new();
        self.server.web_socket_port.set(0);
        self.server.web_socket_secure.set(false);
        self.server.valid.set(true);
        self.server.ping.set(0);
        self.server.players.set(0);
        self.server.max_players.set(1);
        self.server.version.set(ClientMain::client_version());
        *self.server.name.borrow_mut() = String::new();
        *self.server.description.borrow_mut() = String::new();
        self.reset_server_lists();
    }
    pub fn logout(&self) {
        if Player::client_id() != ClientId::none() {
            ClientMain::server().disconnect(Player::client_id());
            ClientMain::set_server_connection_lost(false);
            ClientMain::set_server_connected(false);
            self.client_id_received.set(false);
            self.login_answered.set(false);
            self.characters_answered.set(false);
            self.characters.borrow_mut().clear();
            self.character_answered.set(false);
            self.character_accepted.set(false);
        }
    }
    pub async fn login(&self) -> WaitResult {
        if !self.client_id_received.get() {
            return WaitResult::None;
        }

        let request = LoginRequest::new();
        self.login_answered.set(false);
        request.new_account.set(self.new_player.get());
        request.network_quality.set(Self::network_quality());
        *request.account.borrow_mut() = FixedField::text(
            &self.account_name.borrow(),
            LoginRequest::MAX_ACCOUNT_LENGTH,
        );
        ClientMain::server().login(&request, Player::client_id());

        let result = Self::wait_for_answer(
            &|| self.login_answered.get(),
            Self::ANSWER_NOTICE_TIME,
            Self::ANSWER_TIMEOUT,
        )
        .await;
        if result != WaitResult::Received {
            return result;
        }
        if self.login_response.get() != LoginResponseCode::Accepted {
            return WaitResult::None;
        }

        if ListServer::location() == ServerLocation::Remote && !Self::is_test_running() {
            self.save_login();
        }
        if SessionSettings::current().difficulty && ClientMain::has_server() {
            if ClientMain::zero_difficulty_scale() {
                ClientMain::server().request_difficulty_scale(0.0, Player::client_id());
            } else {
                ClientMain::server().request_difficulty_scale(
                    PerformanceOptions::get_enum_option(
                        PerformanceOptionsEnumOptionType::DifficultyScale,
                    ),
                    Player::client_id(),
                );
            }
        }
        result
    }
    pub fn on_login_response(&self, response: &Rc<LoginResponsePacket>) {
        self.login_response.set(response.result.get());
        SessionSettings::set_current(response.session.get());
        self.login_answered.set(true);
    }
    pub async fn request_characters(&self) -> WaitResult {
        if !ClientMain::has_server() {
            return WaitResult::None;
        }

        self.characters_answered.set(false);
        self.characters.borrow_mut().clear();
        ClientMain::server().request_character_info(Player::client_id(), false);
        Self::wait_for_answer(
            &|| self.characters_answered.get(),
            Self::ANSWER_NOTICE_TIME,
            Self::ANSWER_TIMEOUT,
        )
        .await
    }
    pub async fn create_new_character(&self, request: &Rc<NewCharacterRequest>) -> WaitResult {
        if !ClientMain::has_server() {
            return WaitResult::None;
        }

        self.characters_answered.set(false);
        self.characters.borrow_mut().clear();
        ClientMain::server().create_new_character(request, Player::client_id());

        let mut result = Self::wait_for_answer(
            &|| self.characters_answered.get(),
            Self::ANSWER_NOTICE_TIME,
            Self::ANSWER_TIMEOUT,
        )
        .await;
        if self.characters_answered.get() && self.characters.borrow().is_empty() {
            result = self.request_characters().await;
            if result == WaitResult::Received {
                result = WaitResult::NameTaken;
            }
        }
        result
    }
    pub async fn destroy_character(&self, id: &CharacterId) -> WaitResult {
        if !ClientMain::has_server() {
            return WaitResult::None;
        }

        self.characters_answered.set(false);
        self.characters.borrow_mut().clear();
        ClientMain::server().destroy_character(id.clone(), Player::client_id());
        Self::wait_for_answer(
            &|| self.characters_answered.get(),
            Self::ANSWER_NOTICE_TIME,
            Self::ANSWER_TIMEOUT,
        )
        .await
    }
    pub fn on_character_info(&self, character_list: &Rc<CharacterListPacket>) {
        self.characters_answered.set(true);

        for listed in character_list.characters.borrow().iter() {
            let character = CharacterSetCharacterInfo::new();
            character.copy_from(listed);
            self.characters.borrow_mut().push(character);
        }

        self.failed_saves.set(character_list.failed_saves.get());
    }
    pub fn require_character(&self, index: i32) -> Rc<CharacterSetCharacterInfo> {
        self.get_character(index)
            .expect("The list has no character at the index.")
    }
    pub fn get_character(&self, index: i32) -> Option<Rc<CharacterSetCharacterInfo>> {
        if index >= 0 {
            self.characters.borrow().get(index as usize).cloned()
        } else {
            None
        }
    }
    pub fn find_character(&self, id: &CharacterId) -> Option<Rc<CharacterSetCharacterInfo>> {
        self.characters
            .borrow()
            .iter()
            .find(|character| *character.id.borrow() == *id)
            .cloned()
    }
    pub fn require_character_id(&self, id: &CharacterId) -> Rc<CharacterSetCharacterInfo> {
        self.find_character(id)
            .expect("The list has no character with the id.")
    }
    pub fn find_character_name(&self, name: Option<&str>) -> Option<Rc<CharacterSetCharacterInfo>> {
        self.characters
            .borrow()
            .iter()
            .find(|character| Some(character.name.borrow().as_str()) == name)
            .cloned()
    }
    pub fn get_new_game_character(&self, story: bool) -> Option<Rc<CharacterSetCharacterInfo>> {
        self.characters
            .borrow()
            .iter()
            .find(|character| character.is_restart.get() && character.story.get() == story)
            .cloned()
    }
    pub fn get_autosave_character(&self) -> Option<Rc<CharacterSetCharacterInfo>> {
        self.characters
            .borrow()
            .iter()
            .find(|character| character.is_auto_save.get())
            .cloned()
    }
    pub fn load_new_characters(&self) {
        let database = NewCharacterOptions::with_the_database(|cell| cell.borrow().clone());
        *self.new_character_factions.borrow_mut() = database.factions();
    }
    pub async fn select_named_character(&self) -> bool {
        let mut found: Option<Rc<CharacterSetCharacterInfo>> = None;
        let wanted = self.character_name.borrow().clone();
        let characters = self.characters.borrow().clone();
        for character in &characters {
            let same_name = AsciiLowerCaseComparer::equals(&character.name.borrow(), &wanted);
            if SessionSettings::current().saves == Saves::Accounts {
                if same_name {
                    found = Some(character.clone());
                    break;
                }
            } else if eq_ignore_case(&wanted, "AutoSave") {
                if character.is_auto_save.get() {
                    found = Some(character.clone());
                    break;
                }
            } else if same_name
                && found
                    .as_ref()
                    .is_none_or(|found| found.is_auto_save.get() && !character.is_auto_save.get())
            {
                found = Some(character.clone());
            }
        }

        if found.is_some() {
            return self.select_character_character(found.as_ref()).await;
        }
        false
    }
    pub async fn select_character(&self, id: &CharacterId) -> bool {
        self.select_character_character(self.find_character(id).as_ref())
            .await
    }
    pub async fn select_character_character(
        &self,
        character: Option<&Rc<CharacterSetCharacterInfo>>,
    ) -> bool {
        let Some(character) = character else {
            return false;
        };
        let Some(character) = self.join_session_of(character).await else {
            return false;
        };

        self.character_answered.set(false);
        self.character_accepted.set(false);
        Player::set_rank_level(u32::MAX);
        let id = character.id.borrow().clone();
        ClientMain::server().character_select(id, Player::client_id());
        Self::wait_for_answer(
            &|| self.character_answered.get(),
            Self::ANSWER_NOTICE_TIME,
            Self::ANSWER_TIMEOUT,
        )
        .await;
        if !self.character_accepted.get() {
            return false;
        }

        Player::set_voice(character.voice.get());
        Player::set_hull_status(character.hull_status.get());
        Player::set_ship_archetype_archetype_id(character.ship_archetype.get());
        let groups = character.collision_groups.borrow().clone();
        Player::set_collision_groups_list(&groups);
        Player::set_equipment_equipment_item_list(&character.equipment);
        Player::set_cash_i32_bool(character.money.get() as i32, true);
        let comm_costume = character.comm_costume.borrow().clone();
        Player::set_comm_costume(comm_costume);
        if character.base_2.get().is_valid() {
            Player::set_system_system_id(SystemId::none());
            Player::set_base(character.base_2.get());
        } else {
            Player::set_base(BaseId::none());
            Player::set_system_system_id(character.system.get());
        }
        Player::set_location(character.room.get());
        let name = Self::limit_name(&character.name.borrow());
        Player::with_name(|cell| *cell.borrow_mut() = name);
        true
    }
    async fn join_session_of(
        &self,
        character: &Rc<CharacterSetCharacterInfo>,
    ) -> Option<Rc<CharacterSetCharacterInfo>> {
        let story = character.story.get();
        if ListServer::location() == ServerLocation::Remote
            || story == SessionSettings::current().story
        {
            return Some(character.clone());
        }
        ListServer::set_local_session(SessionSettings::single_player(story));
        let id = character.id.borrow().clone();
        let ini_file = ClientConfig::current().ini_file.borrow().clone();
        if ListServer::join_and_login(&ini_file).await
            && self.request_characters().await != WaitResult::None
        {
            return self.find_character(&id);
        }
        None
    }
    pub fn on_character_select_verified(&self, answer: &Rc<CharacterSelectVerifiedPacket>) {
        self.character_answered.set(true);
        if !answer.accepted.get() {
            return;
        }
        self.character_accepted.set(true);
        Player::set_reputation(answer.vibe.get() as i32);
        ReputationVibe::set_client_id(answer.vibe.get() as i32, Player::client_id());
    }
    pub fn set_character_name(&self, name: &str) {
        *self.character_name.borrow_mut() = Self::limit_name(name);
    }
    pub fn reset_server_lists(&self) {
        self.finder.borrow().cancel();
        self.servers.borrow_mut().clear();
        self.enumerations.borrow_mut().clear();
        self.enumeration_queue.borrow_mut().clear();
        self.pending_enumeration_count.set(0);
        *self.listing.borrow_mut() = None;
        self.queries.borrow_mut().clear();
    }
    pub fn refresh_server_lists(&self) {
        self.reset_server_lists();
        for server in self.address_servers.borrow().iter() {
            if server.web_socket_port.get() != 0 {
                self.query(server);
            } else {
                server.enumerating.set(false);
                self.enumerations
                    .borrow_mut()
                    .push(ServerInfo::duplicate(server));
            }
        }

        let address = Self::with_list_server_address(|cell| cell.borrow().clone());
        let client = if Self::use_internet() {
            ListServerClient::create(&address, AddressFamily::Unspecified)
        } else {
            None
        };
        *self.listing.borrow_mut() = client.map(|client| client.fetch());
    }
    fn mark_ping(&self, server: &Rc<ServerInfo>, ping: u32) {
        let known = if server.key.borrow().is_empty() {
            None
        } else {
            self.find_server_key(&server.key.borrow(), server.id.get())
        };
        if let Some(known) = known {
            known.ping.set(ping);
            self.lists_changed.set(true);
        }
    }
    fn tick_count() -> i64 {
        (clock::timestamp() * 1000.0) as i64
    }
    #[cfg(not(target_arch = "wasm32"))]
    fn unix_time_seconds() -> i64 {
        std::time::SystemTime::now()
            .duration_since(std::time::UNIX_EPOCH)
            .map_or(0, |elapsed| elapsed.as_secs() as i64)
    }
    #[cfg(target_arch = "wasm32")]
    fn unix_time_seconds() -> i64 {
        (js_sys::Date::now() / 1000.0) as i64
    }
    #[cfg(feature = "testing")]
    fn is_test_running() -> bool {
        crate::test::TestDriver::is_running()
    }
    #[cfg(not(feature = "testing"))]
    fn is_test_running() -> bool {
        false
    }
    fn limit_name(name: &str) -> String {
        let units: Vec<u16> = name.encode_utf16().collect();
        String::from_utf16_lossy(
            &units[..units
                .len()
                .min(NewCharacterRequest::MAX_NAME_LENGTH as usize)],
        )
    }
    fn is_host_address(address: &str) -> bool {
        if cfg!(target_arch = "wasm32") {
            !address.is_empty()
        } else {
            ServerInfo::parse_address(address).is_some()
        }
    }
    fn add_listed_servers(&self) {
        if !self
            .listing
            .borrow()
            .as_ref()
            .is_some_and(ListServerRequest::is_completed)
        {
            return;
        }
        let request = self.listing.borrow_mut().take();
        let listing = request
            .and_then(|request| request.take())
            .and_then(Result::ok)
            .unwrap_or_default();
        for listed in listing {
            let server = ServerInfo::listed(listed);
            let is_address = ServerInfo::parse_address(&server.address.borrow()).is_some();
            if !is_address
                || server.id.get() == ServerInfo::INVALID_ID
                || self
                    .find_server_key(&server.key.borrow(), server.id.get())
                    .is_some()
            {
                continue;
            }
            self.add_server(&server);
            if server.web_socket_port.get() != 0 {
                self.query(&server);
                continue;
            }
            let enumerated = self
                .enumerations
                .borrow()
                .iter()
                .any(|enumeration| Self::same_server(enumeration, &server));
            if cfg!(not(target_arch = "wasm32")) && !enumerated {
                self.enumerations
                    .borrow_mut()
                    .push(ServerInfo::duplicate(&server));
            }
        }
    }
    fn query(&self, server: &Rc<ServerInfo>) {
        let request = ServerQuery::start(
            &server.hosts(),
            server.web_socket_port.get() as u16,
            server.web_socket_secure.get(),
        );
        self.queries
            .borrow_mut()
            .push((ServerInfo::duplicate(server), request));
    }
    fn add_answered_queries(&self) {
        let answered: Vec<_> = self
            .queries
            .borrow_mut()
            .extract_if(.., |(_, request)| request.is_completed())
            .collect();
        for (server, request) in answered {
            match request.take() {
                Some(Ok(answer)) => self.add_host(answer),
                _ => self.mark_ping(&server, ServerInfo::PING_NO_ANSWER),
            }
        }
    }
    pub fn find_server(&self, id: u32) -> Option<Rc<ServerInfo>> {
        self.servers
            .borrow()
            .iter()
            .find(|server| server.id.get() == id)
            .cloned()
    }
    pub fn find_server_key(&self, key: &str, id: u32) -> Option<Rc<ServerInfo>> {
        self.servers
            .borrow()
            .iter()
            .find(|server| *server.key.borrow() == key && server.id.get() == id)
            .cloned()
    }
    pub fn set_application_guid(&self, guid: Guid) {
        if guid != self.finder.borrow().application() {
            self.finder.borrow().dispose();
            *self.finder.borrow_mut() = ServerFinder::new(guid);
        }
    }
    pub fn cleanup(&self) {
        *self.listing.borrow_mut() = None;
        self.finder.borrow().dispose();
    }
    fn add_server(&self, server: &Rc<ServerInfo>) {
        if !Self::is_server_valid(Some(server)) {
            return;
        }
        if self
            .find_server_key(&server.key.borrow(), server.id.get())
            .is_some()
        {
            return;
        }
        self.servers
            .borrow_mut()
            .push(ServerInfo::duplicate(server));
        self.lists_changed.set(true);
    }
    fn drop_queued_enumeration(&self, server: &Rc<ServerInfo>) {
        let index = self
            .enumeration_queue
            .borrow()
            .iter()
            .position(|queued| Self::same_server(queued, server));
        if let Some(index) = index {
            self.enumeration_queue.borrow_mut().remove(index);
        }
    }
    fn end_enumeration(&self, server: &Rc<ServerInfo>) {
        let index = self.enumerations.borrow().iter().position(|enumeration| {
            enumeration.enumerating.get() && Self::same_server(enumeration, server)
        });
        if let Some(index) = index {
            self.enumerations.borrow_mut().remove(index);
            self.pending_enumeration_count
                .set(self.pending_enumeration_count.get().wrapping_sub(1));
        }
    }
    fn update_enumerations(&self) {
        let finder = self.finder.borrow();
        if Self::enumerate_lan() && !finder.is_enumerating_lan() {
            finder.enumerate_lan();
        }

        let now = Self::tick_count();

        self.servers.borrow_mut().retain(|server| {
            let elapsed = now - server.enumeration_time.get();
            if !server.lan.get() || elapsed <= 5000 {
                return true;
            }
            server.ping.set(ServerInfo::PING_NO_ANSWER);
            self.lists_changed.set(true);
            elapsed <= 30000
        });

        self.enumerations.borrow_mut().retain(|enumeration| {
            if !enumeration.enumerating.get() || now - enumeration.enumeration_time.get() < 1000 {
                return true;
            }

            if enumeration.enumerations_sent.get() < Self::MAX_ENUMERATION_TRIES {
                enumeration.enumerating.set(false);
                self.enumeration_queue
                    .borrow_mut()
                    .push(ServerInfo::duplicate(enumeration));
            } else {
                self.mark_ping(enumeration, ServerInfo::PING_NO_ANSWER);
            }
            self.pending_enumeration_count
                .set(self.pending_enumeration_count.get().wrapping_sub(1));
            false
        });

        if self.pending_enumeration_count.get() >= Self::MAX_ENUMERATIONS {
            return;
        }

        if self.enumerations.borrow().is_empty() && !self.enumeration_queue.borrow().is_empty() {
            let queue = std::mem::take(&mut *self.enumeration_queue.borrow_mut());
            for queued in queue {
                queued.enumerating.set(false);
                self.enumerations
                    .borrow_mut()
                    .push(ServerInfo::duplicate(&queued));
                self.mark_ping(&queued, ServerInfo::PING_NOT_ASKED);
            }
        }

        for enumeration in self.enumerations.borrow().iter() {
            if enumeration.enumerating.get() {
                continue;
            }

            let mut enumerated = false;
            for host in enumeration.session_hosts() {
                for port in enumeration.enumeration_ports() {
                    if finder.enumerate_host(&host, port as u16, 2) {
                        enumerated = true;
                    }
                }
            }
            if enumerated {
                self.pending_enumeration_count
                    .set(self.pending_enumeration_count.get() + 1);
                enumeration.enumerating.set(true);
            }
            enumeration.enumeration_time.set(Self::tick_count());
            enumeration
                .enumerations_sent
                .set(enumeration.enumerations_sent.get() + 1);
            if self.pending_enumeration_count.get() >= Self::MAX_ENUMERATIONS {
                return;
            }
        }
    }
    pub fn add_server_address(&self, address: Option<&str>) {
        let Some(address) = address else {
            return;
        };

        let mut host = String::new();
        let mut port = 0;
        if NetworkAddress::try_split(address, &mut host, &mut port) && port != 0 {
            let server = ServerInfo::new();
            server.set_address(host);
            server.ports.borrow_mut().push(port as u32);
            if cfg!(target_arch = "wasm32") {
                server.web_socket_port.set(port as u32);
            }
            self.address_servers.borrow_mut().push(server);
        }
    }
    pub fn update_server_lists(&self) -> bool {
        let mut answers = Vec::new();
        self.finder
            .borrow()
            .poll(&mut |answer| answers.push(answer));
        for answer in answers {
            self.add_host(answer);
        }
        self.add_listed_servers();
        self.add_answered_queries();
        self.update_enumerations();

        if self.lists_changed.get() && Self::tick_count() - Self::last_list_change_time() >= 1000 {
            self.lists_changed.set(false);
            Self::set_last_list_change_time(Self::tick_count());
            return true;
        }
        false
    }
    pub fn get_server_list(
        &self,
        list: &mut Vec<Rc<ServerInfo>>,
        compare: &mut dyn FnMut(&Rc<ServerInfo>, &Rc<ServerInfo>) -> bool,
        filter: &Rc<dyn ServerFilterBase>,
    ) {
        list.clear();
        let servers = self.servers.borrow().clone();
        for server in servers {
            if filter.matches(&server) {
                list.push(server);
            }
        }

        ListSort::sort_as_visual_cpp(list, |first, second| compare(first, second));
    }
    fn add_host(&self, host: HostAnswer) {
        let server = ServerInfo::listed(host.server);
        server.ping.set(host.round_trip);
        server.enumeration_time.set(Self::tick_count());
        server.lan.set(host.is_lan);
        server.set_address(host.address.clone());
        if !Self::is_host_address(&host.address) || server.id.get() == ServerInfo::INVALID_ID {
            return;
        }

        self.end_enumeration(&server);
        self.drop_queued_enumeration(&server);

        let known = self.find_server_key(&server.key.borrow(), server.id.get());
        let Some(known) = known else {
            self.add_server(&server);
            return;
        };

        known.allow_pvp.set(server.allow_pvp.get());
        known.allow_new_players.set(server.allow_new_players.get());
        known.experimental.set(server.experimental.get());
        known.requires_password.set(server.requires_password.get());
        *known.description.borrow_mut() = server.description.borrow().clone();
        *known.name.borrow_mut() = server.name.borrow().clone();
        known.players.set(server.players.get());
        known.max_players.set(server.max_players.get());
        known.ping.set(server.ping.get().min(known.ping.get()));
        known.enumeration_time.set(server.enumeration_time.get());
        known.version.set(server.version.get());
        known.lan.set(server.lan.get());
        known.set_address(host.address.clone());
        self.lists_changed.set(true);
        known.enumerating.set(false);
    }
    pub fn instance() -> Rc<LoginManager> {
        LOGIN_MANAGER_INSTANCE
            .with(|cell| cell.borrow().clone())
            .expect("There is no login manager.")
    }
    pub fn set_instance(value: Rc<LoginManager>) {
        LOGIN_MANAGER_INSTANCE.with(|cell| *cell.borrow_mut() = Some(value));
    }
    pub async fn wait_for_answer(
        answered: &dyn Fn() -> bool,
        notice_time: f32,
        timeout: f32,
    ) -> WaitResult {
        let mut result = WaitResult::Received;
        Self::set_connect_error(ConnectResult::Ok);
        let start = Timing::read();

        let blocking = if ListServer::location() == ServerLocation::Local {
            None
        } else {
            Some(ModalDialog::open(
                GeneralDialogs::open_blocking,
                GeneralDialogs::close_blocking,
            ))
        };
        while !answered()
            && !ClientMain::server_connection_lost()
            && Self::connect_error() == ConnectResult::Ok
            && ClientMain::has_server()
        {
            ClientMain::server().update();
            if Timing::read() - start
                > (if ListServer::location() == ServerLocation::Local {
                    timeout
                } else {
                    notice_time
                }) as f64
            {
                break;
            }
            if ListServer::location() == ServerLocation::Remote && !answered() {
                Modal::next_frame().await;
            }
        }
        drop(blocking);

        if ListServer::location() == ServerLocation::Remote
            && !answered()
            && !ClientMain::server_connection_lost()
            && Self::connect_error() == ConnectResult::Ok
        {
            let operation = ModalDialog::open(
                || GeneralDialogs::open_network_operation(GeneralDialogs::IDS_NETWORK_OPERATION),
                GeneralDialogs::close_network_operation,
            );
            while !answered()
                && !ClientMain::server_connection_lost()
                && Self::connect_error() == ConnectResult::Ok
            {
                if !GeneralDialogs::is_network_operation_open() || !ClientMain::pump_messages() {
                    result = WaitResult::Cancelled;
                    break;
                }
                if !ClientMain::has_server() {
                    result = WaitResult::None;
                    break;
                }
                ClientMain::server().update();
                if Timing::read() - start > timeout as f64 {
                    result = WaitResult::None;
                    break;
                }
                WindowManager::update(FrameTiming::get_delta());
                if DisplayManager::begin_scene() {
                    WindowManager::draw();
                    DisplayManager::end_scene();
                    DisplayManager::swap_buffers();
                }
                Modal::next_frame().await;
            }
            drop(operation);
        }

        if ClientMain::server_connection_lost() {
            result = WaitResult::None;
        }
        let connect_error = Self::connect_error();
        if connect_error != ConnectResult::Ok {
            result = match connect_error {
                ConnectResult::InvalidPassword => WaitResult::InvalidPassword,
                ConnectResult::SessionFull => WaitResult::SessionFull,
                _ => WaitResult::ConnectFailed,
            };
        } else if result == WaitResult::Cancelled
            && ListServer::location() == ServerLocation::Remote
            && !Intro::in_server_select()
        {
            ListServer::disconnect();
            Intro::set_return_mode(IntroReturnMode::ServerList);
            KeyMap::send_event(UserCommand::ExitGame, false);
        }
        result
    }
    pub fn is_server_valid(server: Option<&Rc<ServerInfo>>) -> bool {
        server
            .expect("Value cannot be null. (Parameter 'server')")
            .valid
            .get()
    }
    pub fn same_server(first: &Rc<ServerInfo>, second: &Rc<ServerInfo>) -> bool {
        (first.guid.get() != Guid::nil() && first.guid.get() == second.guid.get())
            || (!first.key.borrow().is_empty()
                && *first.key.borrow() == *second.key.borrow()
                && first.id.get() == second.id.get())
            || (first.port.get() != 0
                && *first.address.borrow() == *second.address.borrow()
                && first.port.get() == second.port.get())
    }
    pub fn compare_addresses(first: &str, second: &str) -> i32 {
        let order = match (
            ServerInfo::parse_address(first),
            ServerInfo::parse_address(second),
        ) {
            (Some(IpAddr::V4(first)), Some(IpAddr::V4(second))) => {
                first.octets().cmp(&second.octets())
            }
            (Some(IpAddr::V6(first)), Some(IpAddr::V6(second))) => {
                first.octets().cmp(&second.octets())
            }
            (Some(first), Some(second)) => first.is_ipv6().cmp(&second.is_ipv6()),
            (Some(_), None) => Ordering::Less,
            (None, Some(_)) => Ordering::Greater,
            (None, None) => first.cmp(second),
        };
        order as i32
    }
    pub fn create() {
        Self::set_instance(LoginManager::new());
    }
    pub fn destroy() {
        Self::instance().cleanup();
    }
}
