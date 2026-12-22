mod cases_client;
mod cases_common;
mod cases_core;
mod cases_server;
mod cases_server_area;

use crate::network::Packet;
use crate::network::PacketDirection;
use crate::network::PacketFactory;
use crate::network::PacketQuaternion;
use crate::network::PacketResult;
use crate::network::PacketVector;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Vector;
use liberty_platform::DotNetRandom;
use std::fmt::Write;
use std::panic::AssertUnwindSafe;
use std::rc::Rc;

pub const CASES_PER_PACKET: i32 = 4;
const BUFFER_SIZE: usize = 1 << 20;
const ALPHABET: &[u16] = &[
    b'a' as u16,
    b'b' as u16,
    b'c' as u16,
    b'X' as u16,
    b'Y' as u16,
    b'Z' as u16,
    b'0' as u16,
    b'1' as u16,
    b'9' as u16,
    b' ' as u16,
    b'_' as u16,
    b'-' as u16,
    0x00E9,
    0x00FC,
    0x00DF,
    0x00C4,
    0x20AC,
    0x4E2D,
    0x6587,
    0x0000,
];
const ANSI_ALPHABET: &[u16] = &[
    b'H' as u16,
    b'p' as u16,
    b'W' as u16,
    b'e' as u16,
    b'a' as u16,
    b'0' as u16,
    b'1' as u16,
    b'_' as u16,
    b'.' as u16,
    0x00E9,
    0x00FF,
    0x0100,
    0x20AC,
];

pub struct Gen {
    random: DotNetRandom,
}

impl Gen {
    pub fn new(seed: i32) -> Self {
        Self {
            random: DotNetRandom::new(seed),
        }
    }
    pub fn u8(&mut self) -> u8 {
        self.random.next_max(256) as u8
    }
    pub fn i8(&mut self) -> i8 {
        self.u8() as i8
    }
    pub fn u16(&mut self) -> u16 {
        self.random.next_max(65536) as u16
    }
    pub fn i16(&mut self) -> i16 {
        self.u16() as i16
    }
    pub fn u32(&mut self) -> u32 {
        let low = self.random.next_max(65536) as u32;
        let high = self.random.next_max(65536) as u32;
        low | (high << 16)
    }
    pub fn i32(&mut self) -> i32 {
        self.u32() as i32
    }
    pub fn bool(&mut self) -> bool {
        self.random.next_max(2) == 1
    }
    pub fn f32(&mut self) -> f32 {
        (self.random.next_double() * 2000.0 - 1000.0) as f32
    }
    pub fn f64(&mut self) -> f64 {
        self.random.next_double() * 2000.0 - 1000.0
    }
    pub fn unit(&mut self) -> f32 {
        (self.random.next_double() * 2.0 - 1.0) as f32
    }
    pub fn fraction(&mut self) -> f32 {
        self.random.next_double() as f32
    }
    pub fn count(&mut self, max: i32) -> i32 {
        self.random.next_max(max + 1)
    }
    pub fn pick(&mut self, count: i32) -> i32 {
        self.random.next_max(count)
    }
    pub fn text(&mut self) -> String {
        self.text_from(ALPHABET)
    }
    pub fn ansi(&mut self) -> String {
        self.text_from(ANSI_ALPHABET)
    }
    fn text_from(&mut self, alphabet: &[u16]) -> String {
        let length = self.count(8);
        let units: Vec<u16> = (0..length)
            .map(|_| alphabet[self.pick(alphabet.len() as i32) as usize])
            .collect();
        String::from_utf16(&units).expect("The alphabet has no surrogates.")
    }
    pub fn packet_vector(&mut self) -> PacketVector {
        let x = self.f32();
        let y = self.f32();
        let z = self.f32();
        PacketVector::new(x, y, z)
    }
    pub fn packet_quaternion(&mut self) -> PacketQuaternion {
        let w = self.unit();
        let x = self.unit();
        let y = self.unit();
        let z = self.unit();
        PacketQuaternion::new_f32_f32_f32_f32(w, x, y, z)
    }
    pub fn vector(&mut self) -> Vector {
        let x = self.f32();
        let y = self.f32();
        let z = self.f32();
        Vector::new(x, y, z)
    }
    pub fn quaternion(&mut self) -> Quaternion {
        let w = self.unit();
        let x = self.unit();
        let y = self.unit();
        let z = self.unit();
        Quaternion { w, x, y, z }
    }
}

pub struct PacketCase {
    pub name: &'static str,
    pub fill: fn(&mut Gen) -> Rc<dyn Packet>,
    pub fresh: fn() -> Rc<dyn Packet>,
}

