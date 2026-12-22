use crate::common::ObjectId;
use crate::content::NpcDirectives;
use crate::content::directives::NpcDirective;
use crate::content::directives::NpcDirectiveBase;
use crate::content::directives::NpcDirectiveType;
use crate::server::ShipAiOperation;
use crate::server::ShipAiTractorBeamDirective;
use std::rc::Rc;
use std::rc::Weak;

pub struct NpcTractorBeamDirective {
    pub this: Weak<Self>,
    pub base: NpcDirectiveBase,
    pub operation: Rc<ShipAiTractorBeamDirective>,
}

impl NpcTractorBeamDirective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NpcDirectiveBase::new(),
            operation: ShipAiTractorBeamDirective::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_target(&self, target: ObjectId) {
        self.operation.target.set(target);
    }
}

impl NpcDirective for NpcTractorBeamDirective {
    fn npc_directive_base(&self) -> &NpcDirectiveBase {
        &self.base
    }
    fn npc_directive_rc(&self) -> Rc<dyn NpcDirective> {
        self.rc()
    }
    fn execute(&self, npc: &Rc<dyn NpcDirectives>) -> bool {
        let operation: Rc<dyn ShipAiOperation> = self.operation.clone();
        npc.submit_directive(&operation)
    }
    fn get_directive_type(&self) -> NpcDirectiveType {
        NpcDirectiveType::TractorBeam
    }
}
