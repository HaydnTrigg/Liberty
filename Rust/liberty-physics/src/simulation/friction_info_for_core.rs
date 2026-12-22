use std::cell::RefCell;
use std::rc::{Rc, Weak};

use crate::simulation::*;
use crate::utility::*;

pub struct FrictionInfoForCore {
    this: Weak<FrictionInfoForCore>,
    pub friction_springs: RefCell<Vec<Rc<ContactPoint>>>,
    pub owner_system: Link<FrictionSystem>,
}

impl FrictionInfoForCore {
    pub fn new(owner_system: &Rc<FrictionSystem>) -> Rc<FrictionInfoForCore> {
        Rc::new_cyclic(|this| FrictionInfoForCore {
            this: this.clone(),
            friction_springs: RefCell::new(Vec::new()),
            owner_system: Link::new(owner_system.clone()),
        })
    }

    pub fn rc(&self) -> Rc<FrictionInfoForCore> {
        self.this.upgrade().unwrap()
    }

    pub fn add_contact_point(&self, contact_point: &Rc<ContactPoint>) {
        self.friction_springs
            .borrow_mut()
            .push(contact_point.clone());
    }

    pub fn remove_contact_point(&self, contact_point: &Rc<ContactPoint>) {
        self.friction_springs
            .borrow_mut()
            .remove_last(contact_point);
    }

    pub fn contact_point_count(&self) -> i32 {
        self.friction_springs.borrow().len() as i32
    }
}
