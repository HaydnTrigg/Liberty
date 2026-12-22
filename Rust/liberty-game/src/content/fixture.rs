use crate::content::NameLimits;
use crate::content::bases::NpcRecord;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct Fixture {
    pub this: Weak<Self>,
    pub npc: RefCell<Option<Rc<NpcRecord>>>,
    pub placement: Cell<i32>,
    pub name: RefCell<String>,
    pub r#type: RefCell<String>,
}

impl Fixture {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            npc: RefCell::new(Default::default()),
            placement: Cell::new(Default::default()),
            name: RefCell::new("".to_string()),
            r#type: RefCell::new("".to_string()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn name(&self) -> String {
        self.name.borrow().clone()
    }
    pub fn set_name(&self, value: String) {
        *self.name.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::LONG_NAME).unwrap_or_default();
    }
    pub fn r#type(&self) -> String {
        self.r#type.borrow().clone()
    }
    pub fn set_type(&self, value: String) {
        *self.r#type.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::SHORT_NAME).unwrap_or_default();
    }
}
