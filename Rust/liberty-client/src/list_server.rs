use crate::ClientMain;
use crate::GameClient;
use crate::LoginManager;
use crate::Product;
use crate::ServerLocation;
use crate::WaitResult;
use crate::interface::Intro;
use crate::network::ServerConnect;
use crate::screens::Chat;
use crate::screens::GeneralDialogs;
use crate::screens::Player;
use liberty_files::ini::IniReader;
use liberty_game::common::ClientId;
use liberty_game::common::GameMode;
use liberty_game::common::IniText;
use liberty_game::common::LoadingProgress;
use liberty_game::common::Reputation;
use liberty_game::common::StringId;
use liberty_game::common::TextConversions;
use liberty_game::server::LoginResponseCode;
use liberty_game::server::ServerStartupInfo;
use liberty_game::server::SessionSettings;
use liberty_game::server::StreamRanges;
use liberty_network::ConnectResult;
use liberty_network::Guid;
use liberty_network::NetworkAddress;
use liberty_network::Protocol;
use std::cell::Cell;
use std::cell::RefCell;

thread_local! {
    static LIST_SERVER_LOCAL_SERVER_DLL: RefCell<String> = RefCell::new("rpclocal.dll".to_string());
    static LIST_SERVER_LOCATION: Cell<ServerLocation> = const { Cell::new(ServerLocation::Local) };
    static LIST_SERVER_LOCAL_SESSION: Cell<SessionSettings> = const { Cell::new(SessionSettings::SINGLE_PLAYER) };
}

pub struct ListServer;

