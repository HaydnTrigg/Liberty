use crate::common::FormattedText;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketType;
use crate::network::transfer_cell;
use crate::server::MissionMessageType;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct SetMissionMessagePacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub text: Rc<FormattedText>,
    pub kind: Cell<MissionMessageType>,
}

impl SetMissionMessagePacket {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new_type(PacketType::SetMissionMessage),
            text: FormattedText::new(),
            kind: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for SetMissionMessagePacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn transfer(&self) {
        transfer_cell(&self.kind, |value| self.transfer_enum(value));
        self.transfer_text(&self.text);
    }
}
