use liberty_files::file_systems::FileSystem;
use liberty_files::ini::{IniReader, Numbers};
use liberty_game::common::NetworkQuality;
use liberty_game::server::{FixedField, ServerModule, SessionSettings, StreamRanges};
use liberty_network::Protocol;
use liberty_platform::{Log, LogSeverity, eq_ignore_case};

#[derive(Clone, Debug)]
pub struct ServerConfig {
    pub name: String,
    pub description: String,
    pub password: String,
    pub allow_new_players: bool,
    pub internet_accessible: bool,
    pub max_players: i32,
    pub allow_pvp: bool,
    pub level_locked_equipment: bool,
    pub multiple_characters: bool,
    pub max_network_quality: NetworkQuality,
    pub stream_ranges: StreamRanges,
    pub experimental: bool,
    pub web_socket_port: i32,
    pub web_socket_certificate: String,
    pub web_socket_key: String,
    pub web_socket_acme: bool,
    pub web_socket_acme_email: String,
    pub web_socket_acme_directory: String,
    pub web_socket_acme_cache: String,
    pub web_socket_acme_http_port: i32,
    pub web_socket_acme_root_certificate: String,
}

impl Default for ServerConfig {
    fn default() -> Self {
        ServerConfig {
            name: String::new(),
            description: String::new(),
            password: String::new(),
            allow_new_players: true,
            internet_accessible: true,
            max_players: Protocol::DEFAULT_MAX_PLAYERS,
            allow_pvp: true,
            level_locked_equipment: SessionSettings::DEDICATED_SERVER.level_locked_equipment,
            multiple_characters: true,
            max_network_quality: NetworkQuality::High,
            stream_ranges: StreamRanges::default(),
            experimental: false,
            web_socket_port: Protocol::DEFAULT_WEB_SOCKET_PORT,
            web_socket_certificate: String::new(),
            web_socket_key: String::new(),
            web_socket_acme: false,
            web_socket_acme_email: String::new(),
            web_socket_acme_directory: Self::DEFAULT_ACME_DIRECTORY.to_string(),
            web_socket_acme_cache: Self::DEFAULT_ACME_CACHE.to_string(),
            web_socket_acme_http_port: Self::DEFAULT_ACME_HTTP_PORT,
            web_socket_acme_root_certificate: String::new(),
        }
    }
}

impl ServerConfig {
    const MIN_PLAYER_COUNT: i32 = 1;
    const MAX_PLAYER_COUNT: i32 = Protocol::MAX_PLAYERS;
    const MAX_NAME_CHARACTERS: i32 = Protocol::MAX_SERVER_NAME_LENGTH;
    const MAX_DESCRIPTION_CHARACTERS: i32 = Protocol::MAX_SERVER_DESCRIPTION_LENGTH;
    const MAX_PASSWORD_CHARACTERS: i32 = 16;
    const MAX_WEB_SOCKET_PORT: i32 = u16::MAX as i32;
    const DEFAULT_ACME_DIRECTORY: &str = "production";
    const DEFAULT_ACME_CACHE: &str = "acme";
    const DEFAULT_ACME_HTTP_PORT: i32 = 80;
    const CONFIG_FILE: &str = "LibertyServer.ini";
    const CONFIG_SECTION: &str = "Server";

    fn file_path() -> String {
        ServerModule::current()
            .players
            .make_local_user_path(Self::CONFIG_FILE)
    }

    pub fn local_path(path: &str) -> String {
        if std::path::Path::new(path).is_absolute() {
            path.to_string()
        } else {
            ServerModule::current().players.make_local_user_path(path)
        }
    }

