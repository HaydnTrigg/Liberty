use crate::content::CountedReference;
use crate::content::encounters::EncounterDescription;
use crate::content::random_missions::VignetteParameters;
use crate::content::random_missions::VignetteTreePath;
use std::any::Any;
use std::rc::Rc;

#[derive(Default)]
pub struct VignetteGeneratorBase;

impl VignetteGeneratorBase {
    pub fn new() -> Self {
        Self
    }
}

pub trait VignetteGenerator: Any {
    fn vignette_generator_base(&self) -> &VignetteGeneratorBase;
    fn vignette_generator_rc(&self) -> Rc<dyn VignetteGenerator>;
    fn create(
        &self,
        parameters: &Rc<VignetteParameters>,
        description: &Rc<CountedReference<dyn EncounterDescription>>,
        path: &Rc<VignetteTreePath>,
    ) -> bool;
}
