use std::cell::RefCell;
use std::io::Write;
use std::rc::Rc;
use std::sync::atomic::{AtomicBool, Ordering};
use std::time::{Duration, SystemTime, UNIX_EPOCH};

use liberty_engine::components::EngineHost;
use liberty_engine::scene::SceneEngine;
use liberty_files::DataFolder;
use liberty_files::file_systems::FileSystem;
use liberty_files::ini::{IniReader, Numbers};
use liberty_game::GameRandom;
use liberty_game::common::{GameMode, ServerClock, Side, Timing};
use liberty_game::network::ClientStub;
use liberty_game::server::{
    IChatClient, IClient, IServer, ServerCensus, ServerModule, ServerStartupInfo, SessionSettings,
};
use liberty_network::{NetworkAddress, Protocol};
use liberty_platform::{
    FloatConversion, Host, Log, LogSeverity, UserFolder, UserFolders, clock, eq_ignore_case,
};

use crate::{
    BandwidthLog, ListServerAnnouncer, RemoteClient, ServerConfig, ServerRenderManager,
    ServerVersion,
};

static STOP: AtomicBool = AtomicBool::new(false);

pub struct DedicatedServer {
    config: Rc<RefCell<ServerConfig>>,
    remote: Rc<RemoteClient>,
    load_samples: Vec<i32>,
    frame_buckets: Vec<i32>,
    bandwidth_log: Option<BandwidthLog>,
    bandwidth_log_path: String,
    census_path: String,
    list_server_argument: Option<String>,
    list_server_host: String,
    list_server_port: i32,
    port: i32,
    load_index: i32,
    frame_count: i32,
    frame_ticks: i64,
    longest_frame_ticks: i64,
}

fn tick_count64() -> i64 {
    (clock::timestamp() * 1000.0) as i64
}

fn unix_seconds() -> i64 {
    SystemTime::now()
        .duration_since(UNIX_EPOCH)
        .map_or(0, |since| since.as_secs() as i64)
}

impl DedicatedServer {
    const FRAME_PERIOD: f64 = ServerClock::TICK;
    const FRAME_PERIOD_WARNING: f64 = 0.25;
    const STATUS_INTERVAL_MILLISECONDS: i32 = 1000;
    const LOAD_SAMPLES: i32 = 64;
    const INITIAL_LOAD: i32 = (Self::FRAME_PERIOD * 1000.0) as i32;
    const FRAME_BUCKETS: i32 = 10000;
    const MESSAGE_OF_THE_DAY_MAX_CHARACTERS: usize = 5120;
    const MESSAGE_OF_THE_DAY_FILE: &str = "motd.txt";
    const INI_NAME: &str = "Liberty.ini";
    const LOCAL_INI_PREFIX: &str = "SrvLocal-";
    const INI_HEADER_GAME: &str = "Liberty";
    const INI_HEADER_LIST_SERVER: &str = "ListServer";
    const ERROR_LOG_FILE: &str = "LibertyServer-errors.log";

    fn new() -> DedicatedServer {
        let config = Rc::new(RefCell::new(ServerConfig::read()));
        let remote = RemoteClient::new(config.clone());
        let server = ServerModule::current().server.clone();
        remote.set_game_server(server.clone());
        remote.set_game_chat_server(server);
        DedicatedServer {
            config,
            remote,
            load_samples: vec![Self::INITIAL_LOAD; Self::LOAD_SAMPLES as usize],
            frame_buckets: vec![0; Self::FRAME_BUCKETS as usize],
            bandwidth_log: None,
            bandwidth_log_path: String::new(),
            census_path: String::new(),
            list_server_argument: None,
            list_server_host: String::new(),
            list_server_port: Protocol::LIST_SERVER_PORT,
            port: 0,
            load_index: 0,
            frame_count: 0,
            frame_ticks: 0,
            longest_frame_ticks: 0,
        }
    }

