use crate::common::ai::DirectionWeights;
use crate::common::ai::PickedDirection;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct DirectionPickerState {
    pub this: Weak<Self>,
    pub last_direction: Cell<PickedDirection>,
    pub weights: Cell<DirectionWeights>,
}

impl DirectionPickerState {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            last_direction: Cell::new(PickedDirection::None),
            weights: Cell::new(DirectionWeights::new(1.0, 1.0, 1.0, 1.0)),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
