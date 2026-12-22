use crate::content::random_missions::EmpathyRate;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct FactionEmpathy {
    pub this: Weak<Self>,
    pub rates: RefCell<Vec<Rc<EmpathyRate>>>,
    pub events: RefCell<Vec<f32>>,
}

impl FactionEmpathy {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            rates: RefCell::new(Vec::new()),
            events: RefCell::new(vec![0.0; 4]),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
