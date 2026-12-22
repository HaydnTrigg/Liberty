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
pub struct GcsScanAnnounce {
    pub this: Weak<Self>,
    pub base: GcsLineBase,
}

impl GcsScanAnnounce {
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
        let npc = system.find_ship(base.sender.get());
        let target = system.find_ship(base.receiver.get());
        let (npc, target) = match (npc, target) {
            (Some(npc), Some(target))
                if GcsLineParts::use_sender_voice(&line, VoiceFlags::Scan) =>
            {
                (npc, target)
            }
            _ => {
                base.system.replace(None);
                return;
            }
        };
        GcsLineBase::draw_single_variant();
        GcsLineParts::begin_line(&line, 11);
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
        line.add_line("gcs_misc_to");
        line.add_line(&GcsLineParts::get_faction_line(
            &target.controlled_object_rc(),
        ));
        line.add_line(&GcsLineParts::get_call_sign_line(
            CallSignPart::Designation,
            &target,
            None,
        ));
        line.add_line(&GcsLineParts::get_call_sign_line(
            CallSignPart::Wing,
            &target,
            None,
        ));
        line.add_line("gcs_misc_dash");
        line.add_line(&GcsLineParts::get_call_sign_line(
            CallSignPart::Number,
            &target,
            None,
        ));
        line.add_line(&GcsLineParts::get_line_variant(
            "gcs_scan_announce",
            "-",
            base.voice.get(),
        ));
    }
}

impl GcsLine for GcsScanAnnounce {
    fn gcs_line_base(&self) -> &GcsLineBase {
        &self.base
    }
    fn gcs_line_rc(&self) -> Rc<dyn GcsLine> {
        self.rc()
    }
}
