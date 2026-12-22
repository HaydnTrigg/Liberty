use crate::common::ObjectHandle;
use crate::common::ObjectHandleBase;
use liberty_engine::mathematics::Vector;
use liberty_game::common::CacheString;
use liberty_platform::Log;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct StarSphereModel {
    pub this: Weak<Self>,
    pub base: ObjectHandleBase,
    pub file: RefCell<CacheString>,
}

impl StarSphereModel {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ObjectHandleBase::new(),
            file: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn load(&self) {
        if !self.is_valid() {
            let file = self.file.borrow().value();
            if self.load_model(Some(&file), None) {
                let instance = self.base.instance.borrow().clone();
                let center = instance.map_or(Vector::default(), |instance| {
                    instance.get_bounding_sphere(true).1
                });
                self.set_position(center);
                self.update_instance();
            }

            if !self.is_valid() {
                Log::error(&format!("couldnt create starsphere {file}"));
            }
        }
    }
}

impl ObjectHandle for StarSphereModel {
    fn object_handle_base(&self) -> &ObjectHandleBase {
        &self.base
    }
    fn object_handle_rc(&self) -> Rc<dyn ObjectHandle> {
        self.rc()
    }
}
