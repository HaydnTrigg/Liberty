use liberty_client::remote_server::PacketHook;
use std::cell::{Cell, RefCell};
use std::rc::Rc;
use std::time::Duration;

use liberty_client::network::ServerConnect;
use liberty_client::{ClientMain, GameClient, LoginManager, Modal, ModalDialog, ServerInfo};
use liberty_game::common::{GameMode, Timing};
use liberty_game::server::ServerStartupInfo;

thread_local! {
    static STEPS: RefCell<Vec<String>> = const { RefCell::new(Vec::new()) };
}

fn step(text: &str) {
    STEPS.with(|steps| steps.borrow_mut().push(text.to_string()));
}

fn take() -> String {
    STEPS
        .with(|steps| std::mem::take(&mut *steps.borrow_mut()))
        .join(" ")
}

fn dialog() -> ModalDialog {
    ModalDialog::open(|| step("open"), || step("close"))
}

fn expect(name: &str, wanted: &str, out: &mut String) -> bool {
    let steps = take();
    let passed = steps == wanted;
    out.push_str(&format!(
        "{name}: {} [{steps}]\n",
        if passed { "ok" } else { "WRONG" }
    ));
    passed
}

pub fn modal(out: &mut String) -> bool {
    let mut passed = true;
    Modal::run(async { step("at-once") });
    step(if Modal::is_running() {
        "running"
    } else {
        "idle"
    });
    passed &= expect("a task without a wait ends inside run", "at-once idle", out);

    Modal::run(async {
        step("a");
        Modal::next_frame().await;
        step("b");
    });
    step("caller");
    step(&format!("advance-{}", Modal::advance()));
    passed &= expect(
        "run returns at the first wait",
        "a caller b advance-false",
        out,
    );

    Modal::run(async {
        step("frame");
        Modal::run(async {
            step("handler");
            Modal::next_frame().await;
            Modal::next_frame().await;
            step("handler-end");
        });
        Modal::settle().await;
        step("rest");
    });
    let mut frames = 0;
    while Modal::advance() {
        frames += 1;
    }
    step(&format!("frames-{frames}"));
    passed &= expect(
        "settle waits for a nested task",
        "frame handler handler-end rest frames-1",
        out,
    );

    Modal::run(async {
        let _dialog = dialog();
        Modal::run(async {
            let _dialog = dialog();
            Modal::next_frame().await;
            step("never");
        });
        Modal::next_frame().await;
        step("never");
    });
    Modal::clear();
    step(if Modal::is_running() {
        "running"
    } else {
        "idle"
    });
    passed &= expect(
        "clear closes the dialogs of every task",
        "open open close close idle",
        out,
    );
    passed
}

pub fn refusals(port: u32, dead_port: u32, out: &mut String) -> bool {
    Timing::initialize();
    GameMode::set_multiplayer(true);
    LoginManager::create();
    let results: Rc<RefCell<Vec<i32>>> = Rc::new(RefCell::new(Vec::new()));
    for (join_port, password) in [
        (port, "wrong"),
        (port, ""),
        (dead_port, ""),
        (port, "secret"),
    ] {
        let server = ServerInfo::new();
        server.set_address("127.0.0.1".to_string());
        server.port.set(join_port);
        server.valid.set(true);
        let manager = LoginManager::instance();
        manager.set_server(Some(&server));
        *manager.server_password.borrow_mut() = password.to_string();
        ServerConnect::connect(Some("RemoteServer.dll"));
        ClientMain::set_server(ServerConnect::server());
        let startup = ServerStartupInfo::new();
        *startup.client.borrow_mut() = Some(GameClient::instance());
        ClientMain::server().startup(&startup);
        let hook: PacketHook = Rc::new(|_, packet: &[u8]| packet[0] == 1);
        *liberty_client::remote_server::RemoteServerModule::current()
            .server
            .packet_hook
            .borrow_mut() = Some(hook);
        let ended = Rc::new(Cell::new(false));
        let (task_results, task_ended) = (results.clone(), ended.clone());
        Modal::run(async move {
            let joined = LoginManager::instance().join_server(false).await;
            task_results.borrow_mut().push(joined.0);
            task_ended.set(true);
        });
        while Modal::advance() {
            std::thread::sleep(Duration::from_millis(1));
        }
        out.push_str(&format!(
            "password \"{password}\" dead {}: {}\n",
            join_port == dead_port,
            results.borrow().last().copied().unwrap_or(-1)
        ));
        LoginManager::instance().client_id_received.set(false);
        ClientMain::server().shutdown();
        ServerConnect::disconnect();
        ClientMain::set_server(None);
    }
    LoginManager::destroy();
    *results.borrow() == [5, 5, 4, 1]
}
