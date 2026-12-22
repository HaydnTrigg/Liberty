use crate::common::SystemId;
use crate::content::NameLimits;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct NpcSystemEntry {
    pub this: Weak<Self>,
    pub name: RefCell<String>,
    pub system: Cell<SystemId>,
}

impl NpcSystemEntry {
    pub fn new(name: String) -> Rc<Self> {
        let entry = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            name: RefCell::new(String::new()),
            system: Cell::new(SystemId::default()),
        });
        entry.set_name(name);
        entry.system.set(SystemId::none());
        entry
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
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
    pub fn duplicate(&self) -> Rc<NpcSystemEntry> {
        let copy = NpcSystemEntry::new(self.name());
        copy.system.set(self.system.get());
        copy
    }
}
