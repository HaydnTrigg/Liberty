use crate::common::ai::FaceType;
use crate::content::NameLimits;
use crate::content::NpcDirectives;
use crate::content::directives::NpcDirective;
use crate::content::directives::NpcDirectiveBase;
use crate::content::directives::NpcDirectiveType;
use crate::server::ShipAiFaceDirective;
use crate::server::ShipAiOperation;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct NpcFaceDirective {
    pub this: Weak<Self>,
    pub base: NpcDirectiveBase,
    pub operation: Rc<ShipAiFaceDirective>,
    pub target_name: RefCell<String>,
}

impl NpcFaceDirective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NpcDirectiveBase::new(),
            operation: ShipAiFaceDirective::new(),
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
}

impl NpcDirective for NpcFaceDirective {
    fn npc_directive_base(&self) -> &NpcDirectiveBase {
        &self.base
    }
    fn npc_directive_rc(&self) -> Rc<dyn NpcDirective> {
        self.rc()
    }
    fn execute(&self, npc: &Rc<dyn NpcDirectives>) -> bool {
        if self.operation.face_type.get() == FaceType::Object {
            let mut target = self.operation.target.get();
            let missing =
                NpcDirectiveBase::is_named_object_missing(npc, &self.target_name(), &mut target);
            self.operation.target.set(target);
            if missing {
                npc.next_directive();
                return true;
            }
        }

        let operation: Rc<dyn ShipAiOperation> = self.operation.clone();
        NpcDirectiveBase::set_default_priority(&operation, npc);
        npc.submit_directive(&operation)
    }
    fn read(&self, ini: &mut IniReader) {
        if eq_ignore_case(&ini.get_string(0), "OBJECT") {
            self.operation.face_type.set(FaceType::Object);
        } else if eq_ignore_case(&ini.get_string(0), "POINT") {
            self.operation.face_type.set(FaceType::Position);
        }

        if self.operation.face_type.get() == FaceType::Object {
            self.set_target_name(ini.get_string(1));
            if !ini.is_empty(2) {
                self.operation.engine_kill.set(ini.get_bool(2));
            }
        } else if self.operation.face_type.get() == FaceType::Position {
            let z = ini.get_float(3);
            let y = ini.get_float(2);
            let x = ini.get_float(1);
            self.operation.position.set(Vector::new(x, y, z));
            if !ini.is_empty(4) {
                self.operation.engine_kill.set(ini.get_bool(4));
            }
        }
    }
    fn get_directive_type(&self) -> NpcDirectiveType {
        NpcDirectiveType::Face
    }
}
