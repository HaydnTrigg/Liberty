use crate::GameClient;
use crate::ListServer;
use crate::remote_server::RemoteServerModule;
use crate::rpc_local::RpcLocalModule;
use liberty_game::server::Controllers;
use liberty_game::server::IChatServer;
use liberty_game::server::IServer;
use liberty_game::server::ServerModule;
use liberty_platform::Log;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static SERVER_CONNECT_UNLOAD_MODULE: RefCell<Option<Rc<dyn Fn()>>> = RefCell::new(Default::default());
    static SERVER_CONNECT_SERVER: RefCell<Option<Rc<dyn IServer>>> = RefCell::new(Default::default());
    static SERVER_CONNECT_CHAT_SERVER: RefCell<Option<Rc<dyn IChatServer>>> = RefCell::new(Default::default());
}

pub struct ServerConnect;

impl ServerConnect {
    pub fn with_unload_module<R>(f: impl FnOnce(&RefCell<Option<Rc<dyn Fn()>>>) -> R) -> R {
        SERVER_CONNECT_UNLOAD_MODULE.with(f)
    }
    pub fn connect(dll: Option<&str>) {
        if Controllers::is_module(dll, "RPCLocal") {
            RpcLocalModule::load();
            let stub = RpcLocalModule::current().server_stub.clone();
            Self::set_server(Some(stub.clone()));
            Self::set_chat_server(Some(stub));
            Self::with_unload_module(|cell| {
                *cell.borrow_mut() = Some(Rc::new(RpcLocalModule::unload))
            });
        } else if Controllers::is_module(dll, "RemoteServer") {
            let client = GameClient::instance();
            RemoteServerModule::load(
                Some(client.clone()),
                Some(client),
                Rc::new(ListServer::handle_connect_error),
            );
            let server = RemoteServerModule::current().server.clone();
            Self::set_server(Some(server.clone()));
            Self::set_chat_server(Some(server));
            Self::with_unload_module(|cell| {
                *cell.borrow_mut() = Some(Rc::new(RemoteServerModule::unload))
            });
        } else if Controllers::is_module(dll, "Server") {
            let module = ServerModule::load();
            Self::set_server(Some(module.server.clone()));
            Self::set_chat_server(Some(module.server.clone()));
            Self::with_unload_module(|cell| {
                *cell.borrow_mut() = Some(Rc::new(move || module.free()))
            });
        } else {
            Log::error(&format!(
                "ServerConnect.Connect: unknown server module ({})",
                dll.unwrap_or("")
            ));
        }
    }
    pub fn disconnect() {
        let unload = Self::with_unload_module(|cell| cell.borrow().clone());
        if let Some(unload) = unload {
            unload();
            Self::with_unload_module(|cell| *cell.borrow_mut() = None);
            Self::set_chat_server(None);
            Self::set_server(None);
        }
    }
    pub fn server() -> Option<Rc<dyn IServer>> {
        SERVER_CONNECT_SERVER.with(|cell| cell.borrow().clone())
    }
    pub fn set_server(value: Option<Rc<dyn IServer>>) {
        SERVER_CONNECT_SERVER.with(|cell| *cell.borrow_mut() = value);
    }
    pub fn chat_server() -> Option<Rc<dyn IChatServer>> {
        SERVER_CONNECT_CHAT_SERVER.with(|cell| cell.borrow().clone())
    }
    pub fn set_chat_server(value: Option<Rc<dyn IChatServer>>) {
        SERVER_CONNECT_CHAT_SERVER.with(|cell| *cell.borrow_mut() = value);
    }
}
