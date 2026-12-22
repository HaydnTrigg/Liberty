use std::cell::RefCell;
use std::rc::Rc;
use std::thread;
use std::time::{Duration, Instant};

use liberty_files::file_systems::FileSystem;
use liberty_network::{
    AddressFamily, ClientSession, ConnectResult, Connection, Guid, HostSession, IClientHandler,
    IConnectionHandler, ListServerClient, ListedServer, NetworkApplication, Protocol, ServerFinder,
};

struct Echo {
    connection: Connection,
}

impl IConnectionHandler for Echo {
    fn received(&mut self, message: &[u8]) {
        println!("host: received {} bytes, echoing", message.len());
        self.connection.send(message);
    }

    fn disconnected(&mut self) {
        println!("host: a client disconnected");
    }
}

fn host(arguments: &[String]) -> i32 {
    let port: u16 = arguments
        .first()
        .and_then(|text| text.parse().ok())
        .unwrap_or(Protocol::DEFAULT_PORT as u16);
    let web_socket_port: u16 = arguments
        .get(1)
        .and_then(|text| text.parse().ok())
        .unwrap_or(Protocol::DEFAULT_WEB_SOCKET_PORT as u16);
    let seconds: u64 = arguments
        .get(2)
        .and_then(|text| text.parse().ok())
        .unwrap_or(60);
    let list_server = arguments
        .get(3)
        .filter(|text| !text.is_empty() && *text != "-");
    let session = HostSession::new(
        NetworkApplication::APPLICATION_ID,
        Box::new(|connection: &Connection| {
            println!("host: accepted connection {connection:?}");
            Box::new(Echo {
                connection: connection.clone(),
            }) as Box<dyn IConnectionHandler>
        }),
    );
    session.set_max_players(4);
    session.set_web_socket_port(web_socket_port);
    if let (Some(chain), Some(key)) = (arguments.get(4), arguments.get(5)) {
        let (Ok(chain_pem), Ok(key_pem)) = (
            FileSystem::read_all_bytes(chain),
            FileSystem::read_all_bytes(key),
        ) else {
            println!("host: cannot read {chain} or {key}");
            return 1;
        };
        if !session.set_certificate(&chain_pem, &key_pem) {
            return 1;
        }
    }
    if !session.host(port) {
        return 1;
    }
    session.set_info(ListedServer {
        port: session.port(),
        name: "Rust test host".to_string(),
        description: "A HostSession of the network_test example".to_string(),
        max_players: session.max_players() as i32,
        allow_pvp: true,
        allow_new_players: true,
        version: 1,
        id: 7,
        key: "test".to_string(),
        web_socket_port: session.web_socket_port(),
        web_socket_secure: session.is_secure(),
        ..ListedServer::default()
    });
    let secret = Guid::new_v4();
    let listing = ListedServer {
        guid: secret,
        ..session.info()
    };
    let clients: Vec<ListServerClient> = list_server
        .map(|address| {
            [AddressFamily::InterNetwork, AddressFamily::InterNetworkV6]
                .into_iter()
                .filter_map(|family| ListServerClient::create(address, family))
                .collect()
        })
        .unwrap_or_default();
    for client in &clients {
        let family = if client.family() == AddressFamily::InterNetworkV6 {
            "IPv6"
        } else {
            "IPv4"
        };
        let request = client.announce(&listing);
        request.wait(Duration::from_secs(12));
        match request.take() {
            Some(Ok(announcement)) => println!(
                "host: listed over {family} on the list server {} as {}",
                client.address(),
                announcement.address
            ),
            Some(Err(error)) => println!(
                "host: cannot announce over {family} to {}: {error}",
                client.address()
            ),
            None => println!("host: announcing over {family} timed out"),
        }
    }
    println!(
        "host: ready on TCP {} and WebSocket {} (secure {})",
        session.port(),
        session.web_socket_port(),
        session.is_secure()
    );
    let end = Instant::now() + Duration::from_secs(seconds);
    while Instant::now() < end {
        session.poll();
        thread::sleep(Duration::from_millis(10));
    }
    for client in &clients {
        let request = client.withdraw(secret);
        request.wait(Duration::from_secs(2));
        println!(
            "host: withdrew from {} ({:?})",
            client.address(),
            request.take()
        );
    }
    session.dispose();
    0
}

#[derive(Default)]
struct Progress {
    connected: Option<ConnectResult>,
    echoes: usize,
    echoed: bool,
    disconnected: bool,
}

struct Client(Rc<RefCell<Progress>>);

impl IConnectionHandler for Client {
    fn received(&mut self, message: &[u8]) {
        let mut progress = self.0.borrow_mut();
        progress.echoes += 1;
        if message.len() > 64 {
            let intact = message
                .iter()
                .enumerate()
                .all(|(index, &byte)| byte == (index % 251) as u8);
            println!("client: received {} bytes (intact {intact})", message.len());
            progress.echoed = progress.echoes == 2 && intact;
        } else {
            println!(
                "client: received {} bytes: {}",
                message.len(),
                String::from_utf8_lossy(message)
            );
        }
    }

    fn disconnected(&mut self) {
        println!("client: disconnected");
        self.0.borrow_mut().disconnected = true;
    }
}

