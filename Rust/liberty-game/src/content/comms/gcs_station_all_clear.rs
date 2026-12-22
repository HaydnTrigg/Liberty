use crate::common::ObjectId;
use crate::content::VoiceFlags;
use crate::content::comms::GcsLine;
use crate::content::comms::GcsLineBase;
use crate::content::comms::GcsLineParts;
use crate::content::systems::SystemInfo;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GcsStationAllClear {
    pub this: Weak<Self>,
    pub base: GcsLineBase,
}

impl GcsStationAllClear {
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
        if !GcsLineParts::use_sender_voice(&line, VoiceFlags::CombatDock) {
            return;
        }
        GcsLineBase::draw_single_variant();
        GcsLineParts::begin_line(&line, 4);
        line.add_line(&GcsLineParts::get_line_variant(
            "gcs_combat_attentionallunits",
            "-",
            base.voice.get(),
        ));
        line.add_line("gcs_misc_thisis+");
        line.add_line(&GcsLineParts::get_destination_line(base.sender.get()));
        line.add_line(&GcsLineParts::get_line_variant(
            "gcs_combat_announce_allclear",
            "-",
            base.voice.get(),
        ));
    }
}

impl GcsLine for GcsStationAllClear {
    fn gcs_line_base(&self) -> &GcsLineBase {
        &self.base
    }
    fn gcs_line_rc(&self) -> Rc<dyn GcsLine> {
        self.rc()
    }
}
