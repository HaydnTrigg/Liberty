use crate::interface::WindowControl;
use liberty_engine::mathematics::Vector;
use liberty_game::common::HotspotBehavior;
use liberty_game::common::RoomButtonInfo;
use liberty_game::common::RoomId;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct NavBarEntry {
    pub this: Weak<Self>,
    pub disabled: Cell<bool>,
    pub is_room: Cell<bool>,
    pub name: RefCell<Option<String>>,
    pub hotspot_name: RefCell<Option<String>>,
    pub button: Rc<dyn WindowControl>,
    pub target: RefCell<Option<Rc<RoomButtonInfo>>>,
    pub target_shown: Cell<bool>,
    pub lowered: Cell<bool>,
    pub offset: Cell<Vector>,
    pub behavior: Cell<HotspotBehavior>,
    pub location: Cell<RoomId>,
}

impl NavBarEntry {
    pub fn new(button: Rc<dyn WindowControl>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            disabled: Cell::new(false),
            is_room: Cell::new(true),
            name: RefCell::new(Some(String::new())),
            hotspot_name: RefCell::new(None),
            button,
            target: RefCell::new(None),
            target_shown: Cell::new(false),
            lowered: Cell::new(false),
            offset: Cell::new(Vector::default()),
            behavior: Cell::new(Default::default()),
            location: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn name(&self) -> String {
        self.name
            .borrow()
            .clone()
            .expect("The hotspot has no name.")
    }
    pub fn set_name(&self, value: Option<String>) {
        *self.name.borrow_mut() = value;
    }
    pub fn required_target(&self) -> Rc<RoomButtonInfo> {
        let target = self.target.borrow().clone();
        target.expect("The entry has no hotspot.")
    }
}
