use std::cell::{Cell, RefCell};
use std::rc::Rc;

use liberty_client::network::ServerConnect;
use liberty_client::remote_server::{RemotePacket, RemoteServerModule};
use liberty_client::{ClientMain, GameClient, LoginManager, Modal, ServerInfo, WaitResult};
use liberty_game::common::{GameMode, Timing};
use liberty_game::network::PacketType;
use liberty_game::server::ServerStartupInfo;
use liberty_game::server::SessionSettings;

use crate::network_probe::sleep;
use crate::page::report;

pub async fn run(server: &str, list: Option<&str>) -> bool {
    Timing::initialize();
    GameMode::set_multiplayer(true);
    LoginManager::create();
    LoginManager::set_use_internet(list.is_some());
    LoginManager::with_list_server_address(|cell| {
        *cell.borrow_mut() = list.unwrap_or("").to_string()
    });
    let manager = LoginManager::instance();
    if list.is_none() {
        manager.add_server_address(Some(server));
    }
    manager.refresh_server_lists();
    let mut found = None;
    for _ in 0..500 {
        manager.update_server_lists();
        found = manager
            .servers
            .borrow()
            .iter()
            .find(|server| server.ping.get() < ServerInfo::PING_NOT_ASKED)
            .cloned();
        if found.is_some() {
            break;
        }
        sleep(20).await;
    }
    let Some(found) = found else {
        report("client: no server found");
        return false;
    };
    report(&format!(
        "client: found {} \"{}\" at {} port {} websocket {} secure {} players {}/{}",
        found.name.borrow(),
        found.description.borrow(),
        found.address.borrow(),
        found.port.get(),
        found.web_socket_port.get(),
        found.web_socket_secure.get(),
        found.players.get(),
        found.max_players.get()
    ));

    manager.set_server(Some(&found));
    ServerConnect::connect(Some("RemoteServer.dll"));
    let packets = Rc::new(Cell::new(0));
    let counter = packets.clone();
    *RemoteServerModule::current()
        .server
        .packet_hook
        .borrow_mut() = Some(Rc::new(move |direction, packet| {
        if direction == RemotePacket::Received {
            counter.set(counter.get() + 1);
        }
        let kind = u16::from_le_bytes([packet[0], packet[1]]) as u32;
        let kind = PacketType(((kind >> 8) << 16) | (kind & 0xFF));
        [
            PacketType::ConnectResponse,
            PacketType::LoginResponse,
            PacketType::CharacterInfo,
        ]
        .contains(&kind)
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
        report("client: the remote server module did not start");
        return false;
    }

    let result = Rc::new(RefCell::new(None));
    let outcome = result.clone();
    Modal::run(async move {
        *outcome.borrow_mut() = Some(log_in().await);
    });
    let mut frames = 0;
    while Modal::advance() {
        frames += 1;
        sleep(16).await;
    }
    ClientMain::server().shutdown();
    ServerConnect::disconnect();
    ClientMain::set_server(None);
    LoginManager::destroy();
    report(&format!(
        "client: waited {frames} frames, received {} packets",
        packets.get()
    ));
    result.borrow().unwrap_or(false)
}

async fn log_in() -> bool {
    let manager = LoginManager::instance();
    let joined = manager.join_server(true).await;
    report(&format!("client: join {}", joined.0));
    if joined != WaitResult::Received {
        return false;
    }
    *manager.account_name.borrow_mut() = "LibertyBrowserTest".to_string();
    manager.new_player.set(true);
    let logged_in = manager.login().await;
    report(&format!(
        "client: login {} ({:?})",
        logged_in.0,
        manager.login_response.get()
    ));
    if logged_in != WaitResult::Received {
        return false;
    }
    let characters = manager.request_characters().await;
    report(&format!(
        "client: characters {} ({})",
        characters.0,
        manager.get_character_count()
    ));
    characters == WaitResult::Received
}
