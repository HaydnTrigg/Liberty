use crate::common::Csys;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ShipPlacementInfo {
    pub this: Weak<Self>,
    pub setpoint_name: RefCell<Option<String>>,
    pub csys: Rc<Csys>,
    pub player: Cell<bool>,
    pub for_sale: Cell<bool>,
    pub landing_script: RefCell<Option<String>>,
    pub launching_script: RefCell<Option<String>>,
}

impl ShipPlacementInfo {
    pub fn new() -> Rc<Self> {
        let info = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            setpoint_name: RefCell::new(None),
            csys: Csys::new(),
            player: Cell::new(false),
            for_sale: Cell::new(false),
            landing_script: RefCell::new(None),
            launching_script: RefCell::new(None),
        });
        info.clear();
        info
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        self.destroy();
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn clear(&self) {
        *self.setpoint_name.borrow_mut() = None;
        self.player.set(false);
        self.for_sale.set(false);
        *self.landing_script.borrow_mut() = None;
        *self.launching_script.borrow_mut() = None;
        self.csys.set_identity();
    }
    pub fn destroy(&self) {
        *self.setpoint_name.borrow_mut() = None;
        *self.landing_script.borrow_mut() = None;
        *self.launching_script.borrow_mut() = None;
        self.clear();
    }
}
