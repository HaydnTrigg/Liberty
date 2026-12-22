use crate::common::GameObject;
use crate::common::LinkedSpaceObject;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct CommonObjectLink {
    pub this: Weak<Self>,
    common_object: RefCell<Option<Rc<dyn GameObject>>>,
    owner: RefCell<Option<Weak<dyn LinkedSpaceObject>>>,
}

impl CommonObjectLink {
    pub fn new(owner: &Rc<dyn LinkedSpaceObject>) -> Rc<Self> {
        let link = Self::new_unowned();
        link.set_owner(Rc::downgrade(owner));
        link
    }
    pub fn new_unowned() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            common_object: RefCell::new(None),
            owner: RefCell::new(None),
        })
    }
    pub fn set_owner(&self, owner: Weak<dyn LinkedSpaceObject>) {
        *self.owner.borrow_mut() = Some(owner);
    }
    fn owner(&self) -> (Weak<dyn LinkedSpaceObject>, Rc<dyn LinkedSpaceObject>) {
        let owner = self
            .owner
            .borrow()
            .clone()
            .expect("The object link has no owner.");
        let strong = owner
            .upgrade()
            .expect("The owner of the object link is gone.");
        (owner, strong)
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn common_object(&self) -> Option<Rc<dyn GameObject>> {
        self.common_object.borrow().clone()
    }
    pub fn set_common_object(&self, value: Option<Rc<dyn GameObject>>) {
        self.unwrap();
        *self.common_object.borrow_mut() = value.clone();
        if let Some(value) = value {
            let (owner, strong) = self.owner();
            *strong.wrapper_of(&value).borrow_mut() = Some(owner);
        }
    }
    fn unwrap(&self) {
        let common_object = self.common_object.borrow().clone();
        if let Some(common_object) = common_object {
            let (owner, strong) = self.owner();
            let wrapper = strong.wrapper_of(&common_object);
            let same = wrapper
                .borrow()
                .as_ref()
                .is_some_and(|wrapper| Weak::ptr_eq(wrapper, &owner));
            if same {
                *wrapper.borrow_mut() = None;
            }
        }
    }
    pub fn destruct(&self) {
        self.unwrap();
    }
    pub fn delete(&self) {
        self.destruct();
    }
}
