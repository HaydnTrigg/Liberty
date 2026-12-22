use crate::common::ObjectId;
use crate::content::VoiceFlags;
use crate::content::comms::CallSignPart;
use crate::content::comms::GcsLine;
use crate::content::comms::GcsLineBase;
use crate::content::comms::GcsLineParts;
use crate::content::systems::SystemInfo;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GcsDockHailReceived {
    pub this: Weak<Self>,
    pub base: GcsLineBase,
}

impl GcsDockHailReceived {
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
        let npc = match system.find_ship(base.receiver.get()) {
            Some(npc) if GcsLineParts::use_sender_voice(&line, VoiceFlags::HailDock) => npc,
            _ => {
                base.system.replace(None);
                return;
            }
        };
        GcsLineParts::begin_line(&line, 5);
        line.add_line(&GcsLineParts::get_line_variant(
            "gcs_dockhail_dock_transreceived",
            "+",
            base.voice.get(),
        ));
        line.add_line(&GcsLineParts::get_faction_line(&npc.controlled_object_rc()));
        line.add_line(&GcsLineParts::get_call_sign_line(
            CallSignPart::Designation,
            &npc,
            None,
        ));
        line.add_line(&GcsLineParts::get_call_sign_line(
            CallSignPart::Wing,
            &npc,
            Some("-"),
        ));
        line.add_line(&GcsLineParts::get_line_variant(
            "gcs_dockhail_dock_whereheaded",
            "+",
            base.voice.get(),
        ));
    }
}

impl GcsLine for GcsDockHailReceived {
    fn gcs_line_base(&self) -> &GcsLineBase {
        &self.base
    }
    fn gcs_line_rc(&self) -> Rc<dyn GcsLine> {
        self.rc()
    }
}
