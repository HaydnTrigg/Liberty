use crate::common::ObjectId;
use crate::common::SystemId;
use crate::content::VoiceFlags;
use crate::content::comms::GcsLine;
use crate::content::comms::GcsLineBase;
use crate::content::comms::GcsLineParts;
use crate::content::systems::SystemInfo;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GcsJumpGateOpen {
    pub this: Weak<Self>,
    pub base: GcsLineBase,
}

impl GcsJumpGateOpen {
    pub fn new(
        system: &Rc<SystemInfo>,
        sender: ObjectId,
        receiver: ObjectId,
        destination: SystemId,
    ) -> Rc<Self> {
        let this = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GcsLineBase::new(Some(system.clone()), sender, receiver),
        });
        this.build(system, destination);
        this
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn build(&self, _system: &Rc<SystemInfo>, destination: SystemId) {
        let line = self.gcs_line_rc();
        let base = &self.base;
        if !GcsLineParts::use_sender_voice(&line, VoiceFlags::DockRequestDocker) {
            return;
        }
        GcsLineBase::draw_single_variant();
        GcsLineParts::begin_line(&line, 3);
        line.add_line(&GcsLineParts::get_line_variant(
            "gcs_dockrequest_jumpgateopen",
            "-",
            base.voice.get(),
        ));
        line.add_line(&GcsLineParts::get_line_variant(
            "gcs_dockrequest_goingto",
            "+",
            base.voice.get(),
        ));
        line.add_line(&GcsLineParts::get_system_line(destination));
    }
}

impl GcsLine for GcsJumpGateOpen {
    fn gcs_line_base(&self) -> &GcsLineBase {
        &self.base
    }
    fn gcs_line_rc(&self) -> Rc<dyn GcsLine> {
        self.rc()
    }
}
