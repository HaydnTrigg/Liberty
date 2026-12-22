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
pub struct GcsDockGranted {
    pub this: Weak<Self>,
    pub base: GcsLineBase,
}

impl GcsDockGranted {
    pub fn new(
        system: &Rc<SystemInfo>,
        sender: ObjectId,
        receiver: ObjectId,
        dock_type: TerminalType,
        dock_index: i32,
    ) -> Rc<Self> {
        let this = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GcsLineBase::new(Some(system.clone()), sender, receiver),
        });
        this.build(system, dock_type, dock_index);
        this
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn build(&self, _system: &Rc<SystemInfo>, dock_type: TerminalType, dock_index: i32) {
        let line = self.gcs_line_rc();
        let base = &self.base;
        if !GcsLineParts::use_sender_voice(&line, VoiceFlags::DockRequestDock) {
            return;
        }
        if dock_type == TerminalType::Ring {
            GcsLineParts::begin_line(&line, 6);
            line.add_line(&GcsLineParts::get_line_variant(
                "gcs_misc_ack",
                "-",
                base.voice.get(),
            ));
            line.add_line("gcs_dockrequest_yourrequest+");
            line.add_line("gcs_dockrequest_toland");
            line.add_line(&GcsLineParts::get_line_variant(
                "gcs_dockrequest_granted",
                "-",
                base.voice.get(),
            ));
            line.add_line(&GcsLineParts::get_line_variant(
                "gcs_dockrequest_proceed",
                "+",
                base.voice.get(),
            ));
            line.add_line("gcs_dockrequest_toland-");
            return;
        }
        GcsLineParts::begin_line(&line, if dock_index <= 20 { 7 } else { 8 });
        line.add_line(&GcsLineParts::get_line_variant(
            "gcs_misc_ack",
            "-",
            base.voice.get(),
        ));
        line.add_line("gcs_dockrequest_yourrequest+");
        line.add_line(&GcsLineParts::dock_type_line(dock_type, ""));
        line.add_line(&GcsLineParts::get_line_variant(
            "gcs_dockrequest_granted",
            "-",
            base.voice.get(),
        ));
        line.add_line(&GcsLineParts::get_line_variant(
            "gcs_dockrequest_proceed",
            "+",
            base.voice.get(),
        ));
        line.add_line(&GcsLineParts::dock_type_line(dock_type, "_number"));
        if dock_index <= 20 {
            line.add_line(&GcsLineParts::number_text(dock_index.wrapping_add(1), "-"));
        } else {
            let digits = GcsLineParts::get_number_lines(dock_index.wrapping_add(1), "-");
            line.add_line(&digits[0]);
            line.add_line(&digits[1]);
        }
    }
}

impl GcsLine for GcsDockGranted {
    fn gcs_line_base(&self) -> &GcsLineBase {
        &self.base
    }
    fn gcs_line_rc(&self) -> Rc<dyn GcsLine> {
        self.rc()
    }
}
