use crate::content::RandomEncounterParameters;
use crate::server::ControllerMessage;
use liberty_files::ini::IniReader;
use std::any::Any;
use std::rc::Rc;

#[derive(Default)]
pub struct RandomEncounterParameterizerBase;

impl RandomEncounterParameterizerBase {
    pub fn new() -> Self {
        Self
    }
}

pub trait RandomEncounterParameterizer: Any {
    fn random_encounter_parameterizer_base(&self) -> &RandomEncounterParameterizerBase;
    fn random_encounter_parameterizer_rc(&self) -> Rc<dyn RandomEncounterParameterizer>;
    fn handle_event(
        &self,
        parameters: &Rc<dyn RandomEncounterParameters>,
        message: &Rc<dyn ControllerMessage>,
    ) -> bool;
    fn read(&self, parameters: &Rc<dyn RandomEncounterParameters>, ini: &mut IniReader);
    fn reset(&self, parameters: &Rc<dyn RandomEncounterParameters>);
}
