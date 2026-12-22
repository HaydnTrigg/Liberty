use crate::common::ObjectId;
use crate::content::comms::GcsEvent;
use crate::content::comms::GcsEventBase;
use crate::content::systems::SystemInfo;
use std::cell::Cell;
use std::rc::Rc;

#[derive(Default)]
pub struct GcsCommEventBase {
    pub base: GcsEventBase,
    pub sender: Cell<ObjectId>,
    pub receiver: Cell<ObjectId>,
}

impl GcsCommEventBase {
    pub fn new(system: Option<&Rc<SystemInfo>>) -> Self {
        Self {
            base: GcsEventBase::new(system.cloned()),
            sender: Cell::new(ObjectId::none()),
            receiver: Cell::new(ObjectId::none()),
        }
    }
    pub fn new_sender_receiver(
        system: Option<&Rc<SystemInfo>>,
        sender: ObjectId,
        receiver: ObjectId,
    ) -> Self {
        Self {
            base: GcsEventBase::new(system.cloned()),
            sender: Cell::new(sender),
            receiver: Cell::new(receiver),
        }
    }
}

pub trait GcsCommEvent: GcsEvent {
    fn gcs_comm_event_base(&self) -> &GcsCommEventBase;
    fn gcs_comm_event_rc(&self) -> Rc<dyn GcsCommEvent>;
}
