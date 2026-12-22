use crate::common::ObjectId;
use crate::common::TerminalType;
use crate::content::VoiceFlags;
use crate::content::comms::CallSignPart;
use crate::content::comms::GcsLine;
use crate::content::comms::GcsLineBase;
use crate::content::comms::GcsLineParts;
use crate::content::systems::SystemInfo;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GcsDockRequest {
    pub this: Weak<Self>,
    pub base: GcsLineBase,
}

impl GcsDockRequest {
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
    fn build(&self, system: &Rc<SystemInfo>, dock_type: TerminalType) {
        let line = self.gcs_line_rc();
        let base = &self.base;
        let npc = match system.find_ship(base.sender.get()) {
            Some(npc) if GcsLineParts::use_sender_voice(&line, VoiceFlags::DockRequestDocker) => {
                npc
            }
            _ => {
                base.system.replace(None);
                return;
            }
        };
        GcsLineBase::draw_single_variant();
        GcsLineParts::begin_line(&line, 10);
        line.add_line("gcs_misc_thisis+");
        line.add_line(&GcsLineParts::get_faction_line(&npc.controlled_object_rc()));
        line.add_line(&GcsLineParts::get_call_sign_line(
            CallSignPart::Designation,
            &npc,
            None,
        ));
        line.add_line(&GcsLineParts::get_call_sign_line(
            CallSignPart::Wing,
            &npc,
            None,
        ));
        line.add_line("gcs_misc_dash");
        line.add_line(&GcsLineParts::get_call_sign_line(
            CallSignPart::Number,
            &npc,
            None,
        ));
        line.add_line("gcs_misc_to");
        line.add_line(&GcsLineParts::get_destination_line(base.receiver.get()));
        line.add_line(&GcsLineParts::get_line_variant(
            "gcs_dockrequest_request",
            "+",
            base.voice.get(),
        ));
        line.add_line(&GcsLineParts::dock_type_line(dock_type, "-"));
    }
}

impl GcsLine for GcsDockRequest {
    fn gcs_line_base(&self) -> &GcsLineBase {
        &self.base
    }
    fn gcs_line_rc(&self) -> Rc<dyn GcsLine> {
        self.rc()
    }
}
