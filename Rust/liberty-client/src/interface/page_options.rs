use crate::interface::EventIHandler;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceSound;
use crate::interface::InterfaceSoundId;
use crate::interface::IntroState;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::OptionsPageButton;
use crate::interface::UIPageIUIPage;
use crate::interface::UIPageMasterWindow;
use crate::interface::UIPageMasterWindowBase;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowManager;
use crate::screens::NeuroNetPreferences;
use crate::screens::PreferencesButton;
use crate::screens::PreferencesSetup;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct PageOptions {
    pub this: Weak<Self>,
    pub base: UIPageMasterWindowBase,
    pub next_state: Cell<IntroState>,
    pub preferences: RefCell<Option<Rc<NeuroNetPreferences>>>,
}

impl PageOptions {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: UIPageMasterWindowBase::new(None),
            next_state: Cell::new(IntroState::None),
            preferences: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn is_done(&self) -> bool {
        let preferences = self.preferences.borrow().clone();
        if let Some(preferences) = preferences.as_ref()
            && preferences.closed.get()
        {
            self.next_state.set(
                if preferences.pressed_button.get() == PreferencesButton::Account {
                    IntroState::Account
                } else {
                    IntroState::Menu
                },
            );
            WindowManager::destroy(Some(&(preferences.clone() as Rc<dyn Window3D>)));
            *self.preferences.borrow_mut() = None;
            return true;
        }
        preferences.is_none() || self.next_state.get() != IntroState::None
    }
    pub fn get_next(&self) -> IntroState {
        match self.next_state.get() {
            IntroState::None => IntroState::Menu,
            next => next,
        }
    }
}

impl LinkTree<dyn Window3D> for PageOptions {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for PageOptions {
    fn window3d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        crate::interface::ui_page_master_window_delete(self)
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        _setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        crate::interface::ui_page_master_window_setup(self, parent, None);
        self.next_state.set(IntroState::None);
        let setup: Rc<dyn IWindowSetup> = PreferencesSetup::new(false);
        let preferences = WindowManager::require_new_window::<NeuroNetPreferences>(
            Some("NN_Preferences"),
            "NN_Preferences",
            None,
            Some(&setup),
        );
        *self.preferences.borrow_mut() = Some(preferences);
        true
    }
    fn on_close(&self) {
        crate::interface::ui_page_master_window_on_close(self)
    }
    fn handle_command(
        &self,
        command: WindowCommand,
        _sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        if command == WindowCommand::TextMessageButtonClicked {
            InterfaceSound::play_or_restart(InterfaceSoundId::SelectItem);
            if OptionsPageButton(value) != OptionsPageButton::Back {
                return false;
            }
            self.next_state.set(IntroState::Menu);
            return true;
        }
        command == WindowCommand::ItemDoubleClicked
    }
}

impl UIPageMasterWindow for PageOptions {
    fn ui_page_master_window_base(&self) -> &UIPageMasterWindowBase {
        &self.base
    }
    fn ui_page_master_window_rc(&self) -> Rc<dyn UIPageMasterWindow> {
        self.rc()
    }
}

impl UIPageIUIPage for PageOptions {
    fn find(&self, name: &str) -> Option<Rc<dyn Window3D>> {
        crate::interface::ui_page_master_window_find(self, name)
    }
}

impl EventIHandler for PageOptions {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        crate::interface::ui_page_master_window_handle(self, event)
    }
}
