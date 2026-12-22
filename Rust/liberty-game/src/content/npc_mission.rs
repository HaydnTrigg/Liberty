use crate::content::NameLimits;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct NpcMission {
    pub this: Weak<Self>,
    pub min_difficulty: Cell<f32>,
    pub max_difficulty: Cell<f32>,
    pub r#type: RefCell<String>,
}

impl NpcMission {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            min_difficulty: Cell::new(Default::default()),
            max_difficulty: Cell::new(Default::default()),
            r#type: RefCell::new("".to_string()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_type(&self, name: Option<&str>) {
        *self.r#type.borrow_mut() =
            NameLimits::cut(Some(name.unwrap_or("")), NameLimits::MISSION_TYPE).unwrap_or_default();
    }
    pub fn duplicate(&self) -> Rc<NpcMission> {
        let copy = NpcMission::new();
        copy.min_difficulty.set(self.min_difficulty.get());
        copy.max_difficulty.set(self.max_difficulty.get());
        *copy.r#type.borrow_mut() = self.r#type.borrow().clone();
        copy
    }
}
