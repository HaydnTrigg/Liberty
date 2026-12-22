use crate::content::NpcDirectives;
use crate::content::directives::NpcDirective;
use crate::content::directives::NpcDirectiveBase;
use crate::content::directives::NpcDirectiveType;
use crate::server::ShipAiIdleDirective;
use crate::server::ShipAiOperation;
use std::rc::Rc;
use std::rc::Weak;

pub struct NpcIdleDirective {
    pub this: Weak<Self>,
    pub base: NpcDirectiveBase,
    pub operation: Rc<ShipAiIdleDirective>,
}

impl NpcIdleDirective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NpcDirectiveBase::new(),
            operation: ShipAiIdleDirective::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl NpcDirective for NpcIdleDirective {
    fn npc_directive_base(&self) -> &NpcDirectiveBase {
        &self.base
    }
    fn npc_directive_rc(&self) -> Rc<dyn NpcDirective> {
        self.rc()
    }
    fn execute(&self, npc: &Rc<dyn NpcDirectives>) -> bool {
        let operation: Rc<dyn ShipAiOperation> = self.operation.clone();
        NpcDirectiveBase::set_default_priority(&operation, npc);
        npc.submit_directive(&operation)
    }
    fn get_directive_type(&self) -> NpcDirectiveType {
        NpcDirectiveType::Idle
    }
}
