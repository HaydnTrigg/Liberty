use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::read_cell;
use crate::server::FixedField;
use crate::server::NewCharacterRequest;
use std::rc::Rc;
use std::rc::Weak;

pub struct ClientCreateNewCharacterPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub data: Rc<NewCharacterRequest>,
}

impl ClientCreateNewCharacterPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            data: NewCharacterRequest::new(),
        });
        packet.set_type(PacketType::CreateNewCharacter);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ClientCreateNewCharacterPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        let data = &self.data;
        let name = data.name.borrow().clone();
        if !self.begin_write(max_size)
            || !self.write_string(&name)
            || !self.write_u_int32(data.nickname.get())
            || !self.write_id(&data.base_2.get())
            || !self.write_u_int32(data.package.get())
            || !self.write_u_int32(data.pilot.get())
        {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        let data = &self.data;
        self.begin_read(buffer, max_size);
        let mut name = None;
        if !self.read_string(&mut name) {
            return self.cursor().error.get();
        }
        if let Some(name) = name {
            *data.name.borrow_mut() = FixedField::text(&name, NewCharacterRequest::MAX_NAME_LENGTH);
        }
        if !read_cell(&data.nickname, |value| self.read_u_int32(value))
            || !read_cell(&data.base_2, |value| self.read_id(value))
            || !read_cell(&data.package, |value| self.read_u_int32(value))
            || !read_cell(&data.pilot, |value| self.read_u_int32(value))
        {
            return self.cursor().error.get();
        }
        self.end_read(read)
    }
}
