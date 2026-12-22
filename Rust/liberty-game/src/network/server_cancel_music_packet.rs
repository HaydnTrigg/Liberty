use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketType;
use std::rc::Rc;
use std::rc::Weak;

pub struct ServerCancelMusicPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
}

impl ServerCancelMusicPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
        });
        packet.set_type(PacketType::CancelMusic);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ServerCancelMusicPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
}
