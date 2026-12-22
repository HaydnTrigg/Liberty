use crate::common::ObjectAction;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ActionDatabase {
    pub this: Weak<Self>,
    actions: RefCell<Vec<Rc<dyn ObjectAction>>>,
}

impl ActionDatabase {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            actions: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        self.free();
    }
    pub fn delete(&self) {
        self.destruct()
    }
    pub fn add(&self, action: Option<&Rc<dyn ObjectAction>>) {
        if let Some(action) = action {
            self.actions.borrow_mut().push(action.clone());
        }
    }
    pub fn update(&self, delta: f32) {
        let mut index = 0;
        while index < self.actions.borrow().len() {
            let action = self.actions.borrow()[index].clone();
            if !action.update(delta) {
                self.remove(Some(&action));
            }
            let actions = self.actions.borrow();
            if index < actions.len() && Rc::ptr_eq(&actions[index], &action) {
                index += 1;
            }
        }
    }
    pub fn remove(&self, action: Option<&Rc<dyn ObjectAction>>) {
        if let Some(action) = action {
            {
                let mut actions = self.actions.borrow_mut();
                if let Some(index) = actions.iter().position(|listed| Rc::ptr_eq(listed, action)) {
                    actions.remove(index);
                }
            }
            action.delete();
        }
    }
    pub fn find(&self, id: Option<&str>) -> Option<Rc<dyn ObjectAction>> {
        self.actions
            .borrow()
            .iter()
            .find(|action| action.get_id().as_deref() == id)
            .cloned()
    }
    pub fn get_action_count(&self) -> i32 {
        self.actions.borrow().len() as i32
    }
    pub fn free(&self) {
        let mut index = 0;
        while index < self.actions.borrow().len() {
            let action = self.actions.borrow()[index].clone();
            action.delete();
            index += 1;
        }
        self.actions.borrow_mut().clear();
    }
}
