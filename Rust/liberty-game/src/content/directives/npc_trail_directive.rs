use crate::common::ObjectId;
use crate::content::NameLimits;
use crate::content::NpcDirectives;
use crate::content::directives::NpcDirective;
use crate::content::directives::NpcDirectiveBase;
use crate::content::directives::NpcDirectiveType;
use crate::server::ShipAiOperation;
use crate::server::ShipAiTrailDirective;
use liberty_files::ini::IniReader;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct NpcTrailDirective {
    pub this: Weak<Self>,
    pub base: NpcDirectiveBase,
    pub operation: Rc<ShipAiTrailDirective>,
    pub target_name: RefCell<String>,
}

impl NpcTrailDirective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NpcDirectiveBase::new(),
            operation: ShipAiTrailDirective::new(),
            target_name: RefCell::new(String::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn target_name(&self) -> String {
        self.target_name.borrow().clone()
    }
    pub fn set_target_name(&self, value: String) {
        *self.target_name.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
    pub fn set_target(&self, target: ObjectId, distance: f32) {
        self.operation.target.set(target);
        self.operation.distance.set(distance);
    }
}

impl NpcDirective for NpcTrailDirective {
    fn npc_directive_base(&self) -> &NpcDirectiveBase {
        &self.base
    }
    fn npc_directive_rc(&self) -> Rc<dyn NpcDirective> {
        self.rc()
    }
    fn execute(&self, npc: &Rc<dyn NpcDirectives>) -> bool {
        let mut target = self.operation.target.get();
        let missing =
            NpcDirectiveBase::is_named_object_missing(npc, &self.target_name(), &mut target);
        self.operation.target.set(target);
        if missing {
            npc.next_directive();
            return true;
        }

        let operation: Rc<dyn ShipAiOperation> = self.operation.clone();
        NpcDirectiveBase::set_default_priority(&operation, npc);
        npc.submit_directive(&operation)
    }
    fn read(&self, ini: &mut IniReader) {
        self.set_target_name(ini.get_string(0));
        self.operation.distance.set(ini.get_int(1) as f32);
    }
    fn get_directive_type(&self) -> NpcDirectiveType {
        NpcDirectiveType::Trail
    }
}
