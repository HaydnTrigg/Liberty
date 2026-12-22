use crate::common::IdString;
use crate::content::VectorSet;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct SystemPathLabel {
    pub this: Weak<Self>,
    pub zone: Cell<u32>,
    pub label: Cell<IdString>,
    pub indices: Rc<VectorSet<u32>>,
    pub axis_ends: Rc<SystemPathLabelEnds>,
    pub is_trade_route: Cell<bool>,
}

impl SystemPathLabel {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            zone: Cell::new(0),
            label: Cell::new(IdString::new()),
            indices: VectorSet::new(),
            axis_ends: SystemPathLabelEnds::new(),
            is_trade_route: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

#[derive(Default)]
pub struct SystemPathLabelEnds {
    pub this: Weak<Self>,
    pub start: Cell<Vector>,
    pub end: Cell<Vector>,
}

impl SystemPathLabelEnds {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            start: Cell::new(Default::default()),
            end: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
