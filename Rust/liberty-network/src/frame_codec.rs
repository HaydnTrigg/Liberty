use std::io::{Read, Write};

use flate2::Compression;
use flate2::read::ZlibDecoder;
use flate2::write::ZlibEncoder;

use crate::frame_kind::FrameKind;
use crate::transport::NetError;
use crate::wire::Wire;
use crate::{Guid, Protocol};

#[derive(Clone, PartialEq, Eq, Debug)]
pub(crate) struct Hello {
    pub version: u16,
    pub application: Guid,
    pub password: String,
}

impl Hello {
    pub fn none() -> Hello {
        Hello {
            version: 0,
            application: Guid::nil(),
            password: String::new(),
        }
    }
}

const INFLATE_BUFFER_SIZE: usize = 16 << 10;

pub(crate) struct FrameCodec;

impl FrameCodec {
    pub fn frame(kind: FrameKind, body: &[u8]) -> Vec<u8> {
        let mut frame = vec![0u8; Protocol::FRAME_HEADER_SIZE as usize + body.len()];
        frame[..4].copy_from_slice(&(body.len() as u32 + 1).to_le_bytes());
        frame[Protocol::FRAME_KIND_OFFSET as usize] = kind.0;
        frame[Protocol::FRAME_HEADER_SIZE as usize..].copy_from_slice(body);
        frame
    }

    pub fn frame_empty(kind: FrameKind) -> Vec<u8> {
        Self::frame(kind, &[])
    }

    pub fn frame_byte(kind: FrameKind, value: u8) -> Vec<u8> {
        Self::frame(kind, &[value])
    }

    pub fn frame_number(kind: FrameKind, value: u32) -> Vec<u8> {
        Self::frame(kind, &value.to_le_bytes())
    }

    fn check_length(length: u32) -> Result<(), NetError> {
        if length < 1 || length > Protocol::MAX_FRAME_SIZE as u32 {
            return Err(NetError::InvalidData(format!("a frame of {length} bytes")));
        }
        Ok(())
    }

    #[cfg(not(target_arch = "wasm32"))]
    pub async fn read_async(
        stream: &mut (impl tokio::io::AsyncRead + Unpin),
    ) -> Result<(FrameKind, Vec<u8>), NetError> {
        use tokio::io::AsyncReadExt;
        let mut header = [0u8; Protocol::FRAME_HEADER_SIZE as usize];
        stream.read_exact(&mut header).await?;
        let length = u32::from_le_bytes([header[0], header[1], header[2], header[3]]);
        Self::check_length(length)?;
        let mut body = vec![0u8; length as usize - 1];
        stream.read_exact(&mut body).await?;
        Ok((
            FrameKind(header[Protocol::FRAME_KIND_OFFSET as usize]),
            body,
        ))
    }

    pub fn read_message(message: &[u8]) -> Result<(FrameKind, Vec<u8>), NetError> {
        if message.len() < Protocol::FRAME_HEADER_SIZE as usize {
            return Err(NetError::InvalidData(format!(
                "a message of {} bytes",
                message.len()
            )));
        }
        let length = u32::from_le_bytes([message[0], message[1], message[2], message[3]]);
        Self::check_length(length)?;
        if length as usize != message.len() - size_of::<u32>() {
            return Err(NetError::InvalidData(format!(
                "a message of {} bytes carrying a frame of {length} bytes",
                message.len()
            )));
        }
        Ok((
            FrameKind(message[Protocol::FRAME_KIND_OFFSET as usize]),
            message[Protocol::FRAME_HEADER_SIZE as usize..].to_vec(),
        ))
    }

    pub fn read_number(body: &[u8]) -> u32 {
        if body.len() >= size_of::<u32>() {
            u32::from_le_bytes([body[0], body[1], body[2], body[3]])
        } else {
            0
        }
    }

    pub fn write_hello(hello: &Hello) -> Vec<u8> {
        Self::frame(
            FrameKind::Hello,
            &Wire::write(|writer| {
                writer.write_u16(hello.version);
                writer.write_guid(hello.application);
                writer.write_string(&hello.password);
            }),
        )
    }

    pub fn read_hello(body: &[u8]) -> Hello {
        Wire::read(body, Hello::none(), |reader| {
            let version = reader.read_u16()?;
            let application = reader.read_guid()?;
            let password = if version == Protocol::VERSION {
                reader.read_string()?
            } else {
                String::new()
            };
            Ok(Hello {
                version,
                application,
                password,
            })
        })
    }

    pub fn batch(messages: &[Vec<u8>]) -> Vec<u8> {
        let mut content_size = 0usize;
        for message in messages {
            content_size += size_of::<u32>() + message.len();
        }
        let mut content = Vec::with_capacity(content_size);
        for message in messages {
            content.extend_from_slice(&(message.len() as u32).to_le_bytes());
            content.extend_from_slice(message);
        }

        if content_size >= Protocol::COMPRESS_MINIMUM as usize {
            let mut packed = vec![Protocol::COMPRESSED_BATCH];
            let mut compressor = ZlibEncoder::new(&mut packed, Compression::default());
            if compressor.write_all(&content).is_ok()
                && compressor.finish().is_ok()
                && packed.len() - 1 < content_size
            {
                return Self::frame(FrameKind::Batch, &packed);
            }
        }

        let mut body = vec![0u8; 1 + content_size];
        body[1..].copy_from_slice(&content);
        Self::frame(FrameKind::Batch, &body)
    }

    pub fn read_batch(body: &[u8]) -> Result<Vec<Vec<u8>>, NetError> {
        if body.is_empty() {
            return Err(NetError::InvalidData("an empty batch".to_string()));
        }
        let inflated;
        let mut content: &[u8] = if body[0] & Protocol::COMPRESSED_BATCH != 0 {
            inflated = Self::inflate(body)?;
            &inflated
        } else {
            &body[1..]
        };

        let mut messages = Vec::new();
        while !content.is_empty() {
            if content.len() < size_of::<u32>() {
                return Err(NetError::InvalidData(
                    "a batch cut off in a message's size".to_string(),
                ));
            }
            let size = u32::from_le_bytes([content[0], content[1], content[2], content[3]]);
            content = &content[size_of::<u32>()..];
            if size > content.len() as u32 {
                return Err(NetError::InvalidData(
                    "a batch cut off in a message".to_string(),
                ));
            }
            messages.push(content[..size as usize].to_vec());
            content = &content[size as usize..];
        }
        Ok(messages)
    }

    fn inflate(body: &[u8]) -> Result<Vec<u8>, NetError> {
        let mut decompressor = ZlibDecoder::new(&body[1..]);
        let mut content = Vec::new();
        let mut buffer = vec![0u8; INFLATE_BUFFER_SIZE];
        loop {
            let read = decompressor
                .read(&mut buffer)
                .map_err(|error| NetError::InvalidData(error.to_string()))?;
            if read == 0 {
                break;
            }
            if content.len() + read > Protocol::MAX_BATCH_CONTENT as usize {
                return Err(NetError::InvalidData(
                    "a batch inflating past its limit".to_string(),
                ));
            }
            content.extend_from_slice(&buffer[..read]);
        }
        Ok(content)
    }
}
