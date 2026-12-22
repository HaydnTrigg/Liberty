use crate::content::directives::NpcDirective;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct DirectiveList {
    pub this: Weak<Self>,
    pub base: RefCell<Vec<Rc<dyn NpcDirective>>>,
}

impl DirectiveList {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: Default::default(),
        })
    }
    pub fn new_directives(directives: &[Rc<dyn NpcDirective>]) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RefCell::new(directives.to_vec()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<DirectiveList> {
        Self::new_directives(&self.base.borrow())
    }
    pub fn copy_from(&self, other: &Rc<DirectiveList>) {
        self.base.borrow_mut().clear();
        if !std::ptr::eq(self, Rc::as_ptr(other)) {
            let directives = other.base.borrow().clone();
            self.base.borrow_mut().extend(directives);
        }
    }
}
