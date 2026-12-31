use crate::common::NetworkQuality;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ClientSetNetworkQualityPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub quality: Cell<NetworkQuality>,
}

impl ClientSetNetworkQualityPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            quality: Cell::new(NetworkQuality::default()),
        });
        packet.set_type(PacketType::SetNetworkQuality);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ClientSetNetworkQualityPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        if !self.begin_write(max_size) || !self.write_byte(self.quality.get().index() as u8) {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        let mut quality = 0u8;
        if !self.read_byte(&mut quality) {
            return self.cursor().error.get();
        }
        self.quality.set(NetworkQuality::from_byte(quality));
        self.end_read(read)
    }
}
