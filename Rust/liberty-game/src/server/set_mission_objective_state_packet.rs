use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketType;
use crate::network::transfer_cell;
use crate::server::ObjectiveState;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct SetMissionObjectiveStatePacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub mission_id: Cell<u32>,
    pub objective: Cell<u8>,
    pub state: Cell<ObjectiveState>,
}

impl SetMissionObjectiveStatePacket {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new_type(PacketType::SetMissionObjectiveState),
            mission_id: Cell::new(0),
            objective: Cell::new(0),
            state: Cell::new(ObjectiveState::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for SetMissionObjectiveStatePacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn transfer(&self) {
        transfer_cell(&self.mission_id, |value| self.transfer_u32(value));
        transfer_cell(&self.objective, |value| self.transfer_u8(value));
        let mut state = self.state.get().to_number() as u16;
        self.transfer_u16(&mut state);
        self.state.set(ObjectiveState::from_number(state as u32));
    }
}
