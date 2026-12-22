use crate::bases::CharacterBinding;
use crate::bases::CharacterObject;
use liberty_platform::eq_ignore_case;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CharacterBindings {
    pub this: Weak<Self>,
    pub bindings: RefCell<Vec<Rc<CharacterBinding>>>,
}

impl CharacterBindings {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            bindings: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn add(&self, character: Option<Rc<CharacterObject>>, name: Option<&str>) {
        self.bindings
            .borrow_mut()
            .push(CharacterBinding::new_binding(
                character,
                name.unwrap_or("").to_string(),
            ));
    }
    pub fn first(&self) -> Option<Rc<CharacterObject>> {
        self.bindings
            .borrow()
            .first()
            .and_then(|binding| binding.character.clone())
    }
    pub fn find(&self, name: Option<&str>) -> Option<Rc<CharacterObject>> {
        self.bindings
            .borrow()
            .iter()
            .find(|binding| name.is_some_and(|name| eq_ignore_case(&binding.name, name)))
            .and_then(|binding| binding.character.clone())
    }
}
