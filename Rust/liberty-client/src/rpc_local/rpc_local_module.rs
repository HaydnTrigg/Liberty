use crate::rpc_local::LocalClient;
use crate::rpc_local::LocalServerStub;
use crate::rpc_local::PacketQueue;
use liberty_game::network::PacketFactory;
use liberty_game::server::IServer;
use liberty_game::server::ServerModule;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static RPC_LOCAL_MODULE_CURRENT: RefCell<Option<Rc<RpcLocalModule>>> = const { RefCell::new(None) };
}

pub struct RpcLocalModule {
    pub this: Weak<Self>,
    pub client: Rc<LocalClient>,
    pub server_stub: Rc<LocalServerStub>,
    pub packet_factory: RefCell<Option<Rc<PacketFactory>>>,
    pub server_module: RefCell<Option<Rc<ServerModule>>>,
    pub server: RefCell<Option<Rc<dyn IServer>>>,
    pub queue: RefCell<Option<Rc<PacketQueue>>>,
}

impl RpcLocalModule {
    fn new() -> Rc<Self> {
        let module = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            client: LocalClient::new(),
            server_stub: LocalServerStub::new(),
            packet_factory: RefCell::new(None),
            server_module: RefCell::new(None),
            server: RefCell::new(None),
            queue: RefCell::new(None),
        });
        Self::set_current(Some(module.clone()));
        module
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn current() -> Rc<RpcLocalModule> {
        RPC_LOCAL_MODULE_CURRENT
            .with(|cell| cell.borrow().clone())
            .expect("The local transport is not loaded.")
    }
    fn set_current(value: Option<Rc<RpcLocalModule>>) {
        RPC_LOCAL_MODULE_CURRENT.with(|cell| *cell.borrow_mut() = value);
    }
    pub fn load() {
        let _ = Self::new();
    }
    pub fn unload() {
        let previous = RPC_LOCAL_MODULE_CURRENT.with(|cell| cell.borrow_mut().take());
        drop(previous);
    }
    pub fn get_connection() -> Option<Rc<PacketQueue>> {
        Self::current().queue.borrow().clone()
    }
}
