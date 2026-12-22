use crate::common::FormattedText;
use crate::content::MissionKind;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketType;
use crate::network::transfer_cell;
use crate::server::MissionObjectiveText;
use crate::server::ObjectiveState;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct SetMissionObjectivesPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub mission_id: Cell<u32>,
    pub objectives: RefCell<Vec<Rc<MissionObjectiveText>>>,
    pub objective_count: Cell<u32>,
    pub title: Rc<FormattedText>,
    pub text: Rc<FormattedText>,
    pub mission_type: Cell<MissionKind>,
}

impl SetMissionObjectivesPacket {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new_type(PacketType::SetMissionObjectives),
            mission_id: Cell::new(0),
            objectives: RefCell::new(Vec::new()),
            objective_count: Cell::new(0),
            title: FormattedText::new(),
            text: FormattedText::new(),
            mission_type: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for SetMissionObjectivesPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn transfer(&self) {
        transfer_cell(&self.mission_id, |value| self.transfer_u32(value));
        transfer_cell(&self.objective_count, |value| self.transfer_u32(value));
        transfer_cell(&self.mission_type, |value| self.transfer_enum(value));
        self.transfer_text(&self.title);
        self.transfer_text(&self.text);
        if self.reading() {
            if !self.can_read(self.objective_count.get() as u64) {
                return;
            }
            *self.objectives.borrow_mut() = (0..self.objective_count.get())
                .map(|_| MissionObjectiveText::new())
                .collect();
        }
        for objective_index in 0..self.objective_count.get() {
            let objective = self.objectives.borrow()[objective_index as usize].clone();
            let mut state = objective.state.get().to_number() as u8;
            self.transfer_u8(&mut state);
            self.transfer_text(&objective.text);
            if self.reading() {
                objective
                    .state
                    .set(ObjectiveState::from_number(state as u32));
            }
        }
    }
}
