use crate::common::FrameTiming;
use crate::common::Rgba;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::TextControl;
use crate::interface::TextControlBase;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::WindowKey;
use crate::interface::parent_control;
use crate::interface::text_control_replace_text;
use crate::interface::text_control_update;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_game::common::StringId;
use liberty_platform::Keyboard;
use liberty_platform::VirtualKey;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct EditControl {
    pub this: Weak<Self>,
    pub base: TextControlBase,
    pub cursor_time: Cell<f32>,
    pub cursor_shown: Cell<bool>,
    pub max_length: Cell<i32>,
    pub editing: Cell<bool>,
    pub digits_only: Cell<bool>,
}

impl EditControl {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TextControlBase::new(),
            cursor_time: Cell::new(0.0),
            cursor_shown: Cell::new(false),
            max_length: Cell::new(-1),
            editing: Cell::new(true),
            digits_only: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn tell_parent(&self, text: Option<&str>) {
        if let Some(parent) = parent_control(self) {
            parent.on_edit_changed(text);
        }
    }
    pub fn append_character(&self, character: u16) {
        let mut text = self.get_text().unwrap_or_default();
        text.push(char::from_u32(character as u32).unwrap_or(char::REPLACEMENT_CHARACTER));
        self.set_text(Some(&text));
    }
    pub fn hide_cursor(&self) {
        if !self.cursor_shown.get() {
            return;
        }

        let mut text = self.get_text().unwrap_or_default();
        if text.pop().is_some() {
            self.set_text(Some(&text));
        }
        self.cursor_shown.set(false);
    }
    pub fn set_digits_only(&self) {
        self.digits_only.set(true);
    }
    pub fn start_editing(&self, max_length: i32) {
        self.editing.set(true);
        self.max_length.set(max_length);
    }
    pub fn stop_editing(&self) {
        self.editing.set(false);
        self.hide_cursor();
    }
}

impl LinkTree<dyn Window3D> for EditControl {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for EditControl {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        crate::interface::text_control_delete(self)
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        crate::interface::window_control_as_control(self)
    }
    fn hit_test(&self, mouse: Vector) -> bool {
        crate::interface::text_control_hit_test(self, mouse)
    }
    fn move_to(&self, position: Vector) {
        crate::interface::text_control_move_to(self, position)
    }
    fn turn_to(&self, orientation: Matrix3) {
        crate::interface::text_control_turn_to(self, orientation)
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        crate::interface::text_control_setup(self, parent, setup)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        if !self.editing.get() {
            return;
        }

        self.cursor_time
            .set((self.cursor_time.get() as f64 + FrameTiming::get_delta()) as f32);
        while self.cursor_time.get() >= 0.5 {
            self.cursor_time.set(self.cursor_time.get() - 0.5);
            if !self.cursor_shown.get() {
                self.append_character('|' as u16);
                self.cursor_shown.set(true);
            } else {
                self.hide_cursor();
            }
        }
        text_control_update(self);
    }
    fn update_disabled(&self) {
        crate::interface::text_control_update_disabled(self)
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        crate::interface::text_control_on_mouse_button(self, mouse_event)
    }
    fn on_key(&self, key: VirtualKey, state: WindowKey) -> bool {
        if !self.window3_d_base().active.get() || !self.editing.get() {
            return false;
        }

        if key == VirtualKey::Return {
            if state.released {
                if self.window3_d_base().parent().is_some() {
                    self.hide_cursor();
                    self.cursor_time.set(0.0);
                    self.tell_parent(self.get_text().as_deref());
                }
                return true;
            }
        } else if key == VirtualKey::Back {
            if state.down {
                return true;
            }
            self.hide_cursor();
            self.cursor_time.set(0.0);

            let mut text = self.get_text().unwrap_or_default();
            let length = text.encode_utf16().count();
            if text.pop().is_some() {
                self.set_text(Some(&text));
            }
            self.tell_parent(if length > 1 { self.get_text() } else { None }.as_deref());
            return true;
        }

        let mut character = 0;
        if (VirtualKey::Numpad0..=VirtualKey::Numpad9).contains(&key) {
            character = '0' as u16 + (key.0 - VirtualKey::Numpad0.0) as u16;
        } else {
            let typed = Keyboard::character(key);
            if typed >= ' ' as u16 {
                character = typed;
            }
        }

        if self.digits_only.get() && !('0' as u16..='9' as u16).contains(&character) {
            return false;
        }
        if state.down {
            return true;
        }
        if self.max_length.get() > 0 {
            let length = self.get_text().unwrap_or_default().encode_utf16().count() as i32;
            if length + 1 > self.max_length.get() {
                return true;
            }
        }

        if character != 0 {
            self.hide_cursor();
            self.cursor_time.set(0.0);
            self.append_character(character);
            self.tell_parent(self.get_text().as_deref());
        }
        true
    }
    fn handle_command(
        &self,
        command: WindowCommand,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        crate::interface::window_control_handle_command(self, command, sender, value)
    }
    fn draw(&self) {
        crate::interface::text_control_draw(self)
    }
}

impl WindowControl for EditControl {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn set_model_offset(&self, offset: Vector) {
        crate::interface::text_control_set_model_offset(self, offset)
    }
    fn replace_text(&self, text: Option<&str>) {
        self.cursor_shown.set(false);
        text_control_replace_text(self, text);
    }
    fn replace_text_ids(&self, ids: StringId) {
        crate::interface::text_control_replace_text_ids(self, ids)
    }
    fn set_clickable(&self, clickable: bool) {
        crate::interface::text_control_set_clickable(self, clickable)
    }
    fn set_custom_color(&self, color: Rgba, r#use: bool) {
        crate::interface::text_control_set_custom_color(self, color, r#use)
    }
    fn set_selected(&self, selected: bool) {
        crate::interface::text_control_set_selected(self, selected)
    }
}

impl TextControl for EditControl {
    fn text_control_base(&self) -> &TextControlBase {
        &self.base
    }
    fn text_control_rc(&self) -> Rc<dyn TextControl> {
        self.rc()
    }
}

impl IDataViewOwner for EditControl {}
