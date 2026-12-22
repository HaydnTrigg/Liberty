use crate::content::comms::GcsCopyableSequence;
use crate::content::comms::GcsCopyableSequenceBase;
use crate::content::comms::GcsSequence;
use crate::content::comms::GcsSequenceBase;
use crate::content::encounters::EncounterCommEvent;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct EncounterCondition {
    pub this: Weak<Self>,
    pub base: GcsCopyableSequenceBase,
    pub started: Cell<bool>,
    pub delay: Cell<f32>,
    pub event: Cell<EncounterCommEvent>,
}

impl EncounterCondition {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GcsCopyableSequenceBase::new(),
            started: Cell::new(Default::default()),
            delay: Cell::new(Default::default()),
            event: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<EncounterCondition> {
        let copy = EncounterCondition::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<EncounterCondition>) {
        let lines = other.gcs_sequence_base().lines.borrow().clone();
        let sequence = self.gcs_sequence_base();
        sequence.lines.borrow_mut().clear();
        sequence.lines.borrow_mut().extend(lines);
        sequence.done.set(other.gcs_sequence_base().done.get());
        self.started.set(other.started.get());
        self.delay.set(other.delay.get());
        self.event.set(other.event.get());
    }
}

impl GcsSequence for EncounterCondition {
    fn gcs_sequence_base(&self) -> &GcsSequenceBase {
        &self.base.base
    }
    fn gcs_sequence_rc(&self) -> Rc<dyn GcsSequence> {
        self.rc()
    }
    fn is_valid(&self) -> bool {
        if !self.started.get() {
            return false;
        }
        let lines = self.gcs_sequence_base().lines.borrow().clone();
        for line in lines {
            if !line.can_send() {
                return false;
            }
        }
        true
    }
}

impl GcsCopyableSequence for EncounterCondition {
    fn gcs_copyable_sequence_base(&self) -> &GcsCopyableSequenceBase {
        &self.base
    }
    fn gcs_copyable_sequence_rc(&self) -> Rc<dyn GcsCopyableSequence> {
        self.rc()
    }
    fn clone_sequence(&self) -> Rc<dyn GcsCopyableSequence> {
        let copy = EncounterCondition::duplicate(self);
        copy.clone_lines();
        copy
    }
}