impl IClientHandler for Client {
    fn connected(&mut self, result: ConnectResult) {
        println!("client: connected {result}");
        self.0.borrow_mut().connected = Some(result);
    }
}

fn client(arguments: &[String]) -> i32 {
    let hosts: Vec<&str> = arguments
        .first()
        .map(|text| text.split('|').collect())
        .unwrap_or_default();
    let ports: Vec<u16> = arguments
        .get(1)
        .map(|text| {
            text.split(',')
                .filter_map(|port| port.parse().ok())
                .collect()
        })
        .unwrap_or_default();
    let password = arguments.get(2).map(String::as_str).unwrap_or("");
    let hold: u64 = arguments
        .get(3)
        .and_then(|text| text.parse().ok())
        .unwrap_or(0);
    let session = ClientSession::new(NetworkApplication::APPLICATION_ID);
    let progress = Rc::new(RefCell::new(Progress::default()));
    let mut handler = Client(progress.clone());
    if !session.connect(&hosts, &ports, password, 0) {
        println!("client: connect refused to start");
        return 1;
    }
    let start = Instant::now();
    let mut sent = false;
    let mut pinged = 0;
    while start.elapsed() < Duration::from_secs(10) {
        session.poll(&mut handler);
        let state = progress.borrow();
        if state.disconnected {
            println!("client: disconnected early");
            return 4;
        }
        match state.connected {
            Some(ConnectResult::Ok) => {}
            Some(_) => return 2,
            None => {
                drop(state);
                thread::sleep(Duration::from_millis(10));
                continue;
            }
        }
        if !sent {
            let large: Vec<u8> = (0..200_000).map(|index| (index % 251) as u8).collect();
            sent = session.send(b"hello from the Rust client") && session.send(&large);
        }
        let delay = session.ping_delay();
        if state.echoed && delay > 0 && pinged == 0 {
            pinged = delay;
            println!("client: ping delay {delay} ms");
        }
        if state.echoed && pinged > 0 {
            drop(state);
            if hold > 0 {
                println!("client: holding the idle connection for {hold} seconds");
                let held = Instant::now();
                while held.elapsed() < Duration::from_secs(hold) {
                    session.poll(&mut handler);
                    if progress.borrow().disconnected {
                        println!(
                            "client: lost the connection after {} seconds",
                            held.elapsed().as_secs()
                        );
                        return 4;
                    }
                    thread::sleep(Duration::from_millis(10));
                }
                println!(
                    "client: still connected, ping delay {} ms",
                    session.ping_delay()
                );
            }
            session.close();
            println!("client: ok");
            return 0;
        }
        drop(state);
        thread::sleep(Duration::from_millis(10));
    }
    println!(
        "client: timed out (echoed {}, ping {})",
        progress.borrow().echoed,
        session.ping_delay()
    );
    3
}

fn find(arguments: &[String]) -> i32 {
    let finder = ServerFinder::new(NetworkApplication::APPLICATION_ID);
    if let (Some(host), Some(port)) = (
        arguments.first(),
        arguments.get(1).and_then(|text| text.parse::<u16>().ok()),
    ) {
        println!(
            "find: enumerate {host} {port}: {}",
            finder.enumerate_host(host, port, 2)
        );
    }
    println!("find: enumerate LAN: {}", finder.enumerate_lan());
    let start = Instant::now();
    let mut found = 0;
    while start.elapsed() < Duration::from_secs(4) {
        finder.poll(&mut |answer| {
            found += 1;
            println!(
                "find: {} lan {} ping {} {:?}",
                answer.address, answer.is_lan, answer.round_trip, answer.server
            );
        });
        thread::sleep(Duration::from_millis(10));
    }
    if found > 0 { 0 } else { 1 }
}

fn list(arguments: &[String]) -> i32 {
    let family = match arguments.get(1).map(String::as_str) {
        Some("ipv4") => AddressFamily::InterNetwork,
        Some("ipv6") => AddressFamily::InterNetworkV6,
        _ => AddressFamily::Unspecified,
    };
    let Some(client) = arguments
        .first()
        .and_then(|address| ListServerClient::create(address, family))
    else {
        println!("list: not a list server address");
        return 1;
    };
    let request = client.fetch();
    request.wait(Duration::from_secs(12));
    match request.take() {
        Some(Ok(servers)) => {
            println!("list: {} servers from {}", servers.len(), client.address());
            for server in servers {
                println!("list: {server:?}");
            }
            0
        }
        Some(Err(error)) => {
            println!("list: {error}");
            1
        }
        None => 1,
    }
}

pub fn main() {
    let arguments: Vec<String> = std::env::args().skip(1).collect();
    let rest = arguments.get(1..).unwrap_or_default();
    let code = match arguments.first().map(String::as_str) {
        Some("host") => host(rest),
        Some("client") => client(rest),
        Some("find") => find(rest),
        Some("list") => list(rest),
        _ => {
            println!(
                "network_test host <port> <websocket port> <seconds> [list server|-] [certificate key]"
            );
            println!("network_test client <host|host> <port,port> [password] [hold seconds]");
            println!("network_test find <host> <port>");
            println!("network_test list <address> [ipv4|ipv6]");
            1
        }
    };
    std::process::exit(code);
}
