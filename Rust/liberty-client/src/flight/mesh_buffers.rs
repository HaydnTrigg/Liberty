use crate::flight::FieldVertex;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct MeshBuffers {
    pub this: Weak<Self>,
    pub vertices: RefCell<Vec<FieldVertex>>,
    pub vertex_count: Cell<u32>,
    pub indices: RefCell<Vec<u16>>,
    pub index_count: Cell<u32>,
}

impl MeshBuffers {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            vertices: RefCell::new(Default::default()),
            vertex_count: Cell::new(Default::default()),
            indices: RefCell::new(Default::default()),
            index_count: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {}
}
