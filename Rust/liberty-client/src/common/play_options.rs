use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct PlayOptions {
    pub this: Weak<Self>,
    pub offset_milliseconds: Cell<i32>,
    pub r#loop: Cell<bool>,
    pub is3d: Cell<bool>,
    pub streamed: Cell<bool>,
    pub inside: bool,
    pub position: Cell<Vector>,
    pub volume_decibels: Cell<f32>,
}

impl PlayOptions {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            offset_milliseconds: Cell::new(Default::default()),
            r#loop: Cell::new(Default::default()),
            is3d: Cell::new(Default::default()),
            streamed: Cell::new(Default::default()),
            inside: Default::default(),
            position: Cell::new(Default::default()),
            volume_decibels: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
