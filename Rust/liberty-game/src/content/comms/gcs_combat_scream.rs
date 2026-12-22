use crate::common::ObjectId;
use crate::content::comms::GcsLine;
use crate::content::comms::GcsLineBase;
use crate::content::comms::GcsLineParts;
use crate::content::systems::SystemInfo;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GcsCombatScream {
    pub this: Weak<Self>,
    pub base: GcsLineBase,
}

impl GcsCombatScream {
    pub fn new(system: &Rc<SystemInfo>, sender: ObjectId, receiver: ObjectId) -> Rc<Self> {
        let this = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GcsLineBase::new(Some(system.clone()), sender, receiver),
        });
        this.build(system);
        this
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn build(&self, _system: &Rc<SystemInfo>) {
        let line = self.gcs_line_rc();
        let base = &self.base;
        if !GcsLineBase::use_combat_voice(&line) {
            return;
        }
        GcsLineBase::draw_single_variant();
        GcsLineParts::begin_line(&line, 1);
        line.add_line(&GcsLineParts::get_line_variant(
            "gcs_combat_scream",
            "-",
            base.voice.get(),
        ));
    }
}

impl GcsLine for GcsCombatScream {
    fn gcs_line_base(&self) -> &GcsLineBase {
        &self.base
    }
    fn gcs_line_rc(&self) -> Rc<dyn GcsLine> {
        self.rc()
    }
}