    pub fn run(arguments: &[String]) -> i32 {
        Side::Server.run(|| Self::run_server(arguments))
    }

    fn run_server(arguments: &[String]) -> i32 {
        ServerModule::load();
        Log::set_max_severity(LogSeverity::Trace1);
        if let Some(logs) = UserFolders::get(UserFolder::Logs)
            && !logs.is_empty()
        {
            Log::open_file(
                &FileSystem::join(&logs, Self::ERROR_LOG_FILE),
                LogSeverity::Error,
                true,
                Some(&format!(
                    "****** New Log ({}) ******",
                    ServerVersion::text()
                )),
            );
        }
        GameMode::set_multiplayer(true);
        SessionSettings::set_current(SessionSettings::DEDICATED_SERVER);

        let mut server = DedicatedServer::new();
        if server.parse_command_line(arguments) {
            server.serve()
        } else {
            0
        }
    }

    pub fn stop() {
        STOP.store(true, Ordering::SeqCst);
    }

    fn stopping() -> bool {
        STOP.load(Ordering::SeqCst)
    }

    fn parse_command_line(&mut self, arguments: &[String]) -> bool {
        let mut index = 0;
        while index < arguments.len() {
            let argument = &arguments[index];
            if !argument.starts_with('-') && !argument.starts_with('/') {
                Log::write(
                    LogSeverity::Warning,
                    &format!("Unknown command line parameter: {argument}"),
                );
                index += 1;
                continue;
            }

            let option = &argument[1..];
            if option == "?" || eq_ignore_case(option, "help") {
                Self::print_usage();
                return false;
            }
            if eq_ignore_case(option, "census") && index + 1 < arguments.len() {
                index += 1;
                self.census_path = arguments[index].clone();
            } else if eq_ignore_case(option, "listserver") && index + 1 < arguments.len() {
                index += 1;
                self.list_server_argument = Some(arguments[index].clone());
            } else if !self.config.borrow_mut().try_set(option)
                && !self.try_set_console_option(option)
            {
                Log::write(
                    LogSeverity::Warning,
                    &format!("Unknown command line parameter: {option}"),
                );
            }
            index += 1;
        }
        true
    }

    fn try_set_console_option(&mut self, option: &str) -> bool {
        let mut characters = option.chars();
        let first = characters
            .next()
            .map_or('\0', |first| first.to_ascii_lowercase());
        let rest = characters.as_str();
        match first {
            'b' => {
                self.bandwidth_log_path = if !rest.is_empty() {
                    rest.to_string()
                } else {
                    format!("LibertyServerBWLog-{}.txt", unix_seconds() as u32)
                };
                true
            }
            'l' => {
                if !Log::open_file(rest, LogSeverity::Trace5, false, None) {
                    Log::write(
                        LogSeverity::Warning,
                        &format!("Could not open the log file: {rest}"),
                    );
                }
                true
            }
            'p' => {
                self.port = Numbers::parse_clamped_int(rest);
                true
            }
            's' => {
                let level = Numbers::parse_clamped_int(rest);
                if level > LogSeverity::Fatal.0 && level < LogSeverity::Trace5.0 {
                    Log::set_max_severity(LogSeverity(level));
                } else {
                    Log::write(
                        LogSeverity::Warning,
                        &format!("Could not set the log severity: {level} (bad value)"),
                    );
                }
                true
            }
            'c' => rest.is_empty(),
            _ => false,
        }
    }

