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
pub struct GcsCombatEngaging {
    pub this: Weak<Self>,
    pub base: GcsLineBase,
}

impl GcsCombatEngaging {
    pub fn new(system: &Rc<SystemInfo>, sender: ObjectId, target_id: ObjectId) -> Rc<Self> {
        let this = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GcsLineBase::new(Some(system.clone()), sender, ObjectId::none()),
        });
        this.build(system, target_id);
        this
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn build(&self, system: &Rc<SystemInfo>, target_id: ObjectId) {
        let line = self.gcs_line_rc();
        let base = &self.base;
        if !GcsLineParts::use_sender_voice(&line, VoiceFlags::CombatLevel2) {
            return;
        }
        let Some(target) = system.find_ship(target_id) else {
            base.system.replace(None);
            return;
        };
        GcsLineBase::draw_single_variant();
        GcsLineParts::begin_line(&line, 4);
        line.add_line(&GcsLineParts::get_line_variant(
            "gcs_combat_engaging",
            "+",
            base.voice.get(),
        ));
        line.add_line(&GcsLineParts::get_faction_line(
            &target.controlled_object_rc(),
        ));
        if *base.lines.borrow().last().expect("Index was out of range. Must be non-negative and less than the size of the collection.") == 0 {
            base.system.replace(None);
            return;
        }
        line.add_line(&GcsLineParts::get_call_sign_line(
            CallSignPart::Designation,
            &target,
            None,
        ));
        if *base.lines.borrow().last().expect("Index was out of range. Must be non-negative and less than the size of the collection.") == 0 {
            base.system.replace(None);
            return;
        }
        line.add_line(&GcsLineParts::get_call_sign_line(
            CallSignPart::Wing,
            &target,
            Some("-"),
        ));
        if *base.lines.borrow().last().expect("Index was out of range. Must be non-negative and less than the size of the collection.") == 0 {
            base.system.replace(None);
        }
    }
}

impl GcsLine for GcsCombatEngaging {
    fn gcs_line_base(&self) -> &GcsLineBase {
        &self.base
    }
    fn gcs_line_rc(&self) -> Rc<dyn GcsLine> {
        self.rc()
    }
}
