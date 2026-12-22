use crate::common::AmbientScriptProperties;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::read_cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ServerGameflowUpdateAmbientScriptPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub script: Rc<AmbientScriptProperties>,
}

impl ServerGameflowUpdateAmbientScriptPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            script: AmbientScriptProperties::new(),
        });
        packet.set_type(PacketType::GameflowUpdateAmbientScript);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ServerGameflowUpdateAmbientScriptPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        if !self.begin_write(max_size) {
            return PacketResult::WriteFailed;
        }

        let size_at = self.cursor().position.get();
        let script = &self.script;
        let name = script.name.borrow().clone();
        if !self.write_u_int32(0)
            || !self.write_u_int32(script.id.get())
            || !self.write_id(&script.room.get())
            || !self.write_u_int32(script.r#type.get() as u32)
            || !self.write_bool(script.r#loop.get())
            || !self.write_ansi_text(&name)
        {
            return PacketResult::WriteFailed;
        }
        self.write_size_at(size_at);
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        let mut size = 0u32;
        if !self.read_u_int32(&mut size) || !self.can_read(size as u64) {
            return self.cursor().error.get();
        }

        let end = self.cursor().size.get().wrapping_add(size);
        let script = &self.script;
        let mut r#loop = 0u8;
        let mut name = script.name.borrow().clone();
        let result = read_cell(&script.id, |value| self.read_u_int32(value))
            && read_cell(&script.room, |value| self.read_id(value))
            && read_cell(&script.r#type, |value| self.read_enum(value))
            && self.read_byte(&mut r#loop)
            && self.read_ansi_text(&mut name);
        *script.name.borrow_mut() = name;
        if !result {
            return self.cursor().error.get();
        }
        if self.cursor().size.get() != end {
            return PacketResult::InvalidArgument;
        }
        script.r#loop.set(r#loop == 1);
        self.end_read(read)
    }
}
