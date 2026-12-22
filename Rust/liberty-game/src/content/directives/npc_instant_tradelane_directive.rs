use crate::common::ObjectId;
use crate::content::NpcDirectives;
use crate::content::directives::NpcDirective;
use crate::content::directives::NpcDirectiveBase;
use crate::content::directives::NpcDirectiveType;
use crate::server::ShipAiInstantTradelaneDirective;
use crate::server::ShipAiOperation;
use liberty_files::ini::IniReader;
use std::rc::Rc;
use std::rc::Weak;

pub struct NpcInstantTradelaneDirective {
    pub this: Weak<Self>,
    pub base: NpcDirectiveBase,
    pub operation: Rc<ShipAiInstantTradelaneDirective>,
}

impl NpcInstantTradelaneDirective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NpcDirectiveBase::new(),
            operation: ShipAiInstantTradelaneDirective::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_target(&self, target: ObjectId, next_ring: ObjectId) {
        self.operation.target.set(target);
        self.operation.next_ring.set(next_ring);
    }
}

impl NpcDirective for NpcInstantTradelaneDirective {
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
    fn read(&self, ini: &mut IniReader) {
        self.operation
            .target
            .set(ObjectId::from_nickname(Some(&ini.get_string(0))));

        if !ini.is_empty(1) {
            self.operation
                .next_ring
                .set(ObjectId::from_nickname(Some(&ini.get_string(1))));
        } else {
            self.operation.next_ring.set(ObjectId::none());
        }
    }
    fn get_directive_type(&self) -> NpcDirectiveType {
        NpcDirectiveType::Dock
    }
}
