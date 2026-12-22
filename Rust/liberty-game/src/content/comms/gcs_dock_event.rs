use crate::common::ObjectId;
use crate::common::TerminalType;
use crate::content::comms::GcsCommEvent;
use crate::content::comms::GcsCommEventBase;
use crate::content::comms::GcsEvent;
use crate::content::comms::GcsEventBase;
use crate::content::comms::GcsEventKind;
use crate::content::systems::SystemInfo;
use crate::server::DockHostResponse;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GcsDockEvent {
    pub this: Weak<Self>,
    pub base: GcsCommEventBase,
    pub dock_index: Cell<i32>,
    pub dock_type: Cell<TerminalType>,
    pub response: Cell<DockHostResponse>,
    pub cleared: Cell<bool>,
}

impl GcsDockEvent {
    pub fn new(system: Option<&Rc<SystemInfo>>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GcsCommEventBase::new_sender_receiver(system, ObjectId::none(), ObjectId::none()),
            dock_index: Cell::new(-1),
            dock_type: Cell::new(TerminalType::default()),
            response: Cell::new(DockHostResponse::Dock),
            cleared: Cell::new(false),
        })
    }
    pub fn new_target_ship_response(
        system: Option<&Rc<SystemInfo>>,
        target: ObjectId,
        ship: ObjectId,
        response: DockHostResponse,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GcsCommEventBase::new_sender_receiver(system, target, ship),
            dock_index: Cell::new(-1),
            dock_type: Cell::new(TerminalType::default()),
            response: Cell::new(response),
            cleared: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl GcsEvent for GcsDockEvent {
    fn gcs_event_base(&self) -> &GcsEventBase {
        &self.base.base
    }
    fn gcs_event_rc(&self) -> Rc<dyn GcsEvent> {
        self.rc()
    }
    fn get_event_type(&self) -> GcsEventKind {
        GcsEventKind::Docking
    }
}

impl GcsCommEvent for GcsDockEvent {
    fn gcs_comm_event_base(&self) -> &GcsCommEventBase {
        &self.base
    }
    fn gcs_comm_event_rc(&self) -> Rc<dyn GcsCommEvent> {
        self.rc()
    }
}
