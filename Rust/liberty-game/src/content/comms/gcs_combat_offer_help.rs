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
pub struct GcsCombatOfferHelp {
    pub this: Weak<Self>,
    pub base: GcsLineBase,
}

impl GcsCombatOfferHelp {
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
        let other = system.find_ship(base.receiver.get());
        let (npc, other) = match (npc, other) {
            (Some(npc), Some(other))
                if GcsLineParts::use_sender_voice(&line, VoiceFlags::CombatLevel2) =>
            {
                (npc, other)
            }
            _ => {
                base.system.replace(None);
                return;
            }
        };
        GcsLineBase::draw_single_variant();
        GcsLineParts::begin_line(&line, 9);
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
            &other.controlled_object_rc(),
        ));
        line.add_line(&GcsLineParts::get_call_sign_line(
            CallSignPart::Designation,
            &other,
            None,
        ));
        line.add_line(&GcsLineParts::get_call_sign_line(
            CallSignPart::Wing,
            &other,
            Some("-"),
        ));
        line.add_line(&GcsLineParts::get_line_variant(
            "gcs_combat_offerhelp",
            "-",
            base.voice.get(),
        ));
    }
}

impl GcsLine for GcsCombatOfferHelp {
    fn gcs_line_base(&self) -> &GcsLineBase {
        &self.base
    }
    fn gcs_line_rc(&self) -> Rc<dyn GcsLine> {
        self.rc()
    }
}
