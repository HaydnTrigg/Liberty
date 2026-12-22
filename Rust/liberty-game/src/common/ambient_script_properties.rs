use crate::common::AmbientScriptDescription;
use crate::common::AmbientScriptType;
use crate::common::RoomId;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct AmbientScriptProperties {
    pub this: Weak<Self>,
    pub id: Cell<u32>,
    pub room: Cell<RoomId>,
    pub r#type: Cell<AmbientScriptType>,
    pub r#loop: Cell<bool>,
    pub name: RefCell<String>,
}

impl AmbientScriptProperties {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            id: Cell::new(4294967295),
            room: Cell::new(Default::default()),
            r#type: Cell::new(AmbientScriptType::None),
            r#loop: Cell::new(true),
            name: RefCell::new("".to_string()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_key(&self) -> u32 {
        self.id.get()
    }
    pub fn duplicate(&self) -> Rc<AmbientScriptProperties> {
        let copy = AmbientScriptProperties::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<AmbientScriptProperties>) {
        self.id.set(other.id.get());
        self.room.set(other.room.get());
        self.r#type.set(other.r#type.get());
        self.r#loop.set(other.r#loop.get());
        let name = other.name.borrow().clone();
        *self.name.borrow_mut() = name;
    }
    pub fn initialize(&self, description: &Rc<AmbientScriptDescription>) {
        self.id.set(0);
        self.room.set(description.room.get());
        self.r#type.set(description.r#type);
        self.r#loop.set(false);
        *self.name.borrow_mut() = description.name.borrow().clone().unwrap_or_default();
    }
}
