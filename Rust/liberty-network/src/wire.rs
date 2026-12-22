use crate::{Guid, Protocol};

#[derive(Debug)]
pub(crate) enum WireError {
    EndOfStream,
    InvalidData,
    Format,
}

pub(crate) struct WireWriter {
    bytes: Vec<u8>,
}

impl WireWriter {
    pub fn write_bytes(&mut self, value: &[u8]) {
        self.bytes.extend_from_slice(value);
    }

    pub fn write_u16(&mut self, value: u16) {
        self.write_bytes(&value.to_le_bytes());
    }

    pub fn write_u32(&mut self, value: u32) {
        self.write_bytes(&value.to_le_bytes());
    }

    pub fn write_string(&mut self, value: &str) {
        let mut length = value.len() as u32;
        while length >= 0x80 {
            self.bytes.push(length as u8 | 0x80);
            length >>= 7;
        }
        self.bytes.push(length as u8);
        self.write_bytes(value.as_bytes());
    }

    pub fn write_guid(&mut self, value: Guid) {
        self.write_bytes(&value.to_bytes_le());
    }
}

pub(crate) struct WireReader<'a> {
    data: &'a [u8],
    position: usize,
}

impl WireReader<'_> {
    pub fn read_bytes(&mut self, count: i32) -> Vec<u8> {
        let end = self.data.len().min(self.position + count.max(0) as usize);
        let bytes = self.data[self.position..end].to_vec();
        self.position = end;
        bytes
    }

    fn read_exactly<const N: usize>(&mut self) -> Result<[u8; N], WireError> {
        if self.data.len() - self.position < N {
            self.position = self.data.len();
            return Err(WireError::EndOfStream);
        }
        let mut bytes = [0u8; N];
        bytes.copy_from_slice(&self.data[self.position..self.position + N]);
        self.position += N;
        Ok(bytes)
    }

    pub fn read_u8(&mut self) -> Result<u8, WireError> {
        Ok(self.read_exactly::<1>()?[0])
    }

    pub fn read_u16(&mut self) -> Result<u16, WireError> {
        Ok(u16::from_le_bytes(self.read_exactly()?))
    }

    pub fn read_u32(&mut self) -> Result<u32, WireError> {
        Ok(u32::from_le_bytes(self.read_exactly()?))
    }

    pub fn read_string(&mut self) -> Result<String, WireError> {
        let mut length = 0u32;
        let mut shift = 0;
        loop {
            if shift == 35 {
                return Err(WireError::Format);
            }
            let next = self.read_u8()?;
            length |= ((next & 0x7F) as u32) << shift;
            shift += 7;
            if next & 0x80 == 0 {
                break;
            }
        }
        if length > i32::MAX as u32 {
            return Err(WireError::Format);
        }
        if self.data.len() - self.position < length as usize {
            self.position = self.data.len();
            return Err(WireError::EndOfStream);
        }
        let bytes = &self.data[self.position..self.position + length as usize];
        self.position += length as usize;
        Ok(String::from_utf8_lossy(bytes).into_owned())
    }

    pub fn read_guid(&mut self) -> Result<Guid, WireError> {
        Ok(Guid::from_bytes_le(
            self.read_exactly::<{ Protocol::APPLICATION_SIZE as usize }>()?,
        ))
    }

    pub fn read_rest(&mut self) -> Vec<u8> {
        self.read_bytes((self.data.len() - self.position) as i32)
    }
}

pub(crate) struct Wire;

impl Wire {
    pub fn write(write: impl FnOnce(&mut WireWriter)) -> Vec<u8> {
        let mut writer = WireWriter { bytes: Vec::new() };
        write(&mut writer);
        writer.bytes
    }

    pub fn read<T>(
        data: &[u8],
        none: T,
        read: impl FnOnce(&mut WireReader) -> Result<T, WireError>,
    ) -> T {
        let mut reader = WireReader { data, position: 0 };
        read(&mut reader).unwrap_or(none)
    }
}
