use crate::common::ArchetypeCounterMeasure;
use crate::common::ObjectId;
use crate::common::SubObjectIds;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct CounterMeasureLaunch {
    pub this: Weak<Self>,
    pub owner_id: Cell<ObjectId>,
    pub launcher_id: Cell<u16>,
    pub counter_measure: Rc<ArchetypeCounterMeasure>,
    pub position: Cell<Vector>,
    pub orientation: Cell<Matrix3>,
    pub velocity: Cell<Vector>,
}

impl CounterMeasureLaunch {
    pub fn new() -> Rc<Self> {
        panic!("A counter measure launch needs its counter measure.")
    }
    pub fn new_counter_measure(counter_measure: Rc<ArchetypeCounterMeasure>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            owner_id: Cell::new(Default::default()),
            launcher_id: Cell::new(SubObjectIds::NONE),
            counter_measure,
            position: Cell::new(Default::default()),
            orientation: Cell::new(Default::default()),
            velocity: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
