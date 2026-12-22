use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketType;
use std::rc::Rc;
use std::rc::Weak;

pub struct ClientSkipAutosavePacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
}

impl ClientSkipAutosavePacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
        });
        packet.set_type(PacketType::SkipAutosave);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ClientSkipAutosavePacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
}
