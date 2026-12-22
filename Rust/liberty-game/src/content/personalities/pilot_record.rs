use crate::common::IdString;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct PilotRecord {
    pub this: Weak<Self>,
    pub inherit: Cell<IdString>,
    pub evade_dodge: Cell<IdString>,
    pub evade_break: Cell<IdString>,
    pub buzz_head_toward: Cell<IdString>,
    pub buzz_pass_by: Cell<IdString>,
    pub trail: Cell<IdString>,
    pub strafe: Cell<IdString>,
    pub engine_kill: Cell<IdString>,
    pub repair: Cell<IdString>,
    pub gun: Cell<IdString>,
    pub mine: Cell<IdString>,
    pub missile: Cell<IdString>,
    pub damage_reaction: Cell<IdString>,
    pub missile_reaction: Cell<IdString>,
    pub countermeasure: Cell<IdString>,
    pub formation: Cell<IdString>,
    pub job: Cell<IdString>,
}

impl PilotRecord {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            inherit: Cell::new(Default::default()),
            evade_dodge: Cell::new(Default::default()),
            evade_break: Cell::new(Default::default()),
            buzz_head_toward: Cell::new(Default::default()),
            buzz_pass_by: Cell::new(Default::default()),
            trail: Cell::new(Default::default()),
            strafe: Cell::new(Default::default()),
            engine_kill: Cell::new(Default::default()),
            repair: Cell::new(Default::default()),
            gun: Cell::new(Default::default()),
            mine: Cell::new(Default::default()),
            missile: Cell::new(Default::default()),
            damage_reaction: Cell::new(Default::default()),
            missile_reaction: Cell::new(Default::default()),
            countermeasure: Cell::new(Default::default()),
            formation: Cell::new(Default::default()),
            job: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
