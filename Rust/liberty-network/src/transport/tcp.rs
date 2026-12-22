use tokio::io::AsyncWriteExt;
use tokio::net::TcpStream;
use tokio::net::tcp::{OwnedReadHalf, OwnedWriteHalf};

use super::{FrameReader, FrameWriter, NetError, Transport};
use crate::Protocol;
use crate::frame_codec::FrameCodec;
use crate::frame_kind::FrameKind;
use crate::runtime::BoxFuture;

struct TcpReader(OwnedReadHalf);

struct TcpWriter(OwnedWriteHalf);

impl FrameReader for TcpReader {
    fn read_frame(&mut self) -> BoxFuture<'_, Result<(FrameKind, Vec<u8>), NetError>> {
        Box::pin(FrameCodec::read_async(&mut self.0))
    }
}

impl FrameWriter for TcpWriter {
    fn write(&mut self, frame: Vec<u8>) -> BoxFuture<'_, Result<(), NetError>> {
        Box::pin(async move { Ok(self.0.write_all(&frame).await?) })
    }

    fn shutdown_send(&mut self) -> BoxFuture<'_, ()> {
        Box::pin(async move {
            let _ = self.0.shutdown().await;
        })
    }
}

pub(crate) fn tcp(stream: TcpStream) -> Transport {
    let _ = stream.set_nodelay(true);
    let _ =
        socket2::SockRef::from(&stream).set_send_buffer_size(Protocol::SEND_BUFFER_SIZE as usize);
    let peer = stream
        .peer_addr()
        .map(|address| address.to_string())
        .unwrap_or_default();
    let (read, write) = stream.into_split();
    Transport {
        reader: Box::new(TcpReader(read)),
        writer: Box::new(TcpWriter(write)),
        peer,
    }
}