    pub fn read() -> ServerConfig {
        let mut config = ServerConfig::default();
        let mut ini = IniReader::new();
        if !ini.open(&Self::file_path()) {
            return config;
        }
        while ini.read_header() {
            if !ini.is_header(Self::CONFIG_SECTION) {
                continue;
            }
            while ini.read_value() {
                if ini.is_value("name") {
                    config.name = FixedField::text(&ini.value(), Self::MAX_NAME_CHARACTERS);
                } else if ini.is_value("description") {
                    config.description =
                        FixedField::text(&ini.value(), Self::MAX_DESCRIPTION_CHARACTERS);
                } else if ini.is_value("password") {
                    config.password = FixedField::text(&ini.value(), Self::MAX_PASSWORD_CHARACTERS);
                } else if ini.is_value("new_players") {
                    config.allow_new_players = ini.get_bool(0);
                } else if ini.is_value("internet") {
                    config.internet_accessible = ini.get_bool(0);
                } else if ini.is_value("max_players") {
                    config.max_players = ini.get_int(0);
                } else if ini.is_value("pvp") {
                    config.allow_pvp = ini.get_bool(0);
                } else if ini.is_value("level_locked_equipment") {
                    config.level_locked_equipment = ini.get_bool(0);
                } else if ini.is_value("multiple_characters") {
                    config.multiple_characters = ini.get_bool(0);
                } else if ini.is_value("max_network_quality") {
                    config.set_max_network_quality(&ini.value());
                } else if ini.is_value("object_range") {
                    config.stream_ranges.object = ini.get_float(0);
                } else if ini.is_value("player_range") {
                    config.stream_ranges.player = ini.get_float(0);
                } else if ini.is_value("group_range") {
                    config.stream_ranges.group = ini.get_float(0);
                } else if ini.is_value("interest_margin") {
                    config.stream_ranges.margin = ini.get_float(0);
                } else if ini.is_value("experimental") {
                    config.experimental = ini.get_bool(0);
                } else if ini.is_value("websocket_port") {
                    config.web_socket_port = ini.get_int(0);
                } else if ini.is_value("websocket_certificate") {
                    config.web_socket_certificate = ini.value();
                } else if ini.is_value("websocket_key") {
                    config.web_socket_key = ini.value();
                } else if ini.is_value("websocket_acme") {
                    config.web_socket_acme = ini.get_bool(0);
                } else if ini.is_value("websocket_acme_email") {
                    config.web_socket_acme_email = ini.value();
                } else if ini.is_value("websocket_acme_directory") {
                    config.web_socket_acme_directory = ini.value();
                } else if ini.is_value("websocket_acme_cache") {
                    config.web_socket_acme_cache = ini.value();
                } else if ini.is_value("websocket_acme_http_port") {
                    config.web_socket_acme_http_port = ini.get_int(0);
                } else if ini.is_value("websocket_acme_root_certificate") {
                    config.web_socket_acme_root_certificate = ini.value();
                }
            }
        }
        config
    }

    pub fn write(&self) {
        ServerModule::current().players.build_local_user_directory();
        let text = format!(
            "[{}]\r\nname = {}\r\ndescription = {}\r\npassword = {}\r\nnew_players = {}\r\ninternet = {}\r\nmax_players = {}\r\npvp = {}\r\nlevel_locked_equipment = {}\r\nmultiple_characters = {}\r\nmax_network_quality = {}\r\nobject_range = {}\r\nplayer_range = {}\r\ngroup_range = {}\r\ninterest_margin = {}\r\nexperimental = {}\r\nwebsocket_port = {}\r\nwebsocket_certificate = {}\r\nwebsocket_key = {}\r\nwebsocket_acme = {}\r\nwebsocket_acme_email = {}\r\nwebsocket_acme_directory = {}\r\nwebsocket_acme_cache = {}\r\nwebsocket_acme_http_port = {}\r\nwebsocket_acme_root_certificate = {}\r\n",
            Self::CONFIG_SECTION,
            self.name,
            self.description,
            self.password,
            Self::flag(self.allow_new_players),
            Self::flag(self.internet_accessible),
            self.max_players,
            Self::flag(self.allow_pvp),
            Self::flag(self.level_locked_equipment),
            Self::flag(self.multiple_characters),
            self.max_network_quality.name(),
            self.stream_ranges.object,
            self.stream_ranges.player,
            self.stream_ranges.group,
            self.stream_ranges.margin,
            Self::flag(self.experimental),
            self.web_socket_port,
            self.web_socket_certificate,
            self.web_socket_key,
            Self::flag(self.web_socket_acme),
            self.web_socket_acme_email,
            self.web_socket_acme_directory,
            self.web_socket_acme_cache,
            self.web_socket_acme_http_port,
            self.web_socket_acme_root_certificate
        );
        let _ = FileSystem::write_all_bytes(&Self::file_path(), text.as_bytes());
    }

