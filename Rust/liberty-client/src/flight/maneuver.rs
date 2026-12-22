use crate::interface::ButtonIcon;
use crate::interface::UserCommand;
use liberty_game::common::StringId;
use liberty_game::common::ai::BehaviorType;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct Maneuver {
    pub this: Weak<Self>,
    pub nickname: RefCell<String>,
    pub icon_name: RefCell<String>,
    pub lit_icon_name: RefCell<String>,
    pub tool_tip_id: Cell<StringId>,
    pub key_event: Cell<UserCommand>,
    pub behavior: Cell<BehaviorType>,
    pub icon: RefCell<Option<Rc<ButtonIcon>>>,
    pub lit_icon: RefCell<Option<Rc<ButtonIcon>>>,
}

impl Maneuver {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            nickname: RefCell::new("".to_string()),
            icon_name: RefCell::new("".to_string()),
            lit_icon_name: RefCell::new("".to_string()),
            tool_tip_id: Cell::new(Default::default()),
            key_event: Cell::new(Default::default()),
            behavior: Cell::new(Default::default()),
            icon: RefCell::new(Default::default()),
            lit_icon: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
