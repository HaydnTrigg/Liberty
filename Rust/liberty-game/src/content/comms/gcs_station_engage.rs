use crate::common::ObjectId;
use crate::content::VoiceFlags;
use crate::content::comms::GcsLine;
use crate::content::comms::GcsLineBase;
use crate::content::comms::GcsLineParts;
use crate::content::systems::SystemInfo;
use crate::game_random::GameRandom;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GcsStationEngage {
    pub this: Weak<Self>,
    pub base: GcsLineBase,
}

impl GcsStationEngage {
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
        let base_line = GcsLineParts::get_destination_line(base.sender.get());
        if base_line.is_empty() {
            return;
        }
        match GameRandom::index(2) {
            0 => {
                GcsLineParts::begin_line(&line, 1);
                line.add_line(&GcsLineParts::get_line_variant(
                    "gcs_combat_manturrets",
                    "-",
                    base.voice.get(),
                ));
            }
            1 => {
                GcsLineParts::begin_line(&line, 4);
                line.add_line(&GcsLineParts::get_line_variant(
                    "gcs_combat_attentionallunits",
                    "-",
                    base.voice.get(),
                ));
                line.add_line("gcs_misc_thisis+");
                line.add_line(&base_line);
                line.add_line(&GcsLineParts::get_line_variant(
                    "gcs_combat_announce_engage",
                    "-",
                    base.voice.get(),
                ));
            }
            _ => {}
        }
    }
}

impl GcsLine for GcsStationEngage {
    fn gcs_line_base(&self) -> &GcsLineBase {
        &self.base
    }
    fn gcs_line_rc(&self) -> Rc<dyn GcsLine> {
        self.rc()
    }
}
