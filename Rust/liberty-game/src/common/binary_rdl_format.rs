pub struct BinaryRdlFormat;

impl BinaryRdlFormat {
    pub fn read_uint(buffer: &[u8], offset: i32) -> u32 {
        let bytes = BinaryRdlFormat::read_bytes(buffer, offset, 4);
        u32::from_le_bytes([bytes[0], bytes[1], bytes[2], bytes[3]])
    }
    pub fn read_ushort(buffer: &[u8], offset: i32) -> u16 {
        let bytes = BinaryRdlFormat::read_bytes(buffer, offset, 2);
        u16::from_le_bytes([bytes[0], bytes[1]])
    }
    pub fn read_float(buffer: &[u8], offset: i32) -> f32 {
        let bytes = BinaryRdlFormat::read_bytes(buffer, offset, 4);
        f32::from_le_bytes([bytes[0], bytes[1], bytes[2], bytes[3]])
    }
    pub fn read_text(buffer: &[u8], offset: i32, units: i32) -> String {
        let mut text: Vec<u16> = Vec::with_capacity(units.max(0) as usize);
        let mut count = 0;
        while count < units {
            let start = (offset + count * 2) as usize;
            let unit = u16::from_le_bytes([buffer[start], buffer[start + 1]]);
            if unit == 0 {
                break;
            }
            text.push(unit);
            count += 1;
        }
        String::from_utf16_lossy(&text)
    }
    pub fn write_text(buffer: &mut [u8], text: &[u16]) {
        for (unit_index, unit) in text.iter().enumerate() {
            buffer[unit_index * 2..unit_index * 2 + 2].copy_from_slice(&unit.to_le_bytes());
        }
    }
    fn read_bytes(buffer: &[u8], offset: i32, size: i32) -> Vec<u8> {
        if offset + size <= buffer.len() as i32 {
            return buffer[offset as usize..(offset + size) as usize].to_vec();
        }
        let mut value = vec![0u8; size as usize];
        let available = size.min(buffer.len() as i32 - offset);
        if available > 0 {
            value[..available as usize]
                .copy_from_slice(&buffer[offset as usize..(offset + available) as usize]);
        }
        value
    }
}

#[derive(Clone, Copy, Default)]
pub struct BinaryRdlFormatChunk {
    pub r#type: BinaryRdlFormatChunkType,
    pub length: u32,
}

impl BinaryRdlFormatChunk {
    pub const CHUNK_SIZE: i32 = 8;
    pub fn read(buffer: &[u8], offset: i32) -> BinaryRdlFormatChunk {
        BinaryRdlFormatChunk {
            r#type: BinaryRdlFormatChunkType(BinaryRdlFormat::read_uint(buffer, offset)),
            length: BinaryRdlFormat::read_uint(buffer, offset + 4),
        }
    }
    pub fn write(&self, buffer: &mut [u8]) {
        buffer[0..4].copy_from_slice(&self.r#type.0.to_le_bytes());
        buffer[4..8].copy_from_slice(&self.length.to_le_bytes());
    }
}

liberty_platform::open_enum! {
    pub struct BinaryRdlFormatChunkType(u32) {
        Attributes = 1,
        Text = 2,
        Skipped = 3,
        Position = 4,
        Paragraph = 5,
        Style = 6,
    }
}
