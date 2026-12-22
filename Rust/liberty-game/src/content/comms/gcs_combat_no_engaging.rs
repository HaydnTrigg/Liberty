use crate::common::ObjectId;
use crate::common::ai::CombatState;
use crate::content::VoiceFlags;
use crate::content::comms::GcsLine;
use crate::content::comms::GcsLineBase;
use crate::content::comms::GcsLineParts;
use crate::content::systems::SystemInfo;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GcsCombatNoEngaging {
    pub this: Weak<Self>,
    pub base: GcsLineBase,
}

impl GcsCombatNoEngaging {
    pub fn new(
        system: &Rc<SystemInfo>,
        sender: ObjectId,
        receiver: ObjectId,
        reason: CombatState,
    ) -> Rc<Self> {
        let this = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GcsLineBase::new(Some(system.clone()), sender, receiver),
        });
        this.build(system, reason);
        this
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn build(&self, _system: &Rc<SystemInfo>, reason: CombatState) {
        let line = self.gcs_line_rc();
        let base = &self.base;
        if !GcsLineParts::use_sender_voice(&line, VoiceFlags::CombatLevel2) {
            return;
        }
        GcsLineBase::draw_single_variant();
        GcsLineParts::begin_line(&line, 2);
        line.add_line(&GcsLineParts::get_line_variant(
            "gcs_combat_noengaging",
            "+",
            base.voice.get(),
        ));
        line.add_line(if reason == CombatState::TooHostile {
            "gcs_combat_noengagereason_tootough_01-"
        } else {
            "gcs_combat_noengagereason_toofar_01-"
        });
    }
}

impl GcsLine for GcsCombatNoEngaging {
    fn gcs_line_base(&self) -> &GcsLineBase {
        &self.base
    }
    fn gcs_line_rc(&self) -> Rc<dyn GcsLine> {
        self.rc()
    }
}
