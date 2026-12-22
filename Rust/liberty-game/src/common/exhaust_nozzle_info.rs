use crate::common::SubObjectIds;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ExhaustNozzleInfo {
    pub this: Weak<Self>,
    pub sub_object_id: Cell<u16>,
    pub hardpoint: RefCell<Option<Rc<EngineInstance>>>,
    pub orientation: Cell<Matrix3>,
    pub position: Cell<Vector>,
}

impl ExhaustNozzleInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            sub_object_id: Cell::new(Default::default()),
            hardpoint: RefCell::new(Default::default()),
            orientation: Cell::new(Default::default()),
            position: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_object_space_frame(&self, offset: &mut Transform) -> bool {
        if self.sub_object_id.get() == SubObjectIds::NONE {
            return false;
        }
        offset.orientation = self.orientation.get();
        offset.translation = self.position.get();
        true
    }
}
