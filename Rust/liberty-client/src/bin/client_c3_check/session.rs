use std::cell::RefCell;
use std::rc::Rc;
use std::time::{Duration, Instant};

use liberty_client::network::ServerConnect;
use liberty_client::remote_server::{RemotePacket, RemoteServerModule};
use liberty_client::screens::Player;
use liberty_client::{ClientMain, GameClient, LoginManager, Modal, ServerInfo, WaitResult};
use liberty_engine::components::EngineHost;
use liberty_engine::scene::SceneEngine;
use liberty_files::DataFolder;
use liberty_game::common::{BaseDataList, DataConfig, GameMode, NewCharacterOptions, Timing};
use liberty_game::network::PacketType;
use liberty_game::server::{NewCharacterRequest, ServerStartupInfo, SessionSettings};

type Lines = Rc<RefCell<String>>;

const FIND_TIME: Duration = Duration::from_secs(10);
const ANSWER_TIME: Duration = Duration::from_secs(20);
const ACCOUNT: &str = "LibertyTestAccount";
const CHARACTER: &str = "TestPilot";

fn line(lines: &Lines, text: &str) {
    lines.borrow_mut().push_str(text);
    lines.borrow_mut().push('\n');
}

fn header(packet: &[u8]) -> u32 {
    let header = u16::from_le_bytes([packet[0], packet[1]]) as u32;
    ((header >> 8) << 16) | (header & 0xFF)
}

fn find(port: u32, name: &str, list_server: Option<&str>, lines: &Lines) -> Option<Rc<ServerInfo>> {
    let manager = LoginManager::instance();
    LoginManager::set_enumerate_lan(false);
    LoginManager::set_use_internet(list_server.is_some());
    LoginManager::with_list_server_address(|cell| {
        *cell.borrow_mut() = list_server.unwrap_or("").to_string()
    });
    if list_server.is_none() {
        manager.add_server_address(Some(&format!("127.0.0.1:{port}")));
    }
    manager.refresh_server_lists();
    let start = Instant::now();
    while start.elapsed() < FIND_TIME {
        manager.update_server_lists();
        for server in manager.servers.borrow().iter() {
            if server.port.get() == port
                && *server.name.borrow() == name
                && server.ping.get() < ServerInfo::PING_NOT_ASKED
            {
                line(
                    lines,
                    &format!(
                        "found {} \"{}\" address {} fallback {} port {} players {}/{} version {:08x} password {} new {} pvp {} lan {} key {} id {}",
                        server.name.borrow(),
                        server.description.borrow(),
                        server.address.borrow(),
                        server.fallback_address.borrow(),
                        server.port.get(),
                        server.players.get(),
                        server.max_players.get(),
                        server.version.get(),
                        server.requires_password.get(),
                        server.allow_new_players.get(),
                        server.allow_pvp.get(),
                        server.lan.get(),
                        server.key.borrow().len(),
                        server.id.get() != 0
                    ),
                );
                return Some(ServerInfo::duplicate(server));
            }
        }
        std::thread::sleep(Duration::from_millis(5));
    }
    line(lines, "the server was not found");
    None
}

async fn drain(lines: &Lines, step: &str, wanted: &[PacketType], quiet: Duration) -> bool {
    let start = Instant::now();
    let first = lines.borrow().len();
    let mut size = first;
    let mut changed = Instant::now();
    loop {
        ClientMain::server().update();
        let now = lines.borrow().len();
        if now != size {
            size = now;
            changed = Instant::now();
        }
        let complete = {
            let text = lines.borrow();
            let received = &text[first..];
            wanted
                .iter()
                .all(|wanted| received.contains(&format!("received {:06x} ", wanted.0)))
        };
        if complete && changed.elapsed() >= quiet {
            return true;
        }
        if start.elapsed() >= ANSWER_TIME {
            line(lines, &format!("{step}: no answer"));
            return false;
        }
        Modal::next_frame().await;
    }
}

