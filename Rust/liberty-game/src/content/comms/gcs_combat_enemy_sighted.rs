use crate::common::ObjectId;
use crate::content::VoiceFlags;
use crate::content::comms::GcsLine;
use crate::content::comms::GcsLineBase;
use crate::content::comms::GcsLineParts;
use crate::content::systems::SystemInfo;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GcsCombatEnemySighted {
    pub this: Weak<Self>,
    pub base: GcsLineBase,
}

impl GcsCombatEnemySighted {
    pub fn new(system: &Rc<SystemInfo>, sender: ObjectId, receiver: ObjectId) -> Rc<Self> {
        let this = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GcsLineBase::new(Some(system.clone()), sender, receiver),
        });
        GcsLineParts::add_single_line(
            &this.gcs_line_rc(),
            VoiceFlags::CombatLevel1,
            "gcs_combat_announce_enemysighted",
        );
        this
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl GcsLine for GcsCombatEnemySighted {
    fn gcs_line_base(&self) -> &GcsLineBase {
        &self.base
    }
    fn gcs_line_rc(&self) -> Rc<dyn GcsLine> {
        self.rc()
    }
}
