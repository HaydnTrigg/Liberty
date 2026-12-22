use liberty_platform::latin1_bytes;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct Crc {
    pub this: Weak<Self>,
    table: Vec<u32>,
}

impl Crc {
    pub const WIDTH: i32 = 30;
    pub const POLYNOMIAL: u32 = 32773;
    pub const MASK: u32 = 1073741823;
    pub fn new() -> Rc<Self> {
        let mut table = vec![0u32; 256];
        for index in 0..256u32 {
            let mut value = Crc::reflect(index, 8) << (Crc::WIDTH - 8);
            for _ in 0..8 {
                value = if (value & (1u32 << (Crc::WIDTH - 1))) != 0 {
                    (value << 1) ^ Crc::POLYNOMIAL
                } else {
                    value << 1
                };
            }
            table[index as usize] = Crc::reflect(value, Crc::WIDTH) & Crc::MASK;
        }
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            table,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn compute(&self, text: &str) -> u32 {
        let mut register: u32 = 0;
        for text_byte in latin1_bytes(text) {
            let text_byte = text_byte as u32;
            let lowered = if (b'A' as u32..=b'Z' as u32).contains(&text_byte) {
                text_byte + 32
            } else {
                text_byte
            };
            register = (register >> 8) ^ self.table[((register & 0xFF) ^ lowered) as usize];
        }
        (register & Crc::MASK).swap_bytes()
    }
    pub fn reflect(value: u32, bit_count: i32) -> u32 {
        let mut value = value;
        let mut bits = value;
        for position in 0..bit_count {
            let bit = 1u32 << (bit_count - 1 - position);
            if (bits & 1) != 0 {
                value |= bit;
            } else {
                value &= !bit;
            }
            bits >>= 1;
        }
        value
    }
}
