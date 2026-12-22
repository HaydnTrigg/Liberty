use std::cell::{Cell, RefCell};
use std::io::Write;

use liberty_engine::mathematics::{Quaternion, Vector};

use crate::replay::Record;

pub struct TraceReader {
    data: Vec<u8>,
    surface_ranges: RefCell<Vec<(i32, i32)>>,
    position: Cell<i32>,
    pub record_count: Cell<u64>,
    pub simulation_count: Cell<u64>,
    pub context: RefCell<String>,
}

impl TraceReader {
    pub const HEADER_SIZE: i32 = 36;
    pub const VERSION: i32 = 1;

    pub fn new(data: Vec<u8>) -> TraceReader {
        TraceReader {
            data,
            surface_ranges: RefCell::new(Vec::new()),
            position: Cell::new(0),
            record_count: Cell::new(0),
            simulation_count: Cell::new(0),
            context: RefCell::new("the trace".to_string()),
        }
    }

    pub fn at_end(&self) -> bool {
        self.position.get() >= self.data.len() as i32
    }

    pub fn read_bytes(&self, size: i64) -> &[u8] {
        let position = self.position.get();
        if size as u64 > (self.data.len() as i32).wrapping_sub(position) as i64 as u64 {
            self.truncated();
        }
        let start = position as usize;
        let bytes = &self.data[start..start + size as usize];
        self.position.set(position + size as i32);
        bytes
    }

    pub fn read_u8(&self) -> u8 {
        self.read_bytes(1)[0]
    }

    pub fn read_u16(&self) -> u16 {
        u16::from_le_bytes(self.read_bytes(2).try_into().unwrap())
    }

    pub fn read_i32(&self) -> i32 {
        i32::from_le_bytes(self.read_bytes(4).try_into().unwrap())
    }

    pub fn read_u32(&self) -> u32 {
        u32::from_le_bytes(self.read_bytes(4).try_into().unwrap())
    }

    pub fn read_u64(&self) -> u64 {
        u64::from_le_bytes(self.read_bytes(8).try_into().unwrap())
    }

    pub fn read_f32(&self) -> f32 {
        f32::from_le_bytes(self.read_bytes(4).try_into().unwrap())
    }

    pub fn read_f64(&self) -> f64 {
        f64::from_le_bytes(self.read_bytes(8).try_into().unwrap())
    }

    pub fn read_vector(&self) -> Vector {
        TraceReader::vector_at(self.read_bytes(12), 0)
    }

    pub fn read_quaternion(&self) -> Quaternion {
        TraceReader::quaternion_at(self.read_bytes(16), 0)
    }

    pub fn float_at(bytes: &[u8], offset: i32) -> f32 {
        let start = offset as usize;
        f32::from_le_bytes(bytes[start..start + 4].try_into().unwrap())
    }

    pub fn int_at(bytes: &[u8], offset: i32) -> i32 {
        let start = offset as usize;
        i32::from_le_bytes(bytes[start..start + 4].try_into().unwrap())
    }

    pub fn double_at(bytes: &[u8], offset: i32) -> f64 {
        let start = offset as usize;
        f64::from_le_bytes(bytes[start..start + 8].try_into().unwrap())
    }

    pub fn vector_at(bytes: &[u8], offset: i32) -> Vector {
        Vector::new(
            TraceReader::float_at(bytes, offset),
            TraceReader::float_at(bytes, offset + 4),
            TraceReader::float_at(bytes, offset + 8),
        )
    }

    pub fn quaternion_at(bytes: &[u8], offset: i32) -> Quaternion {
        Quaternion::new(
            TraceReader::float_at(bytes, offset + 12),
            TraceReader::float_at(bytes, offset),
            TraceReader::float_at(bytes, offset + 4),
            TraceReader::float_at(bytes, offset + 8),
        )
    }

    pub fn latin1_string(bytes: &[u8]) -> String {
        bytes.iter().map(|&byte| byte as char).collect()
    }

    pub fn latin1_bytes(text: &str) -> Vec<u8> {
        text.chars()
            .map(|character| {
                if (character as u32) <= 0xFF {
                    character as u32 as u8
                } else {
                    b'?'
                }
            })
            .collect()
    }

    pub fn decode_text(bytes: &[u8]) -> String {
        let length = bytes.iter().position(|&byte| byte == 0);
        TraceReader::latin1_string(match length {
            Some(length) => &bytes[..length],
            None => bytes,
        })
    }

    pub fn expect(&self, record: Record, location: &str) {
        let found_record = self.read_u8();
        self.record_count.set(self.record_count.get() + 1);
        if found_record != record as u8 {
            self.fail(&format!(
                "{location}: the recording has a {} record here, the replay a {}",
                TraceReader::record_name(found_record),
                TraceReader::record_name(record as u8)
            ));
        }
    }

    pub fn surface_bytes(&self, index: u32) -> &[u8] {
        let count = self.surface_ranges.borrow().len() as i64;
        if index as i64 == count {
            let size = self.read_i32();
            self.surface_ranges
                .borrow_mut()
                .push((self.position.get(), size));
            return self.read_bytes(size as i64);
        }
        if index as i64 > count {
            self.fail(&format!("surface {index} is not in the trace"));
        }
        let (position, size) = self.surface_ranges.borrow()[index as usize];
        &self.data[position as usize..position as usize + size as usize]
    }

    pub fn compare(&self, recorded: &[u8], replayed: &[u8], what: &str) {
        if recorded == replayed {
            return;
        }
        let mut offset = 0usize;
        while offset + 4 <= recorded.len()
            && recorded[offset..offset + 4] == replayed[offset..offset + 4]
        {
            offset += 4;
        }
        self.fail(&format!(
            "{what} differs at byte {offset} of {}: recorded {:08x}, replayed {:08x}",
            recorded.len(),
            TraceReader::word(&recorded[offset..]),
            TraceReader::word(&replayed[offset..])
        ));
    }

    fn word(bytes: &[u8]) -> u32 {
        let mut word = 0u32;
        let mut byte_index = bytes.len().min(4) as i32 - 1;
        while byte_index >= 0 {
            word = word << 8 | bytes[byte_index as usize] as u32;
            byte_index -= 1;
        }
        word
    }

    pub fn fail(&self, text: &str) -> ! {
        TraceReader::end(
            &format!(
                "DIVERGENCE (managed) at record {} (byte {}, after {} WorldSimulate calls), in {}: {text}",
                self.record_count.get(),
                self.position.get(),
                self.simulation_count.get(),
                self.context.borrow()
            ),
            1,
        );
    }

    fn truncated(&self) -> ! {
        TraceReader::end(
            &format!(
                "The trace ends inside a record (the process stopped while it was written): {} records replayed, \
                 {} WorldSimulate calls; equal up to there",
                self.record_count.get(),
                self.simulation_count.get()
            ),
            0,
        );
    }

    fn end(text: &str, exit_code: i32) -> ! {
        TraceReader::write_line(text);
        std::process::exit(exit_code);
    }

    pub fn write_line(text: &str) {
        let mut output = std::io::stdout().lock();
        let _ = write!(output, "{text}{}", TraceReader::NEW_LINE);
        let _ = output.flush();
    }

    pub const NEW_LINE: &'static str = if cfg!(windows) { "\r\n" } else { "\n" };

    pub fn record_name(record: u8) -> &'static str {
        match record {
            1 => "CALL",
            2 => "RESULT",
            3 => "CALLBACK",
            4 => "ANSWER",
            5 => "SNAPSHOT",
            _ => "unknown",
        }
    }
}
