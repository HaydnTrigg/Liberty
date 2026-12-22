use crate::bases::NavBar;
use crate::bases::RoomButton;
use crate::bases::RoomButtonBase;
use crate::bases::room_button_delete;
use crate::interface::WindowManager;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct NewsVendorButton {
    pub this: Weak<Self>,
    pub base: RoomButtonBase,
}

impl NewsVendorButton {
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
    pub fn close_news() {
        if let Some(news) = WindowManager::find(Some("NN_News")) {
            NavBar::resume_pending_entry(false);
            WindowManager::destroy(Some(&news));
        }
    }
}

impl RoomButton for NewsVendorButton {
    fn room_button_base(&self) -> &RoomButtonBase {
        &self.base
    }
    fn room_button_rc(&self) -> Rc<dyn RoomButton> {
        self.rc()
    }
    fn delete(&self) {
        Self::close_news();
        room_button_delete(self);
    }
    fn activate(&self) {
        Self::close_news();
        WindowManager::create_window(
            Some("NN_News".to_string()),
            Some("NN_News".to_string()),
            None,
            None,
        );
    }
}
