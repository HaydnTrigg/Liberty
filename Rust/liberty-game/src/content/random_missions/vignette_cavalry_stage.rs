use crate::content::CountedReference;
use crate::content::encounters::EncounterDescription;
use crate::content::random_missions::VignetteDestroySolarsStage;
use crate::content::random_missions::VignetteDestroySolarsStageBase;
use crate::content::random_missions::VignetteNode;
use crate::content::random_missions::VignetteParameters;
use crate::content::random_missions::VignetteStage;
use crate::content::random_missions::VignetteStageBase;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct VignetteCavalryStage {
    pub this: Weak<Self>,
    pub base: VignetteDestroySolarsStageBase,
}

impl VignetteCavalryStage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: VignetteDestroySolarsStageBase::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl VignetteStage for VignetteCavalryStage {
    fn vignette_stage_base(&self) -> &VignetteStageBase {
        &self.base.base
    }
    fn vignette_stage_rc(&self) -> Rc<dyn VignetteStage> {
        self.rc()
    }
    fn decided(&self) -> bool {
        false
    }
    fn select(&self, _node: &Rc<VignetteNode>, _takes_first_child: bool) -> bool {
        false
    }
    fn next(&self) -> Rc<dyn VignetteStage> {
        crate::content::random_missions::vignette_destroy_solars_stage_next(self)
    }
    fn create(
        &self,
        parameters: &Rc<VignetteParameters>,
        description: &Rc<CountedReference<dyn EncounterDescription>>,
    ) -> bool {
        crate::content::random_missions::vignette_destroy_solars_stage_create(
            self,
            parameters,
            description,
        )
    }
}

impl VignetteDestroySolarsStage for VignetteCavalryStage {
    fn vignette_destroy_solars_stage_base(&self) -> &VignetteDestroySolarsStageBase {
        &self.base
    }
    fn vignette_destroy_solars_stage_rc(&self) -> Rc<dyn VignetteDestroySolarsStage> {
        self.rc()
    }
}
