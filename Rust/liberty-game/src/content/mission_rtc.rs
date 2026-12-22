use crate::content::NameLimits;
use crate::content::SceneInfo;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct MissionRtc {
    pub this: Weak<Self>,
    pub file: RefCell<String>,
    pub scene: Cell<i32>,
    pub info: RefCell<Option<Rc<SceneInfo>>>,
    pub played: Cell<bool>,
    pub repeatable: Cell<bool>,
}

impl MissionRtc {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            file: RefCell::new(String::new()),
            scene: Cell::new(-1),
            info: RefCell::new(None),
            played: Cell::new(false),
            repeatable: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn file(&self) -> String {
        self.file.borrow().clone()
    }
    pub fn set_file(&self, value: String) {
        *self.file.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::FILE_NAME).unwrap_or_default();
    }
}
