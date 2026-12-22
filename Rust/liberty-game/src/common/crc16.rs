use liberty_platform::latin1_bytes;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static CRC16_TABLE: Rc<Crc16Table> = Crc16::initial_table();
}

pub struct Crc16;

impl Crc16 {
    fn initial_table() -> Rc<Crc16Table> {
        Crc16::make_table()
    }
    pub fn table() -> Rc<Crc16Table> {
        CRC16_TABLE.with(Clone::clone)
    }
    pub fn make_table() -> Rc<Crc16Table> {
        let table = Crc16Table::new();
        {
            let mut entry = table.entry.borrow_mut();
            for index in 0..256u32 {
                let mut value = index << 8;
                for _ in 0..8 {
                    value = if (value & 0x8000) != 0 {
                        (value << 1) ^ 0x1021
                    } else {
                        value << 1
                    };
                }
                entry[index as usize] = value as u16;
            }
        }
        table
    }
    pub fn make_id(name: &str) -> u16 {
        let table = Crc16::table();
        let entry = table.entry.borrow();
        let mut id: u16 = 0xFFFF;
        for character in latin1_bytes(name) {
            let character = character as u32;
            if character == 0 {
                break;
            }
            let lowered = if (b'A' as u32..=b'Z' as u32).contains(&character) {
                character + 32
            } else {
                character
            };
            id = entry[((id as u32 & 0xFF) ^ lowered) as usize] ^ (id >> 8);
        }
        id
    }
}

#[derive(Default)]
pub struct Crc16Table {
    pub this: Weak<Self>,
    pub entry: RefCell<Vec<u16>>,
}

impl Crc16Table {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            entry: RefCell::new(vec![0u16; 256]),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
