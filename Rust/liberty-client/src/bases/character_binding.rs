use crate::bases::CharacterObject;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CharacterBinding {
    pub this: Weak<Self>,
    pub character: Option<Rc<CharacterObject>>,
    pub name: String,
}

impl CharacterBinding {
    pub fn new() -> Rc<Self> {
        Self::new_binding(None, String::new())
    }
    pub fn new_binding(character: Option<Rc<CharacterObject>>, name: String) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            character,
            name,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
