use crate::common::ObjectId;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct PatrolPathObject {
    pub this: Weak<Self>,
    pub object: ObjectId,
    pub points: RefCell<Vec<i32>>,
}

impl PatrolPathObject {
    pub const PATH_OBJECT_RANGE_SQUARED: f32 = 25000000.0;
    pub fn new(object: ObjectId) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            object,
            points: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn equals(&self, other: Option<&Rc<PatrolPathObject>>) -> bool {
        other.is_some_and(|other| self.object == other.object)
    }
}

impl PartialEq for PatrolPathObject {
    fn eq(&self, other: &Self) -> bool {
        self.object == other.object
    }
}
