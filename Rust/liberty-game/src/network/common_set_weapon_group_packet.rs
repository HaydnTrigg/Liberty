use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::latin1_string;
use crate::network::utf16_length;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct CommonSetWeaponGroupPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub groups: RefCell<String>,
}

impl CommonSetWeaponGroupPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            groups: RefCell::new(String::new()),
        });
        packet.set_type(PacketType::SetWeaponGroup);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for CommonSetWeaponGroupPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        let groups = self.groups.borrow().clone();
        let size = utf16_length(&groups);
        if !self.begin_write(max_size)
            || !self.write_u_int32(size)
            || !self.write_bytes(&PacketBase::ansi_bytes(&groups), size)
        {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        let mut size = 0u32;
        if !self.read_u_int32(&mut size) || !self.can_read(size as u64) {
            return self.cursor().error.get();
        }
        let mut bytes = vec![0u8; size as usize];
        let read_succeeded = self.read_bytes(&mut bytes, size);
        *self.groups.borrow_mut() = latin1_string(&bytes);
        if !read_succeeded {
            return self.cursor().error.get();
        }
        self.end_read(read)
    }
}
