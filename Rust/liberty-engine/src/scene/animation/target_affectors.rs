use std::cell::Cell;
use std::rc::Rc;

use super::MotionList;

pub(crate) type TargetAffectorsRef = Rc<TargetAffectors>;

pub(crate) struct TargetAffectors {
    motions: MotionList,
    transition_duration: Cell<f32>,
}

impl TargetAffectors {
    pub(crate) fn new() -> TargetAffectors {
        TargetAffectors {
            motions: MotionList::new(),
            transition_duration: Cell::new(0.0),
        }
    }

    pub(crate) fn motions(&self) -> &MotionList {
        &self.motions
    }

    pub(crate) fn transition_duration(&self) -> f32 {
        self.transition_duration.get()
    }

    pub(crate) fn set_transition_duration(&self, value: f32) {
        self.transition_duration.set(value);
    }
}
