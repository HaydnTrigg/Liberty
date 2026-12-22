use crate::content::NpcDirectives;
use crate::content::directives::NpcDirective;
use crate::content::directives::NpcDirectiveBase;
use crate::content::directives::NpcDirectiveType;
use crate::server::AiFlag;
use crate::server::ShipAi;
use crate::server::ShipAiOperation;
use crate::server::ShipAiSetFlagParameters;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::rc::Rc;
use std::rc::Weak;

pub struct NpcAvoidanceDirective {
    pub this: Weak<Self>,
    pub base: NpcDirectiveBase,
    pub parameters: Rc<ShipAiSetFlagParameters>,
}

impl NpcAvoidanceDirective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NpcDirectiveBase::new(),
            parameters: ShipAiSetFlagParameters::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set(&self, enabled: bool) {
        self.parameters.flag.set(AiFlag::PathFinder);
        self.parameters.value.set(enabled);
    }
}

impl NpcDirective for NpcAvoidanceDirective {
    fn npc_directive_base(&self) -> &NpcDirectiveBase {
        &self.base
    }
    fn npc_directive_rc(&self) -> Rc<dyn NpcDirective> {
        self.rc()
    }
    fn execute(&self, npc: &Rc<dyn NpcDirectives>) -> bool {
        let parameters: Rc<dyn ShipAiOperation> = self.parameters.clone();
        ShipAi::submit_state(npc.get_id(), &parameters);
        NpcDirectiveBase::submit_to_group(npc, &parameters);

        npc.next_directive();
        true
    }
    fn read(&self, ini: &mut IniReader) {
        self.parameters.flag.set(AiFlag::PathFinder);
        self.parameters
            .value
            .set(eq_ignore_case(&ini.get_string(0), "true"));
    }
    fn get_directive_type(&self) -> NpcDirectiveType {
        NpcDirectiveType::Avoidance
    }
}
