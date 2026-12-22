use crate::content::directives::NpcDirectiveType;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct DirectiveKey {
    pub this: Weak<Self>,
    pub key: Option<String>,
    pub r#type: NpcDirectiveType,
}

impl DirectiveKey {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            key: Default::default(),
            r#type: Default::default(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn key(&self) -> Option<String> {
        self.key.clone()
    }
    pub fn r#type(&self) -> NpcDirectiveType {
        self.r#type
    }
}
