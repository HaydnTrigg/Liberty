use crate::content::NpcShip;
use crate::content::comms::GcsChatterTopic;
use crate::content::comms::GcsEvent;
use crate::content::comms::GcsEventBase;
use crate::content::comms::GcsEventKind;
use crate::content::systems::SystemInfo;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct GcsChatterEvent {
    pub this: Weak<Self>,
    pub base: GcsEventBase,
    pub npc: Rc<NpcShip>,
    pub topic: Cell<GcsChatterTopic>,
}

impl GcsChatterEvent {
    pub fn new(system: Option<&Rc<SystemInfo>>, npc: Rc<NpcShip>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GcsEventBase::new(system.cloned()),
            npc,
            topic: Cell::new(GcsChatterTopic::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl GcsEvent for GcsChatterEvent {
    fn gcs_event_base(&self) -> &GcsEventBase {
        &self.base
    }
    fn gcs_event_rc(&self) -> Rc<dyn GcsEvent> {
        self.rc()
    }
    fn get_event_type(&self) -> GcsEventKind {
        GcsEventKind::Chatter
    }
}
