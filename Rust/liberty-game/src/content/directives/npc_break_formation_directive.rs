use crate::content::NpcDirectives;
use crate::content::directives::NpcDirective;
use crate::content::directives::NpcDirectiveBase;
use crate::content::directives::NpcDirectiveType;
use crate::content::space::NpcGroups;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct NpcBreakFormationDirective {
    pub this: Weak<Self>,
    pub base: NpcDirectiveBase,
}

impl NpcBreakFormationDirective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NpcDirectiveBase::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl NpcDirective for NpcBreakFormationDirective {
    fn npc_directive_base(&self) -> &NpcDirectiveBase {
        &self.base
    }
    fn npc_directive_rc(&self) -> Rc<dyn NpcDirective> {
        self.rc()
    }
    fn execute(&self, npc: &Rc<dyn NpcDirectives>) -> bool {
        NpcGroups::break_formation(npc);
        npc.next_directive();
        true
    }
    fn get_directive_type(&self) -> NpcDirectiveType {
        NpcDirectiveType::BreakFormation
    }
}
