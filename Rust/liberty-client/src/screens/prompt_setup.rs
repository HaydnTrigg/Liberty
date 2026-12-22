use crate::interface::IWindowSetup;
use crate::screens::PromptKind;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct PromptSetup {
    pub this: Weak<Self>,
    pub kind: PromptKind,
}

impl PromptSetup {
    pub fn new(kind: PromptKind) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            kind,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn kind(&self) -> PromptKind {
        self.kind
    }
}

impl IWindowSetup for PromptSetup {}