impl ListServer {
    const ERROR_NO_CONNECTION: StringId = StringId(1853);
    const ERROR_SESSION_FULL: StringId = StringId(1854);
    const ERROR_INVALID_PASSWORD: StringId = StringId(1855);
    const ERROR_ACCOUNT_NOT_VALID: StringId = StringId(1849);
    const ERROR_BANNED: StringId = StringId(1858);
    const ERROR_ACCOUNT_LOCKED: StringId = StringId(1859);
    const ERROR_ACCOUNT_IN_USE: StringId = StringId(1875);
    const LOCAL_SERVER_DLL_SIZE: u32 = 32;
    pub fn with_local_server_dll<R>(f: impl FnOnce(&RefCell<String>) -> R) -> R {
        LIST_SERVER_LOCAL_SERVER_DLL.with(f)
    }
    pub fn location() -> ServerLocation {
        LIST_SERVER_LOCATION.with(Cell::get)
    }
    pub fn set_location(location: ServerLocation) {
        LIST_SERVER_LOCATION.with(|cell| cell.set(location));
        GameMode::set_multiplayer(location == ServerLocation::Remote);
        SessionSettings::set_current(Self::expected_session());
    }
    pub fn set_local_session(session: SessionSettings) {
        LIST_SERVER_LOCAL_SESSION.with(|cell| cell.set(session));
    }
    fn expected_session() -> SessionSettings {
        match Self::location() {
            ServerLocation::Local => LIST_SERVER_LOCAL_SESSION.with(Cell::get),
            ServerLocation::Remote => SessionSettings::DEDICATED_SERVER,
        }
    }
    pub fn connect(ini_file: &str) -> bool {
        LoadingProgress::refresh();
        Self::disconnect();
        LoadingProgress::refresh();
        match Self::location() {
            ServerLocation::Local => {
                let dll = Self::with_local_server_dll(|cell| cell.borrow().clone());
                ServerConnect::connect(Some(&dll));
            }
            ServerLocation::Remote => ServerConnect::connect(Some("RemoteServer.dll")),
        }
        LoadingProgress::refresh();
        ClientMain::set_server(ServerConnect::server());
        ClientMain::with_chat_server(|cell| *cell.borrow_mut() = ServerConnect::chat_server());
        if !ClientMain::has_server() {
            return false;
        }

        let startup = ServerStartupInfo::new();
        *startup.client.borrow_mut() = Some(GameClient::instance());
        *startup.chat_client.borrow_mut() = Some(GameClient::instance());
        startup.session.set(Self::expected_session());
        startup.stream_ranges.set(StreamRanges::UNLIMITED);
        startup.allow_new_players.set(true);
        startup.multiple_characters.set(true);
        *startup.ini_path.borrow_mut() = ini_file.to_string();
        startup.port.set(Protocol::DEFAULT_PORT);
        ClientMain::server().startup(&startup)
    }
    pub fn disconnect() {
        if !Intro::is_return_pending() {
            Chat::reset();
            if ClientMain::has_server() {
                LoginManager::instance().logout();
                ClientMain::server().shutdown();
                ServerConnect::disconnect();
                ClientMain::set_server(None);
                ClientMain::with_chat_server(|cell| *cell.borrow_mut() = None);
            }
            Player::set_client_id(ClientId::none());
        }
        Player::reset_lists();
        Reputation::free_dynamic_vibes();
    }
    pub async fn join(ini_file: &str) -> bool {
        LoadingProgress::refresh();
        Player::reset();
        if Self::connect(ini_file) {
            match LoginManager::instance().join_server(true).await {
                WaitResult::Received => return true,
                WaitResult::SessionFull => {
                    GeneralDialogs::show_error(Self::ERROR_SESSION_FULL, true).await
                }
                WaitResult::InvalidPassword => {
                    GeneralDialogs::show_error(Self::ERROR_INVALID_PASSWORD, true).await
                }
                _ => {
                    if !ClientMain::server_connection_lost() {
                        GeneralDialogs::show_error(Self::ERROR_NO_CONNECTION, true).await;
                    }
                }
            }
        }
        Self::disconnect();
        false
    }
    pub async fn join_and_login(ini_file: &str) -> bool {
        if Self::join(ini_file).await {
            return Self::login().await;
        }
        false
    }
    pub fn load_settings(file: &str) {
        let mut guid = Guid::nil();
        let mut has_guid = false;
        let mut host = String::new();
        let mut port = Protocol::LIST_SERVER_PORT;
        let mut ini = IniReader::new();
        ini.open(file);
        while ini.read_header() {
            if ini.is_header(Product::NAME) {
                while ini.read_value() {
                    if ini.is_value("local_server") {
                        let mut dll = Self::with_local_server_dll(|cell| cell.borrow().clone());
                        TextConversions::copy_truncated(
                            &mut dll,
                            Self::LOCAL_SERVER_DLL_SIZE,
                            Some(&ini.value()),
                        );
                        Self::with_local_server_dll(|cell| *cell.borrow_mut() = dll);
                    } else if ini.is_value("AppGUID") {
                        IniText::parse_guid(&ini.value(), &mut guid);
                        has_guid = true;
                    }
                }
            } else if ini.is_header("ListServer") {
                while ini.read_value() {
                    if ini.is_value("hostname") {
                        host = ini.value();
                    } else if ini.is_value("port") {
                        port = ini.get_int(0);
                    }
                }
            } else if ini.is_header("Login") {
                while ini.read_value() {
                    if ini.is_value("name") {
                        *LoginManager::instance().account_name.borrow_mut() = ini.value();
                    } else if ini.is_value("char") {
                        LoginManager::instance().set_character_name(&ini.value());
                    }
                }
            }
        }
        let address = if host.is_empty() {
            String::new()
        } else {
            NetworkAddress::join(&host, port)
        };
        LoginManager::with_list_server_address(|cell| *cell.borrow_mut() = address);
        if has_guid {
            LoginManager::instance().set_application_guid(guid);
        }
    }
    pub async fn login() -> bool {
        if !ClientMain::has_server() {
            return false;
        }

        let manager = LoginManager::instance();
        let mut result;
        if Self::location() == ServerLocation::Local {
            manager.new_player.set(false);
            result = manager.login().await;
            if result != WaitResult::Received
                && manager.login_response.get() == LoginResponseCode::NoPlayer
            {
                manager.new_player.set(true);
                result = manager.login().await;
            }
        } else {
            result = manager.login().await;
        }

        if result == WaitResult::Received {
            Chat::reset();
            return true;
        }

        if result != WaitResult::Cancelled {
            match manager.login_response.get() {
                LoginResponseCode::Banned => {
                    GeneralDialogs::show_error(Self::ERROR_BANNED, true).await
                }
                LoginResponseCode::InUse => {
                    GeneralDialogs::show_error(Self::ERROR_ACCOUNT_IN_USE, true).await
                }
                LoginResponseCode::Locked => {
                    GeneralDialogs::show_error(Self::ERROR_ACCOUNT_LOCKED, true).await
                }
                _ => {
                    if !ClientMain::server_connection_lost() {
                        GeneralDialogs::show_error(Self::ERROR_ACCOUNT_NOT_VALID, true).await;
                    }
                }
            }
        }
        Self::disconnect();
        false
    }
    pub fn handle_connect_error(error: ConnectResult) {
        LoginManager::set_connect_error(error);
    }
}
