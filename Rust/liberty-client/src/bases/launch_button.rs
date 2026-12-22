use crate::bases::ExitDoorButton;
use crate::bases::ExitDoorButtonBase;
use crate::bases::RoomButton;
use crate::bases::RoomButtonBase;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct LaunchButton {
    pub this: Weak<Self>,
    pub base: ExitDoorButtonBase,
}

impl LaunchButton {
    pub fn new() -> Rc<Self> {
        let button = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ExitDoorButtonBase::new(),
        });
        button.base.launch.set(true);
        button
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl RoomButton for LaunchButton {
    fn room_button_base(&self) -> &RoomButtonBase {
        &self.base.base
    }
    fn room_button_rc(&self) -> Rc<dyn RoomButton> {
        self.rc()
    }
    fn activate(&self) {
        crate::bases::exit_door_button_activate(self)
    }
    fn update(&self, delta_time: f32) {
        crate::bases::exit_door_button_update(self, delta_time)
    }
}

impl ExitDoorButton for LaunchButton {
    fn exit_door_button_base(&self) -> &ExitDoorButtonBase {
        &self.base
    }
    fn exit_door_button_rc(&self) -> Rc<dyn ExitDoorButton> {
        self.rc()
    }
}