    pub fn try_set(&mut self, option: &str) -> bool {
        let colon = option.find(':');
        let value = match colon {
            Some(colon) => &option[colon + 1..],
            None => option,
        };
        let key = match colon {
            Some(colon) => option[..colon].to_lowercase(),
            None => String::new(),
        };
        match key.as_str() {
            "name" => {
                self.name = FixedField::text(value, Self::MAX_NAME_CHARACTERS);
                true
            }
            "description" => {
                self.description = FixedField::text(value, Self::MAX_DESCRIPTION_CHARACTERS);
                true
            }
            "password" => {
                self.password = FixedField::text(value, Self::MAX_PASSWORD_CHARACTERS);
                true
            }
            "players" => {
                self.max_players = Numbers::parse_clamped_int(value);
                true
            }
            "newplayers" => {
                self.allow_new_players = Self::parse_flag(value);
                true
            }
            "pvp" => {
                self.allow_pvp = Self::parse_flag(value);
                true
            }
            "levellock" => {
                self.level_locked_equipment = Self::parse_flag(value);
                true
            }
            "multichar" => {
                self.multiple_characters = Self::parse_flag(value);
                true
            }
            "quality" => {
                self.set_max_network_quality(value);
                true
            }
            "experimental" => {
                self.experimental = Self::parse_flag(value);
                true
            }
            _ => false,
        }
    }

    pub fn validate(&self) -> bool {
        if self.max_players < Self::MIN_PLAYER_COUNT || self.max_players > Self::MAX_PLAYER_COUNT {
            Log::write(
                LogSeverity::Error,
                &format!(
                    "Please check the number of people that you want to let play at one time.  That number must be between {} and {}.",
                    Self::MIN_PLAYER_COUNT,
                    Self::MAX_PLAYER_COUNT
                ),
            );
            return false;
        }
        let ranges = [
            ("object_range", self.stream_ranges.object),
            ("player_range", self.stream_ranges.player),
            ("group_range", self.stream_ranges.group),
            ("interest_margin", self.stream_ranges.margin),
        ];
        if let Some((key, value)) = ranges
            .into_iter()
            .find(|&(_, value)| !value.is_finite() || value <= 0.0)
        {
            Log::write(
                LogSeverity::Error,
                &format!("{key} must be a number greater than 0 (it is {value})."),
            );
            return false;
        }
        if self.name.is_empty() {
            Log::write(
                LogSeverity::Error,
                "You must provide a name for your server (-name:<name>).",
            );
            return false;
        }
        if self.web_socket_port < 0 || self.web_socket_port > Self::MAX_WEB_SOCKET_PORT {
            Log::write(
                LogSeverity::Error,
                &format!(
                    "The WebSocket port (websocket_port) must be between 0 and {}; 0 turns WebSocket clients off.",
                    Self::MAX_WEB_SOCKET_PORT
                ),
            );
            return false;
        }
        if self.web_socket_certificate.is_empty() != self.web_socket_key.is_empty() {
            Log::write(
                LogSeverity::Error,
                "Secure WebSocket clients need both websocket_certificate and websocket_key, or neither for plain WebSocket.",
            );
            return false;
        }
        if self.web_socket_acme && !self.web_socket_certificate.is_empty() {
            Log::write(
                LogSeverity::Error,
                "websocket_acme and websocket_certificate are both set: use either ACME certificates or certificate files for secure WebSocket clients.",
            );
            return false;
        }
        if self.web_socket_acme && self.web_socket_port == 0 {
            Log::write(
                LogSeverity::Error,
                "websocket_acme needs a WebSocket port (websocket_port is 0).",
            );
            return false;
        }
        if self.web_socket_acme
            && (self.web_socket_acme_http_port <= 0
                || self.web_socket_acme_http_port > Self::MAX_WEB_SOCKET_PORT)
        {
            Log::write(
                LogSeverity::Error,
                &format!(
                    "The ACME HTTP port (websocket_acme_http_port) must be between 1 and {}.",
                    Self::MAX_WEB_SOCKET_PORT
                ),
            );
            return false;
        }
        true
    }

    fn set_max_network_quality(&mut self, value: &str) {
        match NetworkQuality::parse(value) {
            Some(quality) => self.max_network_quality = quality,
            None => Log::write(
                LogSeverity::Warning,
                &format!(
                    "Unknown network quality (max_network_quality): {value}; it must be Low, Medium or High."
                ),
            ),
        }
    }

    fn parse_flag(value: &str) -> bool {
        value == "1"
            || eq_ignore_case(value, "yes")
            || eq_ignore_case(value, "on")
            || eq_ignore_case(value, "true")
    }

    fn flag(value: bool) -> &'static str {
        if value { "true" } else { "false" }
    }
}
