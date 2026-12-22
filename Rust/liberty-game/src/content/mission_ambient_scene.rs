use crate::common::BaseId;
use crate::common::RoomId;
use crate::content::NameLimits;
use crate::server::bases::Gameflow;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct MissionAmbientScene {
    pub this: Weak<Self>,
    pub script: RefCell<String>,
    pub ambient_script: Cell<u32>,
    pub room: Cell<RoomId>,
    pub base_2: Cell<BaseId>,
}

impl MissionAmbientScene {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            script: RefCell::new(String::new()),
            ambient_script: Cell::new(-1i32 as u32),
            room: Cell::new(RoomId::none()),
            base_2: Cell::new(BaseId::none()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn end_ambient_script(&self) {
        if self.ambient_script.get() != -1i32 as u32 {
            let mut ambient_script = self.ambient_script.get();
            Gameflow::ambient_script_destroy(&mut ambient_script);
            self.ambient_script.set(ambient_script);
            self.ambient_script.set(-1i32 as u32);
        }
    }
    pub fn script(&self) -> String {
        self.script.borrow().clone()
    }
    pub fn set_script(&self, value: String) {
        *self.script.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::FILE_NAME).unwrap_or_default();
    }
    pub fn duplicate(&self) -> Rc<MissionAmbientScene> {
        let copy = MissionAmbientScene::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<MissionAmbientScene>) {
        self.set_script(other.script());
        self.ambient_script.set(other.ambient_script.get());
        self.room.set(other.room.get());
        self.base_2.set(other.base_2.get());
    }
}
