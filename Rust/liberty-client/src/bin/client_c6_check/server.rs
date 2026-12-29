use crate::trade_state;
use liberty_client::ClientMain;
use liberty_client::GameClient;
use liberty_client::bases::LocationController;
use liberty_client::network::ServerConnect;
use liberty_client::remote_server::RemotePacket;
use liberty_client::remote_server::RemoteServerModule;
use liberty_game::common::BaseId;
use liberty_game::network::PacketType;
use liberty_game::server::ServerStartupInfo;
use liberty_game::server::SessionSettings;
use std::cell::RefCell;
use std::fmt::Write;
use std::rc::Rc;

pub fn connect(out: &Rc<RefCell<String>>) {
    ServerConnect::connect(Some("RemoteServer.dll"));
    let recorder = out.clone();
    *RemoteServerModule::current()
        .server
        .packet_hook
        .borrow_mut() = Some(Rc::new(move |direction, packet| {
        if direction == RemotePacket::Sent {
            record(&recorder, packet);
        }
        true
    }));
    ClientMain::set_server(ServerConnect::server());
    ClientMain::with_chat_server(|server| *server.borrow_mut() = ServerConnect::chat_server());
    let startup = ServerStartupInfo::new();
    *startup.client.borrow_mut() = Some(GameClient::instance());
    *startup.chat_client.borrow_mut() = Some(GameClient::instance());
    startup.session.set(SessionSettings {
        max_players: 1,
        ..SessionSettings::DEDICATED_SERVER
    });
    assert!(ClientMain::server().startup(&startup), "the server starts");
}

fn record(out: &Rc<RefCell<String>>, packet: &[u8]) {
    let header = u16::from_le_bytes([packet[0], packet[1]]) as u32;
    let kind = ((header >> 8) << 16) | (header & 0xFF);
    let hex: String = packet[2..]
        .iter()
        .map(|byte| format!("{byte:02x}"))
        .collect();
    let _ = writeln!(out.borrow_mut(), "sent {kind:06x} {hex}");
    trade_state::answer(PacketType(kind));
    if PacketType(kind) == PacketType::RequestBaseInfo && hex.len() > 8 && !hex.ends_with("00") {
        let base = BaseId {
            value: u32::from_le_bytes([packet[2], packet[3], packet[4], packet[5]]),
        };
        LocationController::instance().complete_mission_computer_list(base);
        LocationController::instance().complete_news_broadcast_list(base);
    }
}