    fn serve(&mut self) -> i32 {
        Log::write(
            LogSeverity::Trace1,
            &format!("LibertyServer {}", ServerVersion::text()),
        );
        Host::set_title("LibertyServer");
        Log::write(LogSeverity::Trace1, "Loading initial data...");

        let folder = Host::base_directory().to_string_lossy().into_owned();
        let ini_path = FileSystem::join(&folder, Self::INI_NAME);
        Self::startup_engine();
        DataFolder::open(&DataFolder::find(""));
        self.load_ini(&ini_path);
        self.load_ini(&FileSystem::join(
            &folder,
            &format!("{}{}", Self::LOCAL_INI_PREFIX, Self::INI_NAME),
        ));

        let mut result = 1;
        if self.configure_session() {
            let server = ServerModule::current().server.clone();
            if server.startup(&self.startup_info(&ini_path)) {
                result = 0;
                if !self.census_path.is_empty() {
                    Log::write(LogSeverity::Trace1, "Writing the data census...");
                    result = if ServerCensus::write_census(&self.census_path, true) {
                        0
                    } else {
                        1
                    };
                } else if !Self::stopping() {
                    let max_players = self.config.borrow().max_players;
                    self.bandwidth_log = if !self.bandwidth_log_path.is_empty() {
                        BandwidthLog::open(&self.bandwidth_log_path, max_players)
                    } else {
                        None
                    };
                    Log::write(LogSeverity::Trace1, "Starting logic thread...");
                    Log::write(LogSeverity::Trace1, "Press Ctrl+C to shut the server down.");
                    let mut announcer = self.start_announcer();
                    if announcer.is_none() && self.remote.uses_acme() {
                        Log::write(
                            LogSeverity::Warning,
                            "websocket_acme needs the list server to learn the public addresses of this server; secure WebSocket clients get no certificate.",
                        );
                    }
                    self.run_logic_loop(&mut announcer);
                    drop(announcer);
                }
            } else {
                Log::write(LogSeverity::Error, "The server failed to start.");
            }

            self.shutdown();
        }

        DataFolder::close();
        self.bandwidth_log = None;

        Log::write(LogSeverity::Trace1, "Server stopped.");
        result
    }

    fn startup_engine() {
        let engine = SceneEngine::new();
        engine.add_component(Rc::new(ServerRenderManager::new()));
        EngineHost::set_engine(engine);
    }

    fn start_announcer(&self) -> Option<ListServerAnnouncer> {
        if !self.config.borrow().internet_accessible {
            return None;
        }
        let mut host = self.list_server_host.clone();
        let mut port = self.list_server_port;
        if let Some(argument) = &self.list_server_argument
            && NetworkAddress::try_split(argument, &mut host, &mut port)
            && port == 0
        {
            port = Protocol::LIST_SERVER_PORT;
        }
        if host.is_empty() {
            return None;
        }
        let remote = self.remote.clone();
        let announcer = ListServerAnnouncer::start(&host, port, Box::new(move || remote.listing()));
        if announcer.is_none() {
            let address = self
                .list_server_argument
                .clone()
                .unwrap_or_else(|| NetworkAddress::join(&host, port));
            Log::write(
                LogSeverity::Warning,
                &format!("Not a list server address: {address}"),
            );
        }
        announcer
    }

    fn load_ini(&mut self, path: &str) {
        let mut ini = IniReader::new();
        if !ini.open(path) {
            return;
        }
        while ini.read_header() {
            if ini.is_header(Self::INI_HEADER_GAME) {
                while ini.read_value() {
                    if ini.is_value("Data path") {
                        DataFolder::open(&DataFolder::find(&ini.value()));
                    }
                }
            } else if ini.is_header(Self::INI_HEADER_LIST_SERVER) {
                while ini.read_value() {
                    if ini.is_value("hostname") {
                        self.list_server_host = ini.value();
                    } else if ini.is_value("port") {
                        self.list_server_port = ini.get_int(0);
                    }
                }
            }
        }
    }

