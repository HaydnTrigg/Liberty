use crate::content::NameLimits;
use crate::content::SceneStringId;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SceneString {
    pub this: Weak<Self>,
    pub id: Cell<SceneStringId>,
    pub text: RefCell<String>,
}

impl SceneString {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            id: Cell::new(Default::default()),
            text: RefCell::new("".to_string()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn text(&self) -> String {
        self.text.borrow().clone()
    }
    pub fn set_text(&self, value: String) {
        *self.text.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::LONG_NAME).unwrap_or_default();
    }
}
