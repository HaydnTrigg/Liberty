use crate::bases::BaseSupport;
use crate::bases::ExitDoorState;
use crate::bases::LocationController;
use crate::bases::RoomButton;
use crate::bases::RoomButtonBase;
use crate::bases::ShipObject;
use crate::common::Mouse;
use crate::common::ScreenFade;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ExitDoorButtonBase {
    pub this: Weak<Self>,
    pub base: RoomButtonBase,
    pub state: Cell<ExitDoorState>,
    pub launch: Cell<bool>,
    pub time: Cell<f32>,
}

impl ExitDoorButtonBase {
    pub fn new() -> Self {
        Self {
            this: Weak::new(),
            base: RoomButtonBase::new(),
            state: Cell::new(Default::default()),
            launch: Cell::new(Default::default()),
            time: Cell::new(Default::default()),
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

pub trait ExitDoorButton: RoomButton {
    fn exit_door_button_base(&self) -> &ExitDoorButtonBase;
    fn exit_door_button_rc(&self) -> Rc<dyn ExitDoorButton>;
}

pub fn exit_door_button_activate<This: ExitDoorButton + ?Sized>(this: &This) {
    let b = this.exit_door_button_base();
    if b.state.get() == ExitDoorState::Idle {
        b.state.set(ExitDoorState::FadingOut);
        b.time.set(0.0);
        ScreenFade::fade(1.0, (1.0 / ScreenFade::duration() as f64) as f32);
        Mouse::set_is_enabled(false);
        LocationController::instance().play_room_sounds(this.room_button_base().location.get());
    }
}

pub fn exit_door_button_update<This: ExitDoorButton + ?Sized>(this: &This, delta_time: f32) {
    let b = this.exit_door_button_base();
    if b.state.get() == ExitDoorState::Idle {
        return;
    }
    if b.state.get() == ExitDoorState::FadingOut {
        b.time.set(b.time.get() + delta_time);
        if b.time.get() >= ScreenFade::duration() {
            b.state.set(ExitDoorState::FadedOut);
            Mouse::set_is_enabled(true);
            ScreenFade::set_alpha_f32(1.0);
        }
    } else if b.state.get() == ExitDoorState::FadedOut {
        if !b.launch.get() {
            LocationController::instance().go_to_location_later(
                this.room_button_base().location.get(),
                0.0,
                false,
            );
        } else if let Some(ship) = ShipObject::get_player() {
            ship.launch();
        } else {
            BaseSupport::end_in_spaceflight();
        }
        b.state.set(ExitDoorState::Idle);
    }
}

impl RoomButton for ExitDoorButtonBase {
    fn room_button_base(&self) -> &RoomButtonBase {
        &self.base
    }
    fn room_button_rc(&self) -> Rc<dyn RoomButton> {
        self.rc()
    }
    fn activate(&self) {
        exit_door_button_activate(self)
    }
    fn update(&self, delta_time: f32) {
        exit_door_button_update(self, delta_time)
    }
}

impl ExitDoorButton for ExitDoorButtonBase {
    fn exit_door_button_base(&self) -> &ExitDoorButtonBase {
        self
    }
    fn exit_door_button_rc(&self) -> Rc<dyn ExitDoorButton> {
        self.rc()
    }
}
