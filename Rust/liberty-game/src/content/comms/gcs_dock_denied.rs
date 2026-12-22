use crate::common::ObjectId;
use crate::common::TerminalType;
use crate::content::VoiceFlags;
use crate::content::comms::GcsLine;
use crate::content::comms::GcsLineBase;
use crate::content::comms::GcsLineParts;
use crate::content::systems::SystemInfo;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GcsDockDenied {
    pub this: Weak<Self>,
    pub base: GcsLineBase,
}

impl GcsDockDenied {
    pub fn new(
        system: &Rc<SystemInfo>,
        sender: ObjectId,
        receiver: ObjectId,
        dock_type: TerminalType,
    ) -> Rc<Self> {
        let this = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GcsLineBase::new(Some(system.clone()), sender, receiver),
        });
        this.build(system, dock_type);
        this
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn build(&self, _system: &Rc<SystemInfo>, dock_type: TerminalType) {
        let line = self.gcs_line_rc();
        let base = &self.base;
        if !GcsLineParts::use_sender_voice(&line, VoiceFlags::DockRequestDock) {
            return;
        }
        GcsLineBase::draw_single_variant();
        GcsLineParts::begin_line(&line, 5);
        line.add_line(&GcsLineParts::get_line_variant(
            "gcs_misc_ack",
            "-",
            base.voice.get(),
        ));
        line.add_line("gcs_dockrequest_yourrequest+");
        line.add_line(&GcsLineParts::dock_type_line(dock_type, ""));
        line.add_line(&GcsLineParts::get_line_variant(
            "gcs_dockrequest_denied",
            "-",
            base.voice.get(),
        ));
        line.add_line(&GcsLineParts::get_line_variant(
            "gcs_dockrequest_nofit",
            "-",
            base.voice.get(),
        ));
    }
}

impl GcsLine for GcsDockDenied {
    fn gcs_line_base(&self) -> &GcsLineBase {
        &self.base
    }
    fn gcs_line_rc(&self) -> Rc<dyn GcsLine> {
        self.rc()
    }
}
