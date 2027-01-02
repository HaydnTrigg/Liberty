use crate::remote_server::RemoteGameServer;
use liberty_game::network::PacketFactory;
use liberty_game::server::IChatClient;
use liberty_game::server::IClient;
use liberty_network::ConnectResult;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static REMOTE_SERVER_MODULE_CURRENT: RefCell<Option<Rc<RemoteServerModule>>> = const { RefCell::new(None) };
}

pub struct RemoteServerModule {
    pub this: Weak<Self>,
    pub handle_connect_error: Rc<dyn Fn(ConnectResult)>,
    pub packet_factory: RefCell<Option<Rc<PacketFactory>>>,
    pub server: Rc<RemoteGameServer>,
}

impl RemoteServerModule {
    fn new(
        exe_client: Option<Rc<dyn IClient>>,
        exe_chat_client: Option<Rc<dyn IChatClient>>,
        handle_connect_error: Rc<dyn Fn(ConnectResult)>,
    ) -> Rc<Self> {
        let module = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            handle_connect_error,
            packet_factory: RefCell::new(None),
            server: RemoteGameServer::new(),
        });
        Self::set_current(Some(module.clone()));
        *module.server.base.game_client.borrow_mut() = exe_client;
        *module.server.base.game_chat_client.borrow_mut() = exe_chat_client;
        module
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn current() -> Rc<RemoteServerModule> {
        Self::loaded().expect("The remote transport is not loaded.")
    }
    pub fn loaded() -> Option<Rc<RemoteServerModule>> {
        REMOTE_SERVER_MODULE_CURRENT.with(|cell| cell.borrow().clone())
    }
    fn set_current(value: Option<Rc<RemoteServerModule>>) {
        REMOTE_SERVER_MODULE_CURRENT.with(|cell| *cell.borrow_mut() = value);
    }
    pub fn load(
        exe_client: Option<Rc<dyn IClient>>,
        exe_chat_client: Option<Rc<dyn IChatClient>>,
        handle_connect_error: Rc<dyn Fn(ConnectResult)>,
    ) {
        let _ = Self::new(exe_client, exe_chat_client, handle_connect_error);
    }
    pub fn unload() {
        let previous = REMOTE_SERVER_MODULE_CURRENT.with(|cell| cell.borrow_mut().take());
        drop(previous);
    }
}
