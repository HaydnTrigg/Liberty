use liberty_files::utf::UtfEntry;
use liberty_platform::Log;

const STRING_CAPACITY: i32 = 256;

pub(crate) struct EndOfDataException;

pub(crate) struct FxFileReader {
    data: Vec<u8>,
    position: usize,
}

impl FxFileReader {
    fn new(data: Vec<u8>) -> FxFileReader {
        FxFileReader { data, position: 0 }
    }

    pub fn open(directory: &UtfEntry, section: &str) -> Option<FxFileReader> {
        let folder = directory.directory(section)?;
        let Some(file) = folder.file(section) else {
            Log::error("Couldn't create write chunk\n");
            return Some(FxFileReader::new(Vec::new()));
        };
        let mut bytes = vec![0u8; file.size() as usize];
        let read = file.read(&mut bytes, 0);
        if read as i64 != bytes.len() as i64 {
            bytes.truncate(read.max(0) as usize);
        }
        Some(FxFileReader::new(bytes))
    }

    pub fn read_byte(&mut self) -> Result<u8, EndOfDataException> {
        Ok(self.take(1)?[0])
    }

    pub fn read_uint16(&mut self) -> Result<u16, EndOfDataException> {
        let bytes = self.take(2)?;
        Ok(u16::from_le_bytes([bytes[0], bytes[1]]))
    }

    pub fn read_uint32(&mut self) -> Result<u32, EndOfDataException> {
        let bytes = self.take(4)?;
        Ok(u32::from_le_bytes([bytes[0], bytes[1], bytes[2], bytes[3]]))
    }

    pub fn read_int32(&mut self) -> Result<i32, EndOfDataException> {
        Ok(self.read_uint32()? as i32)
    }

    pub fn read_single(&mut self) -> Result<f32, EndOfDataException> {
        Ok(f32::from_bits(self.read_uint32()?))
    }

    pub fn read_string(&mut self) -> Result<Option<String>, EndOfDataException> {
        let length = self.read_uint16()?;
        if i32::from(length) > STRING_CAPACITY {
            return Ok(None);
        }
        let bytes = self.take(usize::from(length))?;
        let end = bytes
            .iter()
            .position(|&byte| byte == 0)
            .unwrap_or(bytes.len());
        let text: String = bytes[..end].iter().map(|&byte| byte as char).collect();
        if (length & 1) != 0 {
            self.take(1)?;
        }
        Ok(Some(text))
    }

    fn take(&mut self, count: usize) -> Result<&[u8], EndOfDataException> {
        if self.data.len() - self.position < count {
            self.position = self.data.len();
            return Err(EndOfDataException);
        }
        self.position += count;
        Ok(&self.data[self.position - count..self.position])
    }
}
