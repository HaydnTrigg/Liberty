use crate::bases::RoomButton;
use crate::bases::RoomButtonBase;
use crate::bases::room_button_delete;
use crate::common::Mouse;
use crate::interface::WindowManager;
use crate::screens::NeuroNetMissionVendor;
use std::any::Any;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct MissionVendorButton {
    pub this: Weak<Self>,
    pub base: RoomButtonBase,
}

impl MissionVendorButton {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RoomButtonBase::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl RoomButton for MissionVendorButton {
    fn room_button_base(&self) -> &RoomButtonBase {
        &self.base
    }
    fn room_button_rc(&self) -> Rc<dyn RoomButton> {
        self.rc()
    }
    fn delete(&self) {
        if let Some(window) = WindowManager::find(Some("NN_MissionVendor")) {
            (window as Rc<dyn Any>)
                .downcast::<NeuroNetMissionVendor>()
                .expect("The window is not a mission vendor.")
                .close();
        }
        room_button_delete(self);
    }
    fn activate(&self) {
        WindowManager::create_window(
            Some("NN_MissionVendor".to_string()),
            Some("NN_MissionVendor".to_string()),
            None,
            None,
        );
        Mouse::set_is_enabled(true);
    }
}
