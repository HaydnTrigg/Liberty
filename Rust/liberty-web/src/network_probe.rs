use std::cell::RefCell;
use std::rc::Rc;

use liberty_network::{
    AddressFamily, ClientSession, ConnectResult, IClientHandler, IConnectionHandler,
    ListServerClient, NetworkApplication, ServerFinder, ServerQuery,
};
use wasm_bindgen::JsCast;
use web_sys::WorkerGlobalScope;

use crate::client_probe;
use crate::page::report;

#[derive(Default)]
struct Progress {
    connected: Option<ConnectResult>,
    echo: Option<String>,
    disconnected: bool,
}

struct Probe(Rc<RefCell<Progress>>);

impl IConnectionHandler for Probe {
    fn received(&mut self, message: &[u8]) {
        self.0.borrow_mut().echo = Some(String::from_utf8_lossy(message).into_owned());
    }

    fn disconnected(&mut self) {
        self.0.borrow_mut().disconnected = true;
    }
}

impl IClientHandler for Probe {
    fn connected(&mut self, result: ConnectResult) {
        self.0.borrow_mut().connected = Some(result);
    }
}

pub async fn sleep(milliseconds: i32) {
    let promise = js_sys::Promise::new(&mut |resolve, _| {
        let scope: WorkerGlobalScope = js_sys::global().unchecked_into();
        let _ = scope.set_timeout_with_callback_and_timeout_and_arguments_0(&resolve, milliseconds);
    });
    let _ = wasm_bindgen_futures::JsFuture::from(promise).await;
}

pub fn start(server: String, list: Option<String>) {
    wasm_bindgen_futures::spawn_local(async move {
        let passed = match server.strip_prefix("client://") {
            Some(server) => client_probe::run(server, list.as_deref()).await,
            None => run(&server, list.as_deref()).await,
        };
        report(&if passed {
            "network ok".to_string()
        } else {
            "network failed".to_string()
        });
    });
}

async fn run(server: &str, list: Option<&str>) -> bool {
    if let Some(list) = list {
        let Some(client) = ListServerClient::create(list, AddressFamily::Unspecified) else {
            report("list: not a list server address");
            return false;
        };
        let request = client.fetch();
        while !request.is_completed() {
            sleep(20).await;
        }
        match request.take() {
            Some(Ok(servers)) => {
                let described: Vec<String> = servers
                    .iter()
                    .map(|server| {
                        format!(
                            "{} {} ipv4 {} ipv6 {} port {} websocket {} secure {}",
                            server.guid,
                            server.name,
                            server.ipv4,
                            server.ipv6,
                            server.port,
                            server.web_socket_port,
                            server.web_socket_secure
                        )
                    })
                    .collect();
                report(&format!(
                    "list: {} servers [{}]",
                    servers.len(),
                    described.join("; ")
                ));
            }
            Some(Err(error)) => {
                report(&format!("list: {error}"));
                return false;
            }
            None => return false,
        }
    }

    let Some((host, port)) = server.rsplit_once(':') else {
        report("server: expected ws://host:port");
        return false;
    };
    let Ok(port) = port.trim_end_matches('/').parse::<u16>() else {
        report("server: expected ws://host:port");
        return false;
    };

    let finder = ServerFinder::new(NetworkApplication::APPLICATION_ID);
    report(&format!("lan enumeration: {}", finder.enumerate_lan()));
    let query = ServerQuery::start(&[host.to_string()], port, false);
    for _ in 0..200 {
        if query.is_completed() {
            break;
        }
        sleep(20).await;
    }
    let answer = match query.take() {
        Some(Ok(answer)) => answer,
        Some(Err(error)) => {
            report(&format!("query: {error}"));
            return false;
        }
        None => {
            report("query: no answer");
            return false;
        }
    };
    report(&format!(
        "query: {} at {} ping {} ms {:?}",
        answer.server.name, answer.address, answer.round_trip, answer.server
    ));

    let session = ClientSession::new(NetworkApplication::APPLICATION_ID);
    let progress = Rc::new(RefCell::new(Progress::default()));
    let mut handler = Probe(progress.clone());
    if !session.connect(&[host], &[port], "", 0) {
        report("connect: refused to start");
        return false;
    }
    let mut sent = false;
    let mut reported_echo = false;
    for _ in 0..1000 {
        session.poll(&mut handler);
        {
            let state = progress.borrow();
            match state.connected {
                None => {}
                Some(ConnectResult::Ok) if !sent => {
                    report("connect: Ok");
                    sent = session.send(b"hello from the browser");
                }
                Some(ConnectResult::Ok) => {}
                Some(result) => {
                    report(&format!("connect: {result}"));
                    return false;
                }
            }
            if state.disconnected {
                report("disconnected early");
                return false;
            }
            if let Some(echo) = &state.echo
                && !reported_echo
            {
                report(&format!("echo: {echo}"));
                reported_echo = true;
            }
            let delay = session.ping_delay();
            if reported_echo && delay > 0 {
                report(&format!("ping: {delay} ms"));
                drop(state);
                session.close();
                return true;
            }
        }
        sleep(10).await;
    }
    report("timed out");
    false
}