    fn configure_session(&self) -> bool {
        let config = self.config.borrow();
        if !config.validate() {
            return false;
        }
        config.write();

        Log::write(
            LogSeverity::Trace1,
            &format!(
                "Session \"{}\": {} players, password {}, new players {}, PvP {}, level-locked equipment {}, several characters per account {}, network quality up to {}.",
                config.name,
                config.max_players,
                if !config.password.is_empty() {
                    "set"
                } else {
                    "none"
                },
                if config.allow_new_players {
                    "allowed"
                } else {
                    "refused"
                },
                if config.allow_pvp { "on" } else { "off" },
                if config.level_locked_equipment {
                    "on"
                } else {
                    "off"
                },
                if config.multiple_characters {
                    "on"
                } else {
                    "off"
                },
                config.max_network_quality.name()
            ),
        );
        true
    }

    fn startup_info(&self, ini_path: &str) -> Rc<ServerStartupInfo> {
        let config = self.config.borrow();
        let info = ServerStartupInfo::new();
        let client: Rc<dyn IClient> = self.remote.clone();
        let chat_client: Rc<dyn IChatClient> = self.remote.clone();
        *info.client.borrow_mut() = Some(client);
        *info.chat_client.borrow_mut() = Some(chat_client);
        *info.ini_path.borrow_mut() = ini_path.to_string();
        info.session.set(SessionSettings {
            max_players: config.max_players as u32,
            pvp: config.allow_pvp,
            level_locked_equipment: config.level_locked_equipment,
            ..SessionSettings::DEDICATED_SERVER
        });
        info.port.set(self.port);
        info.allow_new_players.set(config.allow_new_players);
        info.multiple_characters.set(config.multiple_characters);
        info.max_network_quality.set(config.max_network_quality);
        info.stream_ranges.set(config.stream_ranges);
        info
    }

    fn shutdown(&self) {
        Log::write(
            LogSeverity::Trace1,
            "Please wait while the server shuts down...",
        );

        if self.frame_count > 0 {
            let mut median = 0;
            let mut counted = 0;
            while median < Self::FRAME_BUCKETS - 1 {
                counted += self.frame_buckets[median as usize];
                if counted * 2 >= self.frame_count {
                    break;
                }
                median += 1;
            }

            Log::write(
                LogSeverity::Trace1,
                &format!(
                    "Frame time: median {:.3} ms, average {:.3} ms, at most {:.3} ms, over {} frames.",
                    median as f64 / 1000.0,
                    Timing::seconds(self.frame_ticks) * 1000.0 / self.frame_count as f64,
                    Timing::seconds(self.longest_frame_ticks) * 1000.0,
                    self.frame_count
                ),
            );
        }

        let server = ServerModule::current().server.clone();
        server.shutdown();
    }

    fn run_logic_loop(&mut self, announcer: &mut Option<ListServerAnnouncer>) {
        Self::load_message_of_the_day();
        Log::write(LogSeverity::Trace1, "Server running, ready for log in.");

        let server = ServerModule::current().server.clone();
        let mut last_frame_ticks = Timing::read_ticks();
        let mut next_frame = Timing::seconds(last_frame_ticks);
        let mut last_status = tick_count64();
        GameRandom::seed(tick_count64() as i32);

        while !Self::stopping() {
            if let Some(announcer) = announcer {
                announcer.poll();
                if let Some(addresses) = announcer.addresses() {
                    self.remote.set_public_addresses(addresses);
                }
            }

            next_frame += Self::FRAME_PERIOD;
            let wait = next_frame - Timing::seconds(Timing::read_ticks());
            if wait > 0.0 {
                std::thread::sleep(Duration::from_secs_f64(wait));
            } else {
                next_frame -= wait;
            }

            let now = Timing::read_ticks();
            let elapsed = Timing::seconds(now - last_frame_ticks);
            if elapsed > Self::FRAME_PERIOD_WARNING {
                Log::write(
                    LogSeverity::Trace1,
                    &format!("{}: {:.6}", self.frame_count, elapsed),
                );
            }

            let frame_start = tick_count64();
            last_frame_ticks = now;
            Timing::read();

            let work_start = Timing::read_ticks();
            server.update();
            server.elapse_time(elapsed as f32);
            let work_ticks = Timing::read_ticks() - work_start;

            self.frame_ticks += work_ticks;
            self.longest_frame_ticks = self.longest_frame_ticks.max(work_ticks);
            let microseconds = Timing::seconds(work_ticks) * 1000000.0;
            let bucket = if microseconds < Self::FRAME_BUCKETS as f64 {
                FloatConversion::double_to_int(microseconds)
            } else {
                Self::FRAME_BUCKETS - 1
            };
            self.frame_buckets[bucket as usize] += 1;

            Timing::read();
            self.frame_count += 1;

            let frame_end = tick_count64();
            self.load_samples[self.load_index as usize] = (frame_end - frame_start) as i32;
            self.load_index = (self.load_index + 1) % Self::LOAD_SAMPLES;

            if frame_end - last_status >= Self::STATUS_INTERVAL_MILLISECONDS as i64 {
                last_status = frame_end;
                if let Some(bandwidth_log) = &mut self.bandwidth_log {
                    bandwidth_log.sample(&self.remote);
                }
                self.update_console_title();
            }
        }
    }

