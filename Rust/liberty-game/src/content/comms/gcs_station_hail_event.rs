use crate::content::comms::GcsCommEvent;
use crate::content::comms::GcsCommEventBase;
use crate::content::comms::GcsEvent;
use crate::content::comms::GcsEventBase;
use crate::content::comms::GcsEventKind;
use crate::content::systems::SystemInfo;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GcsStationHailEvent {
    pub this: Weak<Self>,
    pub base: GcsCommEventBase,
}

impl GcsStationHailEvent {
    pub fn new(system: Option<&Rc<SystemInfo>>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GcsCommEventBase::new(system),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl GcsEvent for GcsStationHailEvent {
    fn gcs_event_base(&self) -> &GcsEventBase {
        &self.base.base
    }
    fn gcs_event_rc(&self) -> Rc<dyn GcsEvent> {
        self.rc()
    }
    fn get_event_type(&self) -> GcsEventKind {
        GcsEventKind::StationHail
    }
}

impl GcsCommEvent for GcsStationHailEvent {
    fn gcs_comm_event_base(&self) -> &GcsCommEventBase {
        &self.base
    }
    fn gcs_comm_event_rc(&self) -> Rc<dyn GcsCommEvent> {
        self.rc()
    }
}