pub fn case(
    name: &'static str,
    fill: fn(&mut Gen) -> Rc<dyn Packet>,
    fresh: fn() -> Rc<dyn Packet>,
) -> PacketCase {
    PacketCase { name, fill, fresh }
}

pub fn seed_of(name: &str, case_index: i32) -> i32 {
    let mut hash: i32 = 17;
    for unit in name.encode_utf16() {
        hash = hash.wrapping_mul(31).wrapping_add(unit as i32);
    }
    hash.wrapping_mul(31).wrapping_add(case_index)
}

fn hex(bytes: &[u8]) -> String {
    let mut text = String::with_capacity(bytes.len() * 2);
    for byte in bytes {
        let _ = write!(text, "{byte:02x}");
    }
    text
}

fn panic_text(payload: &(dyn std::any::Any + Send)) -> String {
    let text = if let Some(text) = payload.downcast_ref::<&str>() {
        text.to_string()
    } else if let Some(text) = payload.downcast_ref::<String>() {
        text.clone()
    } else {
        "panic".to_string()
    };
    text.lines().next().unwrap_or("").to_string()
}

fn serialize(packet: &Rc<dyn Packet>) -> (PacketResult, Vec<u8>) {
    let mut buffer = vec![0u8; BUFFER_SIZE];
    let mut written = 0u32;
    let result = packet.serialize(&mut buffer, BUFFER_SIZE as u32, &mut written);
    buffer.truncate(if result == PacketResult::Ok {
        written as usize
    } else {
        0
    });
    (result, buffer)
}

fn run_case(out: &mut String, factory: &Rc<PacketFactory>, case: &PacketCase, case_index: i32) {
    let mut generator = Gen::new(seed_of(case.name, case_index));
    let written =
        std::panic::catch_unwind(AssertUnwindSafe(|| serialize(&(case.fill)(&mut generator))));
    let (result, bytes) = match written {
        Ok(written) => written,
        Err(payload) => {
            let _ = writeln!(
                out,
                "{} {} write FAILED {}",
                case.name,
                case_index,
                panic_text(payload.as_ref())
            );
            return;
        }
    };
    let _ = writeln!(
        out,
        "{} {} write={:?} size={} {}",
        case.name,
        case_index,
        result,
        bytes.len(),
        hex(&bytes)
    );
    if result != PacketResult::Ok {
        return;
    }
    let reread = std::panic::catch_unwind(AssertUnwindSafe(|| {
        let header = u16::from_le_bytes([bytes[0], bytes[1]]);
        let created = factory.create_packet(
            PacketDirection((header >> 8) as u32),
            (header & 0xFF) as u32,
        );
        let via = if created.is_some() {
            "factory"
        } else {
            "fresh"
        };
        let fresh = created.unwrap_or_else(|| (case.fresh)());
        let mut read = 0u32;
        let read_result = fresh.deserialize(&bytes[2..], bytes.len() as u32 - 2, &mut read);
        let (rewrite_result, rewritten) = serialize(&fresh);
        (via, read_result, read, rewrite_result, rewritten)
    }));
    match reread {
        Ok((via, read_result, read, rewrite_result, rewritten)) => {
            let same = if rewritten == bytes {
                "same".to_string()
            } else {
                hex(&rewritten)
            };
            let _ = writeln!(
                out,
                "{} {} read={:?} via={} size={} rewrite={:?} {}",
                case.name, case_index, read_result, via, read, rewrite_result, same
            );
        }
        Err(payload) => {
            let _ = writeln!(
                out,
                "{} {} read FAILED {}",
                case.name,
                case_index,
                panic_text(payload.as_ref())
            );
        }
    }
}

pub fn cases() -> Vec<PacketCase> {
    let mut cases = Vec::new();
    cases.extend(cases_core::cases());
    cases.extend(cases_client::cases());
    cases.extend(cases_common::cases());
    cases.extend(cases_server::cases());
    cases.extend(cases_server_area::cases());
    cases.sort_by(|left, right| left.name.cmp(right.name));
    cases
}

pub fn run() -> String {
    let previous = std::panic::take_hook();
    std::panic::set_hook(Box::new(|_| {}));
    let factory = PacketFactory::new();
    PacketFactory::register_server_packets(&factory);
    PacketFactory::register_client_packets(&factory);
    PacketFactory::register_common_packets(&factory);
    let mut out = String::new();
    for case in cases() {
        for case_index in 0..CASES_PER_PACKET {
            run_case(&mut out, &factory, &case, case_index);
        }
    }
    std::panic::set_hook(previous);
    out
}
