#![cfg_attr(target_arch = "wasm32", allow(dead_code))]

mod announcement;
mod client_session;
mod connect_result;
mod connection;
mod connection_statistics;
mod discovery;
#[cfg(not(target_arch = "wasm32"))]
mod discovery_responder;
mod event_kind;
mod frame_codec;
mod frame_kind;
mod host_answer;
mod host_session;
mod i_connection_handler;
#[cfg(not(target_arch = "wasm32"))]
mod icmp;
mod list_server_client;
mod listed_server;
mod network_address;
mod network_application;
mod network_trace;
mod protocol;
mod release;
mod runtime;
mod server_finder;
mod server_query;
mod transport;
mod wire;

#[cfg(not(target_arch = "wasm32"))]
pub mod tls;

pub use announcement::Announcement;
pub use client_session::ClientSession;
pub use connect_result::ConnectResult;
pub use connection::Connection;
pub use connection_statistics::ConnectionStatistics;
pub use host_answer::HostAnswer;
pub use host_session::HostSession;
pub use i_connection_handler::{IClientHandler, IConnectionHandler};
pub use list_server_client::{ListServerClient, ListServerError, ListServerRequest};
pub use listed_server::ListedServer;
pub use network_address::{AddressFamily, NetworkAddress};
pub use network_application::NetworkApplication;
pub use protocol::Protocol;
pub use release::RELEASE;
pub use server_finder::ServerFinder;
pub use server_query::ServerQuery;

pub type Guid = uuid::Uuid;
