use liberty_game::common::HotspotBehavior;
use liberty_game::common::RoomId;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct RoomButtonBase {
    pub this: Weak<Self>,
    pub location: Cell<RoomId>,
    pub behavior: Cell<HotspotBehavior>,
}

impl RoomButtonBase {
    pub fn new() -> Self {
        Self {
            this: Weak::new(),
            location: Cell::new(Default::default()),
            behavior: Cell::new(Default::default()),
        }
    }
    pub fn new_rc() -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new();
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub trait RoomButton: Any {
    fn room_button_base(&self) -> &RoomButtonBase;
    fn room_button_rc(&self) -> Rc<dyn RoomButton>;
    fn delete(&self) {
        room_button_delete(self)
    }
    fn activate(&self) {
        room_button_activate(self)
    }
    fn update(&self, delta_time: f32) {
        room_button_update(self, delta_time)
    }
    fn set(&self, location: RoomId, behavior: HotspotBehavior) {
        let b = self.room_button_base();
        b.location.set(location);
        b.behavior.set(behavior);
    }
}

pub fn room_button_delete<This: RoomButton + ?Sized>(_this: &This) {}

pub fn room_button_activate<This: RoomButton + ?Sized>(_this: &This) {}

pub fn room_button_update<This: RoomButton + ?Sized>(_this: &This, _delta_time: f32) {}

impl RoomButton for RoomButtonBase {
    fn room_button_base(&self) -> &RoomButtonBase {
        self
    }
    fn room_button_rc(&self) -> Rc<dyn RoomButton> {
        self.rc()
    }
}
