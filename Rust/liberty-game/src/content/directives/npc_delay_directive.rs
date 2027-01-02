use crate::content::NpcDirectives;
use crate::content::NpcDirectivesBase;
use crate::content::directives::NpcDirective;
use crate::content::directives::NpcDirectiveBase;
use crate::content::directives::NpcDirectiveType;
use crate::server::ShipAiDelayDirective;
use crate::server::ShipAiOperation;
use liberty_files::ini::IniReader;
use std::any::Any;
use std::rc::Rc;
use std::rc::Weak;

pub struct NpcDelayDirective {
    pub this: Weak<Self>,
    pub base: NpcDirectiveBase,
    pub operation: Rc<ShipAiDelayDirective>,
}

impl NpcDelayDirective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NpcDirectiveBase::new(),
            operation: ShipAiDelayDirective::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_delay(&self, delay: f32) {
        self.operation.time.set(delay);
    }
    pub fn resume_squad_wait(npc: &Rc<dyn NpcDirectives>) {
        let waiting = npc
            .get_current()
            .and_then(|current| (current as Rc<dyn Any>).downcast::<Self>().ok())
            .is_some_and(|delay| delay.operation.squad_wait.borrow().is_some());
        if waiting && NpcDirectivesBase::is_follower(npc) {
            npc.restart_directives();
        }
    }
}

impl NpcDirective for NpcDelayDirective {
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
        self.operation.time.set(ini.get_float(0));
    }
    fn get_directive_type(&self) -> NpcDirectiveType {
        NpcDirectiveType::Delay
    }
}
