use liberty_game::common::IdString;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct JumpGateGlowDescriptor {
    pub this: Weak<Self>,
    pub effect: Cell<IdString>,
    pub hardpoint: RefCell<String>,
    pub create_time: Cell<f32>,
}

impl JumpGateGlowDescriptor {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            effect: Cell::new(Default::default()),
            hardpoint: RefCell::new("".to_string()),
            create_time: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
