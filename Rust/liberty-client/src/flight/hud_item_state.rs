use crate::flight::IHudItem;
use liberty_game::common::BaseWatcher;
use liberty_game::common::SpaceObject;
use liberty_game::common::StringId;
use liberty_game::common::Watcher;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct HudItemState {
    pub this: Weak<Self>,
    pub target: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub tool_tip_ids: Cell<StringId>,
    pub next: RefCell<Option<Rc<dyn IHudItem>>>,
}

impl HudItemState {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            target: Watcher::new(None),
            tool_tip_ids: Cell::new(StringId::None),
            next: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        self.target.delete();
    }
    pub fn required_target(&self) -> Rc<dyn SpaceObject> {
        self.target.get().expect("The HUD item watches no ship.")
    }
}
