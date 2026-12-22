use crate::content::NameLimits;
use crate::content::NpcCharacter;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SceneActor {
    pub this: Weak<Self>,
    pub fixture: RefCell<String>,
    pub npc: RefCell<Option<Rc<dyn NpcCharacter>>>,
    pub placement: Cell<i32>,
    pub posture: RefCell<String>,
}

impl SceneActor {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            fixture: RefCell::new(String::new()),
            npc: RefCell::new(None),
            placement: Cell::new(-1),
            posture: RefCell::new(String::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn fixture(&self) -> String {
        self.fixture.borrow().clone()
    }
    pub fn set_fixture(&self, value: String) {
        *self.fixture.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::SHORT_NAME).unwrap_or_default();
    }
}