    fn update_console_title(&self) {
        let config = self.config.borrow();
        Host::set_title(&format!(
            "LibertyServer - {} - Players: {}/{} - Load: {} msec",
            config.name,
            ServerModule::current().players.active_count(),
            config.max_players,
            self.load_samples.iter().sum::<i32>() / Self::LOAD_SAMPLES
        ));
    }

    fn load_message_of_the_day() {
        let path = ServerModule::current()
            .players
            .make_local_user_path(Self::MESSAGE_OF_THE_DAY_FILE);
        let Ok(bytes) = FileSystem::read_all_bytes(&path) else {
            return;
        };
        let mut text =
            String::from_utf8_lossy(bytes.strip_prefix(b"\xEF\xBB\xBF").unwrap_or(&bytes))
                .into_owned();

        let units: Vec<u16> = text.encode_utf16().collect();
        if units.len() > Self::MESSAGE_OF_THE_DAY_MAX_CHARACTERS {
            text = String::from_utf16_lossy(&units[..Self::MESSAGE_OF_THE_DAY_MAX_CHARACTERS]);
        }
        ServerModule::current()
            .players
            .set_message_of_the_day(&mut text);
    }

    fn print_usage() {
        let text = concat!(
            "LibertyServer [options]\n",
            "\n",
            "Session (remembered in LibertyServer.cfg; given values replace the stored ones):\n",
            "  -name:<text>          server name (required the first time)\n",
            "  -description:<text>   server description\n",
            "  -password:<text>      join password (empty for none)\n",
            "  -players:<1-128>      player limit\n",
            "  -newplayers:<0|1>     allow new players\n",
            "  -pvp:<0|1>            allow players to harm other players (default 1)\n",
            "  -levellock:<0|1>      let only players of an item's or ship's level buy it\n",
            "                        (default 0)\n",
            "  -multichar:<0|1>      let an account play several characters at once,\n",
            "                        one per client (default 1)\n",
            "  -quality:<Low|Medium|High>\n",
            "                        highest network quality clients may ask for (default High)\n",
            "  -experimental:<0|1>   list the server as experimental (default 0)\n",
            "\n",
            "Console:\n",
            "  -s<1-7>               log verbosity (default 4)\n",
            "  -l<file>              copy the log to a file\n",
            "  -b[file]              write per-second transport statistics\n",
            "  -p<port>              listen port\n",
            "  -listserver <host[:port]>\n",
            "                        announce the server to a list server (default:\n",
            "                        [ListServer] of Liberty.ini; needs internet = true)\n",
            "  -census <file>        write the data census to the file once started, then stop\n",
            "\n",
            "Press Ctrl+C to shut the server down.\n"
        );
        let mut out = std::io::stdout();
        let _ = out.write_all(text.replace('\n', "\r\n").as_bytes());
        let _ = out.flush();
    }
}
