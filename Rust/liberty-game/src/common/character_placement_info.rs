use crate::common::Csys;
use crate::common::Occupancy;
use crate::common::Posture;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct CharacterPlacementInfo {
    pub this: Weak<Self>,
    pub name: RefCell<Option<String>>,
    pub csys: Rc<Csys>,
    pub occupancy: Cell<Occupancy>,
    pub posture: Cell<Posture>,
    pub start_script: RefCell<Option<String>>,
}

impl CharacterPlacementInfo {
    pub fn new() -> Rc<Self> {
        let info = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            name: RefCell::new(None),
            csys: Csys::new(),
            occupancy: Cell::new(Occupancy::default()),
            posture: Cell::new(Posture::default()),
            start_script: RefCell::new(None),
        });
        info.clear();
        info
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn required_name(&self) -> String {
        self.name
            .borrow()
            .clone()
            .expect("The placement has no name.")
    }
    pub fn destruct(&self) {
        self.destroy();
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn clear(&self) {
        *self.name.borrow_mut() = None;
        *self.start_script.borrow_mut() = None;
        self.csys.set_identity();
        self.occupancy.set(Occupancy::None);
        self.posture.set(Posture::None);
    }
    pub fn destroy(&self) {
        *self.name.borrow_mut() = None;
        *self.start_script.borrow_mut() = None;
        self.clear();
    }
    pub fn is_named(&self, placement_name: Option<&str>) -> bool {
        match (self.name.borrow().as_deref(), placement_name) {
            (Some(name), Some(placement_name)) => eq_ignore_case(name, placement_name),
            _ => false,
        }
    }
}
