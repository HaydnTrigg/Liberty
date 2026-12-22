use crate::common::ai::PilotState;
use crate::common::ai::TargetManager;
use std::any::Any;
use std::rc::Rc;

#[derive(Default)]
pub struct SystemManagerBase;

impl SystemManagerBase {
    pub fn new() -> Self {
        Self
    }
}

pub trait SystemManager: Any {
    fn system_manager_base(&self) -> &SystemManagerBase;
    fn system_manager_rc(&self) -> Rc<dyn SystemManager>;
    fn set_maneuvers_enabled(&self, enabled: bool) {
        let any: Rc<dyn Any> = self.system_manager_rc();
        let pilot = any
            .downcast::<PilotState>()
            .unwrap_or_else(|_| panic!("Specified cast is not valid."));
        pilot.weapons.enabled.set(enabled);
    }
    fn get_target_manager(&self) -> Rc<TargetManager> {
        let any: Rc<dyn Any> = self.system_manager_rc();
        let pilot = any
            .downcast::<PilotState>()
            .unwrap_or_else(|_| panic!("Specified cast is not valid."));
        pilot.targets.clone()
    }
}
