use crate::common::ResourceStrings;
use crate::interface::Anchor;
use crate::interface::BaseRichTextWindow;
use crate::interface::BaseRichTextWindowBase;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::RichTextWindow;
use crate::interface::RichTextWindowBase;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::rich_text_window_update;
use crate::screens::Chat;
use crate::screens::ChatChatText;
use crate::screens::Player;
use crate::screens::current;
use crate::screens::reference_node;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_game::common::Reputation;
use liberty_game::common::ReputationGroupId;
use liberty_game::common::ReputationVibe;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct MessageWindow {
    pub this: Weak<Self>,
    pub base: RichTextWindowBase,
    pub text: RefCell<Option<Rc<ChatChatText>>>,
    pub shown_changes: Cell<i32>,
}

impl MessageWindow {
    pub fn new() -> Rc<Self> {
        let window = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RichTextWindowBase::new(),
            text: RefCell::new(None),
            shown_changes: Cell::new(0),
        });
        window
            .base_rich_text_window_base()
            .initialize_tip(window.clone());
        window
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_text(&self, value: Option<Rc<ChatChatText>>) {
        self.shown_changes.set(0);
        *self.text.borrow_mut() = value;
    }
    pub fn show_text(&self) {
        if let Some(text) = current(&self.text) {
            self.clear();
            self.append_node(&reference_node(&text.list));
            self.shown_changes.set(text.change_count.get());
        }
    }
}

impl LinkTree<dyn Window3D> for MessageWindow {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for MessageWindow {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base.base.base
    }
    fn anchor(&self) -> Option<Anchor> {
        let base = self.window3_d_base();
        (base.parent().is_none()
            && base.transform.get().translation == Chat::MESSAGE_POSITION_DEFAULT)
            .then_some(Anchor::TOP_LEFT)
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        crate::interface::rich_text_window_delete(self)
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        crate::interface::window_control_as_control(self)
    }
    fn hit_test(&self, _mouse: Vector) -> bool {
        false
    }
    fn move_to(&self, position: Vector) {
        crate::interface::base_rich_text_window_move_to(self, position)
    }
    fn turn_to(&self, orientation: Matrix3) {
        crate::interface::window_control_turn_to(self, orientation)
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        crate::interface::rich_text_window_setup(self, parent, setup)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        if let Some(changed) = Reputation::get_changed_affiliation_client_map() {
            for (client, faction) in changed {
                if client != Player::client_id() {
                    continue;
                }
                let mut previous_faction = ReputationGroupId::none();
                ReputationVibe::get_affiliation(Player::reputation(), &mut previous_faction, false);
                if faction != ReputationGroupId::none() {
                    Chat::add_log_line(
                        &Chat::prefixes().new_affiliation,
                        &ResourceStrings::load(Reputation::get_name(faction), 128),
                    );
                }
                if previous_faction != ReputationGroupId::none() {
                    Chat::add_log_line(
                        &Chat::prefixes().lost_affiliation,
                        &ResourceStrings::load(Reputation::get_name(previous_faction), 128),
                    );
                }
            }
            Reputation::with_changed_affiliations(|changed| changed.borrow_mut().clear());
        }
        if let Some(text) = current(&self.text) {
            if let Some(chat_log) = Chat::chat_log()
                && Chat::chat_time().wrapping_sub(chat_log.oldest_recent_time.get())
                    > chat_log.max_age_milliseconds
            {
                chat_log.rebuild_recent();
            }
            if self.shown_changes.get() != text.change_count.get() {
                self.show_text();
            }
        }
        rich_text_window_update(self);
    }
    fn update_disabled(&self) {
        crate::interface::base_rich_text_window_update_disabled(self)
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        crate::interface::window_control_on_mouse_button(self, mouse_event)
    }
    fn handle_command(
        &self,
        command: WindowCommand,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        crate::interface::base_rich_text_window_handle_command(self, command, sender, value)
    }
    fn draw(&self) {
        crate::interface::base_rich_text_window_draw(self)
    }
}

impl WindowControl for MessageWindow {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base.base.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn set_model_offset(&self, offset: Vector) {
        crate::interface::base_rich_text_window_set_model_offset(self, offset)
    }
}

impl BaseRichTextWindow for MessageWindow {
    fn base_rich_text_window_base(&self) -> &BaseRichTextWindowBase {
        &self.base.base
    }
    fn base_rich_text_window_rc(&self) -> Rc<dyn BaseRichTextWindow> {
        self.rc()
    }
    fn layout_lines(&self) {
        crate::interface::rich_text_window_layout_lines(self)
    }
}

impl RichTextWindow for MessageWindow {
    fn rich_text_window_base(&self) -> &RichTextWindowBase {
        &self.base
    }
    fn rich_text_window_rc(&self) -> Rc<dyn RichTextWindow> {
        self.rc()
    }
}

impl IDataViewOwner for MessageWindow {}
