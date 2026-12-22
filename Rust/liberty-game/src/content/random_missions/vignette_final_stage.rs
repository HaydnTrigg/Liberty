use crate::content::random_missions::VignetteNode;
use crate::content::random_missions::VignetteStage;
use crate::content::random_missions::VignetteStageBase;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct VignetteFinalStage {
    pub this: Weak<Self>,
    pub base: VignetteStageBase,
}

impl VignetteFinalStage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: VignetteStageBase::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl VignetteStage for VignetteFinalStage {
    fn vignette_stage_base(&self) -> &VignetteStageBase {
        &self.base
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
}
