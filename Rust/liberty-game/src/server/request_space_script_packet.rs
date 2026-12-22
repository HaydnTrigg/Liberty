use crate::common::ObjectId;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketType;
use crate::network::transfer_cell;
use crate::server::SpaceScriptKind;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct RequestSpaceScriptPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub object: Cell<ObjectId>,
    pub script: RefCell<String>,
    pub position: Cell<Vector>,
    pub kind: Cell<SpaceScriptKind>,
}

impl RequestSpaceScriptPacket {
    pub const MAX_SCRIPT_LENGTH: i32 = 259;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new_type(PacketType::RequestSpaceScript),
            object: Cell::new(Default::default()),
            script: RefCell::new(String::new()),
            position: Cell::new(Vector::default()),
            kind: Cell::new(SpaceScriptKind::AtObject),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for RequestSpaceScriptPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn transfer(&self) {
        transfer_cell(&self.object, |value| self.transfer_id(value));
        let mut script = self.script.borrow().clone();
        self.transfer_terminated_ansi(&mut script);
        *self.script.borrow_mut() = script;
    }
}