async fn play(server: Rc<ServerInfo>, lines: Lines) -> bool {
    let manager = LoginManager::instance();
    manager.set_server(Some(&server));
    *manager.server_password.borrow_mut() = String::new();

    ServerConnect::connect(Some("RemoteServer.dll"));
    let recorder = lines.clone();
    *RemoteServerModule::current()
        .server
        .packet_hook
        .borrow_mut() = Some(Rc::new(move |direction, packet| {
        let kind = header(packet);
        let name = if direction == RemotePacket::Sent {
            "sent"
        } else {
            "received"
        };
        let hex: String = packet[2..]
            .iter()
            .map(|byte| format!("{byte:02x}"))
            .collect();
        line(
            &recorder,
            &format!("{name} {kind:06x} {} {hex}", packet.len()),
        );
        [
            PacketType::ConnectResponse,
            PacketType::LoginResponse,
            PacketType::CharacterInfo,
            PacketType::RequestCreateShipResponse,
        ]
        .contains(&PacketType(kind))
    }));
    ClientMain::set_server(ServerConnect::server());
    let startup = ServerStartupInfo::new();
    *startup.client.borrow_mut() = Some(GameClient::instance());
    *startup.chat_client.borrow_mut() = Some(GameClient::instance());
    startup.session.set(SessionSettings {
        max_players: 1,
        ..SessionSettings::DEDICATED_SERVER
    });
    if !ClientMain::server().startup(&startup) {
        return false;
    }

    line(&lines, "> join");
    if manager.join_server(true).await != WaitResult::Received {
        line(&lines, "not joined");
        return false;
    }
    line(&lines, "> login");
    *manager.account_name.borrow_mut() = ACCOUNT.to_string();
    manager.new_player.set(true);
    if manager.login().await != WaitResult::Received {
        line(
            &lines,
            &format!("not logged in ({:?})", manager.login_response.get()),
        );
        return false;
    }
    line(&lines, "> characters");
    manager.load_new_characters();
    if manager.request_characters().await != WaitResult::Received {
        return false;
    }

    line(&lines, "> create");
    let factions = manager.new_character_factions.borrow().clone();
    let faction = factions.first().expect("no new character choices").clone();
    let request = NewCharacterRequest::new();
    *request.name.borrow_mut() = CHARACTER.to_string();
    request.nickname.set(faction.id.get());
    request
        .base_2
        .set(*faction.bases.borrow().first().expect("no base"));
    request
        .package
        .set(*faction.packages.borrow().first().expect("no package"));
    request
        .pilot
        .set(*faction.pilots.borrow().first().expect("no pilot"));
    let created = manager.create_new_character(&request).await;
    line(&lines, &format!("create result {}", created.0));
    let Some(character) = manager.find_character_name(Some(CHARACTER)) else {
        return false;
    };
    line(
        &lines,
        &format!(
            "character {} base {:08x} system {:08x} ship {:08x} money {} equipment {}",
            character.name.borrow(),
            character.base_2.get().value,
            character.system.get().value,
            character.ship_archetype.get().value,
            character.money.get(),
            character.equipment.equip.borrow().len()
        ),
    );

    let client = Player::client_id();
    let base = character.base_2.get();
    let room = BaseDataList::required()
        .bases
        .borrow()
        .iter()
        .find(|data| data.get_base_id() == base)
        .expect("no base data")
        .start_location
        .get();
    let quiet = Duration::from_millis(500);
    line(&lines, "> select");
    let id = character.id.borrow().clone();
    ClientMain::server().character_select(id, client);
    if !drain(
        &lines,
        "select",
        &[PacketType::CharacterSelectVerified],
        quiet,
    )
    .await
    {
        return false;
    }
    line(&lines, "> base");
    ClientMain::server().base_enter(base, client);
    ClientMain::server().base_info_request(base, client, true);
    let base_lists = [
        PacketType::GameflowCompleteMissionComputerList,
        PacketType::GameflowCompleteNewsBroadcastList,
    ];
    if !drain(&lines, "base", &base_lists, quiet).await {
        return false;
    }
    line(&lines, "> room");
    ClientMain::server().location_enter(room, client);
    ClientMain::server().location_info_request(room, client, true);
    let room_lists = [
        PacketType::GameflowCompleteCharacterList,
        PacketType::GameflowCompleteScriptBehaviorList,
        PacketType::GameflowCompleteAmbientScriptList,
    ];
    if !drain(&lines, "room", &room_lists, quiet).await {
        return false;
    }
    line(&lines, "> launch");
    ClientMain::server().location_info_request(room, client, false);
    ClientMain::server().location_exit(room, client);
    ClientMain::server().base_info_request(base, client, false);
    ClientMain::server().base_exit(base, client);
    ClientMain::server().request_create_ship(client);
    if !drain(
        &lines,
        "ship",
        &[PacketType::RequestCreateShipResponse],
        quiet,
    )
    .await
    {
        return false;
    }
    ClientMain::server().player_launch(Player::ship_id(), client);
    if !drain(&lines, "launch", &[PacketType::Launch], Duration::ZERO).await {
        return false;
    }
    line(&lines, "> logout");
    manager.logout();
    ClientMain::server().shutdown();
    ServerConnect::disconnect();
    ClientMain::set_server(None);
    true
}

pub fn run(port: u32, name: &str, list_server: Option<&str>, out: &mut String) -> bool {
    let lines: Lines = Rc::new(RefCell::new(String::new()));
    EngineHost::set_engine(SceneEngine::new());
    DataFolder::open("..\\DATA");
    if !DataConfig::startup("Liberty.ini", None, None) {
        return false;
    }
    let factions = NewCharacterOptions::with_the_database(|cell| cell.borrow().clone())
        .factions()
        .len();
    line(&lines, &format!("factions {factions}"));
    Timing::initialize();
    GameMode::set_multiplayer(true);
    LoginManager::create();
    let mut passed = false;
    if let Some(server) = find(port, name, list_server, &lines) {
        let result = Rc::new(RefCell::new(false));
        let (task_lines, task_result) = (lines.clone(), result.clone());
        let mut frames = 0u64;
        Modal::run(async move {
            let played = play(server, task_lines).await;
            *task_result.borrow_mut() = played;
        });
        while Modal::advance() {
            frames += 1;
            std::thread::sleep(Duration::from_millis(1));
        }
        println!("the session waited {frames} frames");
        passed = *result.borrow();
    }
    LoginManager::destroy();
    *out = lines.borrow().clone();
    passed
}
