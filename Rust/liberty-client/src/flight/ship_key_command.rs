use crate::flight::ActivateMode;
use crate::interface::UserCommand;
use liberty_engine::mathematics::Vector;
use liberty_game::common::ObjectId;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ShipKeyCommand {
    pub this: Weak<Self>,
    pub event: Cell<UserCommand>,
    pub equipment: Cell<u16>,
    pub target: Cell<ObjectId>,
    pub mode: Cell<ActivateMode>,
    pub sub_target: Cell<u16>,
    pub position: Cell<Vector>,
}

impl ShipKeyCommand {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            event: Cell::new(Default::default()),
            equipment: Cell::new(Default::default()),
            target: Cell::new(Default::default()),
            mode: Cell::new(Default::default()),
            sub_target: Cell::new(Default::default()),
            position: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<ShipKeyCommand> {
        let copy = Self::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<ShipKeyCommand>) {
        self.event.set(other.event.get());
        self.equipment.set(other.equipment.get());
        self.target.set(other.target.get());
        self.mode.set(other.mode.get());
        self.sub_target.set(other.sub_target.get());
        self.position.set(other.position.get());
    }
}
