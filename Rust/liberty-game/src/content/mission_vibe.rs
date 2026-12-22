use crate::content::NameLimits;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct MissionVibe {
    pub this: Weak<Self>,
    pub from_nickname: RefCell<String>,
    pub to_nickname: RefCell<String>,
    pub from_reputation: Cell<i32>,
    pub to_reputation: Cell<i32>,
    pub attitude: Cell<f32>,
}

impl MissionVibe {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            from_nickname: RefCell::new(String::new()),
            to_nickname: RefCell::new(String::new()),
            from_reputation: Cell::new(-1),
            to_reputation: Cell::new(-1),
            attitude: Cell::new(0.0),
        })
    }
    pub fn new_from_nickname_to_nickname_attitude(
        from_nickname: String,
        to_nickname: String,
        attitude: f32,
    ) -> Rc<Self> {
        let vibe = Self::new();
        vibe.set_from_nickname(from_nickname);
        vibe.set_to_nickname(to_nickname);
        vibe.attitude.set(attitude);
        vibe
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn from_nickname(&self) -> String {
        self.from_nickname.borrow().clone()
    }
    pub fn set_from_nickname(&self, value: String) {
        *self.from_nickname.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
    pub fn to_nickname(&self) -> String {
        self.to_nickname.borrow().clone()
    }
    pub fn set_to_nickname(&self, value: String) {
        *self.to_nickname.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}
