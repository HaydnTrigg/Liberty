use crate::common::ObjectId;
use crate::content::NameLimits;
use crate::content::NpcDirectives;
use crate::content::directives::NpcDirective;
use crate::content::directives::NpcDirectiveBase;
use crate::content::directives::NpcDirectiveType;
use crate::server::ShipAiDockDirective;
use crate::server::ShipAiOperation;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct NpcDockDirective {
    pub this: Weak<Self>,
    pub base: NpcDirectiveBase,
    pub operation: Rc<ShipAiDockDirective>,
    pub pace_name: RefCell<String>,
}

impl NpcDockDirective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NpcDirectiveBase::new(),
            operation: ShipAiDockDirective::new(),
            pace_name: RefCell::new(String::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn pace_name(&self) -> String {
        self.pace_name.borrow().clone()
    }
    pub fn set_pace_name(&self, value: String) {
        *self.pace_name.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
    pub fn set_target(&self, target: ObjectId, direction_ring: ObjectId) {
        self.operation.target.set(target);
        self.operation.direction_ring.set(direction_ring);
    }
}

impl NpcDirective for NpcDockDirective {
    fn npc_directive_base(&self) -> &NpcDirectiveBase {
        &self.base
    }
    fn npc_directive_rc(&self) -> Rc<dyn NpcDirective> {
        self.rc()
    }
    fn execute(&self, npc: &Rc<dyn NpcDirectives>) -> bool {
        let mut pace_object = self.operation.pace_object.get();
        let missing =
            NpcDirectiveBase::is_named_object_missing(npc, &self.pace_name(), &mut pace_object);
        self.operation.pace_object.set(pace_object);
        if missing {
            npc.next_directive();
            return true;
        }

        let operation: Rc<dyn ShipAiOperation> = self.operation.clone();
        NpcDirectiveBase::set_default_priority(&operation, npc);
        npc.submit_directive(&operation)
    }
    fn read(&self, ini: &mut IniReader) {
        self.operation
            .target
            .set(ObjectId::from_nickname(Some(&ini.get_string(0))));

        if ini.is_empty(1) {
            self.operation.direction_ring.set(ObjectId::none());
            return;
        }

        if eq_ignore_case(&ini.get_string(1), "NONE") {
            self.operation.direction_ring.set(ObjectId::none());
        } else {
            self.operation
                .direction_ring
                .set(ObjectId::from_nickname(Some(&ini.get_string(1))));
        }

        if !ini.is_empty(2) {
            self.set_pace_name(ini.get_string(2));
            self.operation.pace_near_distance.set(ini.get_int(3) as f32);
            self.operation.pace_far_distance.set(ini.get_int(4) as f32);
        }
    }
    fn get_directive_type(&self) -> NpcDirectiveType {
        NpcDirectiveType::Dock
    }
}
