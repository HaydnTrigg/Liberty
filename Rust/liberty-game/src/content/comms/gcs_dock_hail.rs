use crate::common::ObjectId;
use crate::content::ReputationScale;
use crate::content::VoiceFlags;
use crate::content::comms::CallSignPart;
use crate::content::comms::GcsLine;
use crate::content::comms::GcsLineBase;
use crate::content::comms::GcsLineParts;
use crate::content::systems::SystemInfo;
use crate::game_random::GameRandom;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GcsDockHail {
    pub this: Weak<Self>,
    pub base: GcsLineBase,
}

impl GcsDockHail {
    pub fn new(
        system: &Rc<SystemInfo>,
        sender: ObjectId,
        receiver: ObjectId,
        attitude: f32,
    ) -> Rc<Self> {
        let this = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GcsLineBase::new(Some(system.clone()), sender, receiver),
        });
        this.build(system, attitude);
        this
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn build(&self, system: &Rc<SystemInfo>, attitude: f32) {
        let line = self.gcs_line_rc();
        let base = &self.base;
        let npc = match system.find_ship(base.receiver.get()) {
            Some(npc) if GcsLineParts::use_sender_voice(&line, VoiceFlags::HailDock) => npc,
            _ => {
                base.system.replace(None);
                return;
            }
        };
        if attitude > ReputationScale::HOSTILE {
            match GameRandom::index(2) {
                0 => {
                    GcsLineParts::begin_line(&line, 6);
                    line.add_line("gcs_misc_thisis+");
                    line.add_line(&GcsLineParts::get_destination_line(base.sender.get()));
                    line.add_line("gcs_misc_to");
                    line.add_line(&GcsLineParts::get_ship_line(&npc));
                    line.add_line(&GcsLineParts::get_call_sign_line(
                        CallSignPart::Kind,
                        &npc,
                        None,
                    ));
                    line.add_line(&GcsLineParts::get_line_variant(
                        "gcs_dockhail_dock_idreq",
                        "-",
                        base.voice.get(),
                    ));
                }
                1 => {
                    GcsLineParts::begin_line(&line, 7);
                    line.add_line("gcs_dockhail_dock_incoming+");
                    line.add_line(&GcsLineParts::get_ship_line(&npc));
                    line.add_line(&GcsLineParts::get_call_sign_line(
                        CallSignPart::Kind,
                        &npc,
                        None,
                    ));
                    line.add_line("gcs_misc_thisis+");
                    line.add_line(&GcsLineParts::get_destination_line(base.sender.get()));
                    line.add_line(&GcsLineParts::get_line_variant(
                        "gcs_dockhail_dock_hailmethod",
                        "-",
                        base.voice.get(),
                    ));
                    line.add_line(&GcsLineParts::get_line_variant(
                        "gcs_dockhail_dock_idreq",
                        "-",
                        base.voice.get(),
                    ));
                }
                _ => {}
            }
        } else {
            GcsLineParts::begin_line(&line, 4);
            line.add_line("gcs_dockhail_dock_incoming+");
            line.add_line(&GcsLineParts::get_ship_line(&npc));
            line.add_line(&GcsLineParts::get_call_sign_line(
                CallSignPart::Kind,
                &npc,
                None,
            ));
            line.add_line(&GcsLineParts::get_line_variant(
                "gcs_dhail_nopermission",
                "-",
                base.voice.get(),
            ));
        }
    }
}

impl GcsLine for GcsDockHail {
    fn gcs_line_base(&self) -> &GcsLineBase {
        &self.base
    }
    fn gcs_line_rc(&self) -> Rc<dyn GcsLine> {
        self.rc()
    }
}
