use crate::interface::IButtonScalerScale;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ButtonScalerState {
    pub this: Weak<Self>,
    pub scales: RefCell<Vec<Rc<IButtonScalerScale>>>,
    pub elapsed: Cell<f32>,
    pub scaling: Cell<bool>,
    pub duration: Cell<f32>,
}

impl ButtonScalerState {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
