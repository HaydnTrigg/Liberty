use crate::common::Costume;
use crate::common::ObjectId;
use crate::common::StringId;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::read_cell;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ServerSendCommPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub sender: Cell<ObjectId>,
    pub receiver: Cell<ObjectId>,
    pub voice: Cell<u32>,
    pub costume: RefCell<Costume>,
    pub name: Cell<StringId>,
    pub lines: RefCell<Vec<u32>>,
    pub line_count: Cell<i8>,
    pub kind: Cell<StringId>,
    pub radio_silence: Cell<f32>,
    pub has_costume: Cell<bool>,
}

impl ServerSendCommPacket {
    const MAXIMUM_RADIO_SILENCE: f32 = 10.0;
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            sender: Cell::new(ObjectId::none()),
            receiver: Cell::new(ObjectId::none()),
            voice: Cell::new(0),
            costume: RefCell::new(Costume::default()),
            name: Cell::new(StringId::None),
            lines: RefCell::new(Vec::new()),
            line_count: Cell::new(0),
            kind: Cell::new(StringId::None),
            radio_silence: Cell::new(0.0),
            has_costume: Cell::new(true),
        });
        packet.set_type(PacketType::SendComm);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_lines(&self, ids: &[u32], count: i32) {
        self.line_count.set(count as i8);
        *self.lines.borrow_mut() = ids[..count as usize].to_vec();
    }
    fn read_lines(&self, count: u32) -> bool {
        let mut lines = self.lines.borrow().clone();
        let read = self.read_u_int32_array(&mut lines, count);
        *self.lines.borrow_mut() = lines;
        read
    }
}

impl Packet for ServerSendCommPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        if !self.begin_write(max_size)
            || !self.write_id(&self.sender.get())
            || !self.write_id(&self.receiver.get())
            || !self.write_u_int32(self.voice.get())
            || !self.write_bool(self.has_costume.get())
        {
            return PacketResult::WriteFailed;
        }
        if self.has_costume.get() {
            let costume = self.costume.borrow().clone();
            if !self.write_u_int32(costume.head)
                || !self.write_u_int32(costume.body)
                || !self.write_byte(costume.accessory_count() as u8)
            {
                return PacketResult::WriteFailed;
            }
            let accessories = costume.accessories();
            for &accessory in &accessories[..costume.accessory_count().max(0) as usize] {
                if !self.write_u_int32(accessory) {
                    return PacketResult::WriteFailed;
                }
            }
        }
        if !self.write_u_int32(self.name.get().0) || !self.write_s_byte(self.line_count.get()) {
            return PacketResult::WriteFailed;
        }
        let lines = self.lines.borrow().clone();
        for &line in &lines[..self.line_count.get().max(0) as usize] {
            if !self.write_u_int32(line) {
                return PacketResult::WriteFailed;
            }
        }
        let packed_radio_silence = PacketBase::truncate(
            self.radio_silence.get() as f64 * (1.0f32 / Self::MAXIMUM_RADIO_SILENCE) as f64 * 255.0,
        ) as u8;
        if !self.write_u_int16(self.kind.get().0 as u16) || !self.write_byte(packed_radio_silence) {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        if !read_cell(&self.sender, |value| self.read_id(value))
            || !read_cell(&self.receiver, |value| self.read_id(value))
            || !read_cell(&self.voice, |value| self.read_u_int32(value))
            || !read_cell(&self.has_costume, |value| self.read_bool(value))
        {
            return self.cursor().error.get();
        }
        {
            let mut costume = self.costume.borrow_mut();
            costume.left_hand = 0;
            costume.right_hand = 0;
        }
        if self.has_costume.get() {
            let mut accessory_count = 0u8;
            let mut costume = self.costume.borrow().clone();
            let fields_read = self.read_u_int32(&mut costume.head)
                && self.read_u_int32(&mut costume.body)
                && self.read_byte(&mut accessory_count);
            *self.costume.borrow_mut() = costume;
            if !fields_read {
                return self.cursor().error.get();
            }
            if accessory_count as i32 > Costume::MAX_ACCESSORIES {
                return PacketResult::TooLong;
            }
            let mut accessory_ids = vec![0u32; accessory_count as usize];
            for accessory_index in 0..accessory_ids.len() {
                if !self.read_u_int32(&mut accessory_ids[accessory_index]) {
                    self.costume.borrow_mut().set_accessories(&accessory_ids);
                    return self.cursor().error.get();
                }
            }
            self.costume.borrow_mut().set_accessories(&accessory_ids);
        } else {
            let mut costume = self.costume.borrow_mut();
            costume.head = 0;
            costume.body = 0;
            costume.set_accessories(&[]);
        }
        *self.lines.borrow_mut() = Vec::new();
        let mut packed_kind = 0u16;
        let mut packed_radio_silence = 0u8;
        if !read_cell(&self.name, |value| self.read_enum(value))
            || !read_cell(&self.line_count, |value| self.read_s_byte(value))
            || !self.read_lines(self.line_count.get() as i32 as u32)
            || !self.read_u_int16(&mut packed_kind)
            || !self.read_byte(&mut packed_radio_silence)
        {
            return self.cursor().error.get();
        }
        self.kind.set(StringId(packed_kind as u32));
        self.radio_silence.set(
            (packed_radio_silence as f64 * (Self::MAXIMUM_RADIO_SILENCE as f64 / 255.0)) as f32,
        );
        self.end_read(read)
    }
}
