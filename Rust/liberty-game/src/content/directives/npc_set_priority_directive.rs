use crate::content::NpcDirectives;
use crate::content::directives::NpcDirective;
use crate::content::directives::NpcDirectiveBase;
use crate::content::directives::NpcDirectiveType;
use crate::server::ShipAiDirectivePriority;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct NpcSetPriorityDirective {
    pub this: Weak<Self>,
    pub base: NpcDirectiveBase,
    pub priority: Cell<ShipAiDirectivePriority>,
}

impl NpcSetPriorityDirective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NpcDirectiveBase::new(),
            priority: Cell::new(ShipAiDirectivePriority::HoldFire),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl NpcDirective for NpcSetPriorityDirective {
    fn npc_directive_base(&self) -> &NpcDirectiveBase {
        &self.base
    }
    fn npc_directive_rc(&self) -> Rc<dyn NpcDirective> {
        self.rc()
    }
    fn execute(&self, npc: &Rc<dyn NpcDirectives>) -> bool {
        npc.set_priority(self.priority.get());
        npc.next_directive();
        true
    }
    fn read(&self, ini: &mut IniReader) {
        if eq_ignore_case(&ini.get_string(0), "NORMAL") {
            self.priority.set(ShipAiDirectivePriority::MayFight);
        } else if eq_ignore_case(&ini.get_string(0), "ALWAYS_EXECUTE") {
            self.priority.set(ShipAiDirectivePriority::HoldFire);
        }
    }
    fn get_directive_type(&self) -> NpcDirectiveType {
        NpcDirectiveType::SetPriority
    }
}
