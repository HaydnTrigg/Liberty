#[cfg(target_arch = "wasm32")]
mod browser_web_socket;
#[cfg(not(target_arch = "wasm32"))]
mod tcp;
#[cfg(not(target_arch = "wasm32"))]
mod web_socket;

use std::fmt;
use std::io;

#[cfg(target_arch = "wasm32")]
pub(crate) use browser_web_socket::connect_web_socket;
#[cfg(not(target_arch = "wasm32"))]
pub(crate) use tcp::tcp;
#[cfg(not(target_arch = "wasm32"))]
pub(crate) use web_socket::accept_web_socket;

use crate::frame_kind::FrameKind;
use crate::runtime::{BoxFuture, MaybeSend};

#[derive(Debug)]
pub(crate) enum NetError {
    Io(io::Error),
    InvalidData(String),
    Cancelled,
}

impl From<io::Error> for NetError {
    fn from(error: io::Error) -> NetError {
        NetError::Io(error)
    }
}

impl fmt::Display for NetError {
    fn fmt(&self, formatter: &mut fmt::Formatter<'_>) -> fmt::Result {
        match self {
            NetError::Io(error) => write!(formatter, "{error}"),
            NetError::InvalidData(message) => formatter.write_str(message),
            NetError::Cancelled => formatter.write_str("The operation was canceled."),
        }
    }
}

pub(crate) trait FrameReader: MaybeSend {
    fn read_frame(&mut self) -> BoxFuture<'_, Result<(FrameKind, Vec<u8>), NetError>>;
}

pub(crate) trait FrameWriter: MaybeSend {
    fn write(&mut self, frame: Vec<u8>) -> BoxFuture<'_, Result<(), NetError>>;

    fn shutdown_send(&mut self) -> BoxFuture<'_, ()>;
}

pub(crate) struct Transport {
    pub reader: Box<dyn FrameReader>,
    pub writer: Box<dyn FrameWriter>,
    pub peer: String,
}
