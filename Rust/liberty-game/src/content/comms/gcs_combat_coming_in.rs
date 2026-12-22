use crate::common::ObjectId;
use crate::content::VoiceFlags;
use crate::content::comms::GcsLine;
use crate::content::comms::GcsLineBase;
use crate::content::comms::GcsLineParts;
use crate::content::comms::GcsSpeakers;
use crate::content::systems::SystemInfo;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GcsCombatComingIn {
    pub this: Weak<Self>,
    pub base: GcsLineBase,
}

impl GcsCombatComingIn {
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
    fn build(&self, system: &Rc<SystemInfo>) {
        let line = self.gcs_line_rc();
        let base = &self.base;
        let npc = match system.find_ship(base.sender.get()) {
            Some(npc) if GcsLineParts::use_sender_voice(&line, VoiceFlags::CombatLevel2) => npc,
            _ => {
                base.system.replace(None);
                return;
            }
        };
        GcsLineBase::draw_single_variant();
        GcsLineParts::begin_line(&line, 2);
        line.add_line(&GcsLineParts::get_line_variant(
            "gcs_misc_ack",
            "-",
            base.voice.get(),
        ));
        line.add_line(&GcsLineParts::get_line_variant(
            &GcsLineParts::number_line("gcs_combat_comingin", GcsSpeakers::in_group(&npc), ""),
            "-",
            base.voice.get(),
        ));
    }
}

impl GcsLine for GcsCombatComingIn {
    fn gcs_line_base(&self) -> &GcsLineBase {
        &self.base
    }
    fn gcs_line_rc(&self) -> Rc<dyn GcsLine> {
        self.rc()
    }
}
