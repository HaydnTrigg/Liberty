use crate::content::comms::GcsEventKind;
use crate::content::systems::SystemInfo;
use std::any::Any;
use std::rc::Rc;

#[derive(Default)]
pub struct GcsEventBase {
    pub system: Option<Rc<SystemInfo>>,
}

impl GcsEventBase {
    pub fn new(system: Option<Rc<SystemInfo>>) -> Self {
        Self { system }
    }
}

pub trait GcsEvent: Any {
    fn gcs_event_base(&self) -> &GcsEventBase;
    fn gcs_event_rc(&self) -> Rc<dyn GcsEvent>;
    fn get_event_type(&self) -> GcsEventKind;
    fn required_system(&self) -> Rc<SystemInfo> {
        self.gcs_event_base()
            .system
            .clone()
            .expect("The comm event has no system.")
    }
}
