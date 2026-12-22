use crate::common::ObjectId;
use crate::content::comms::GcsEvent;
use crate::content::comms::GcsEventBase;
use crate::content::comms::GcsEventKind;
use crate::content::systems::SystemInfo;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GcsScanEvent {
    pub this: Weak<Self>,
    pub base: GcsEventBase,
    pub kind: GcsEventKind,
    pub scanner: ObjectId,
    pub target: Cell<ObjectId>,
    pub loot_taker: ObjectId,
}

impl GcsScanEvent {
    pub fn new(system: Option<&Rc<SystemInfo>>, kind: GcsEventKind, scanner: ObjectId) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GcsEventBase::new(system.cloned()),
            kind,
            scanner,
            target: Cell::new(ObjectId::none()),
            loot_taker: ObjectId::none(),
        })
    }
    pub fn new_target_loot_taker(
        system: Option<&Rc<SystemInfo>>,
        kind: GcsEventKind,
        scanner: ObjectId,
        target: ObjectId,
        loot_taker: ObjectId,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GcsEventBase::new(system.cloned()),
            kind,
            scanner,
            target: Cell::new(target),
            loot_taker,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl GcsEvent for GcsScanEvent {
    fn gcs_event_base(&self) -> &GcsEventBase {
        &self.base
    }
    fn gcs_event_rc(&self) -> Rc<dyn GcsEvent> {
        self.rc()
    }
    fn get_event_type(&self) -> GcsEventKind {
        self.kind
    }
}
