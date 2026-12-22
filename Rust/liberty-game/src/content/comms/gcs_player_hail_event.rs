use crate::content::NpcShip;
use crate::content::comms::GcsEvent;
use crate::content::comms::GcsEventBase;
use crate::content::comms::GcsEventKind;
use crate::content::players::ContentPlayer;
use crate::content::systems::SystemInfo;
use std::rc::Rc;
use std::rc::Weak;

pub struct GcsPlayerHailEvent {
    pub this: Weak<Self>,
    pub base: GcsEventBase,
    pub player: Rc<ContentPlayer>,
    pub npc: Rc<NpcShip>,
}

impl GcsPlayerHailEvent {
    pub fn new(system: &Rc<SystemInfo>, player: Rc<ContentPlayer>, npc: Rc<NpcShip>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GcsEventBase::new(Some(system.clone())),
            player,
            npc,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl GcsEvent for GcsPlayerHailEvent {
    fn gcs_event_base(&self) -> &GcsEventBase {
        &self.base
    }
    fn gcs_event_rc(&self) -> Rc<dyn GcsEvent> {
        self.rc()
    }
    fn get_event_type(&self) -> GcsEventKind {
        GcsEventKind::PlayerHail
    }
}
