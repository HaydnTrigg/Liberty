use std::io;

#[cfg(target_arch = "wasm32")]
use std::sync::Arc;

#[derive(Debug)]
pub(crate) enum Source {
    #[cfg(not(target_arch = "wasm32"))]
    Native(std::fs::File),
    #[cfg(target_arch = "wasm32")]
    Pack(u64),
    #[cfg(target_arch = "wasm32")]
    Memory(Arc<Vec<u8>>),
}

#[derive(Debug)]
pub struct DataFile {
    source: Source,
    length: u64,
}

impl DataFile {
    pub(crate) fn new(source: Source, length: u64) -> Self {
        DataFile { source, length }
    }

    pub fn length(&self) -> u64 {
        self.length
    }

    pub fn read_at(&self, offset: u64, buffer: &mut [u8]) -> io::Result<usize> {
        match &self.source {
            #[cfg(not(target_arch = "wasm32"))]
            Source::Native(file) => {
                let mut total = 0;
                while total < buffer.len() {
                    let read =
                        super::native::read_at(file, &mut buffer[total..], offset + total as u64)?;
                    if read == 0 {
                        break;
                    }
                    total += read;
                }
                Ok(total)
            }
            #[cfg(target_arch = "wasm32")]
            Source::Pack(start) => {
                let count = (self.length.saturating_sub(offset)).min(buffer.len() as u64) as usize;
                super::web::read_pack(start + offset, &mut buffer[..count])
            }
            #[cfg(target_arch = "wasm32")]
            Source::Memory(bytes) => {
                let start = (offset.min(bytes.len() as u64)) as usize;
                let count = (bytes.len() - start).min(buffer.len());
                buffer[..count].copy_from_slice(&bytes[start..start + count]);
                Ok(count)
            }
        }
    }
}
