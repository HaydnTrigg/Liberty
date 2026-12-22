use crate::common::FrameTiming;
use crate::common::GlCapability;
use crate::common::OpenGl;
use crate::common::PrimitiveMode;
use crate::common::Rgba;
use crate::interface::BaseRichTextWindow;
use crate::interface::BaseRichTextWindowBase;
use crate::interface::EditCase;
use crate::interface::EventIHandler;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::KeyMap;
use crate::interface::KeyMapState;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::RichTextEditCharacter;
use crate::interface::RichTextWindow;
use crate::interface::RichTextWindowBase;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::base_rich_text_window_draw;
use crate::interface::rich_text_window_delete;
use crate::interface::rich_text_window_update;
use crate::interface::window_control_on_mouse_button;
use indexmap::IndexSet;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_game::common::RdlEntry;
use liberty_game::common::RdlNode;
use liberty_game::common::RdlReferenceNode;
use liberty_game::common::RenderDisplayList;
use liberty_game::common::RenderDisplayListBase;
use liberty_game::common::TextAttributesNode;
use liberty_game::common::TextNode;
use liberty_game::common::TextRenderAttributes;
use liberty_game::common::TextRenderContext;
use liberty_platform::FloatConversion;
use liberty_platform::Ime;
use liberty_platform::VirtualKey;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct RichTextEditWindowBase {
    pub this: Weak<Self>,
    pub base: RichTextWindowBase,
    pub cursor: Cell<i32>,
    pub cursor_on: Cell<bool>,
    pub blink_time: Cell<f32>,
    pub cursor_color: Rgba,
    pub pass_cancel: Cell<bool>,
    pub chars: RefCell<Vec<Rc<RichTextEditCharacter>>>,
    pub attributes: Rc<TextRenderAttributes>,
    pub prefix: Rc<dyn RenderDisplayList>,
    pub text: Rc<dyn RenderDisplayList>,
    pub use_style: Cell<bool>,
    pub style: Rc<dyn RenderDisplayList>,
    pub password: Cell<bool>,
    pub case_mode: Cell<EditCase>,
    pub max_length: Cell<i32>,
    pub filter_characters: RefCell<IndexSet<u16>>,
    pub replacement: Cell<u16>,
    pub whitelist: Cell<bool>,
    pub ime_enabled: Cell<bool>,
}

impl RichTextEditWindowBase {
    pub const CURSOR_BLINK_TIME: f32 = 0.5;
    pub const CURSOR_SCALE: f32 = 1.0;
    pub const CURSOR_INSET: f32 = 2.0;
    pub fn new() -> Self {
        let base = RichTextWindowBase::new();
        let attributes = TextRenderAttributes::new();
        attributes.copy_from(&TextRenderAttributes::new_new_flags_new_color(0, 0xFFFFFF));
        Self {
            this: Weak::new(),
            base,
            cursor: Cell::new(0),
            cursor_on: Cell::new(true),
            blink_time: Cell::new(Self::CURSOR_BLINK_TIME),
            cursor_color: Rgba {
                r: 255,
                g: 255,
                b: 255,
                a: 255,
            },
            pass_cancel: Cell::new(true),
            chars: RefCell::new(Vec::new()),
            attributes,
            prefix: RenderDisplayListBase::new_rc(),
            text: RenderDisplayListBase::new_rc(),
            use_style: Cell::new(false),
            style: RenderDisplayListBase::new_rc(),
            password: Cell::new(false),
            case_mode: Cell::new(EditCase::None),
            max_length: Cell::new(0),
            filter_characters: RefCell::new(IndexSet::new()),
            replacement: Cell::new('_' as u16),
            whitelist: Cell::new(false),
            ime_enabled: Cell::new(true),
        }
    }
    pub fn new_rc() -> Rc<Self> {
        let window = Rc::new_cyclic(|this| {
            let mut value = Self::new();
            value.this = this.clone();
            value
        });
        window.base.base.initialize_tip(window.clone());
        window
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn convert_character(edit: &Rc<dyn RichTextEditWindow>, character: u16) -> u16 {
        Self::convert(edit.rich_text_edit_window_base(), character)
    }
    fn convert(edit: &RichTextEditWindowBase, character: u16) -> u16 {
        let mut character = character;
        if edit.case_mode.get() == EditCase::Upper
            && (b'a' as u16..=b'z' as u16).contains(&character)
        {
            character -= (b'a' - b'A') as u16;
        } else if edit.case_mode.get() == EditCase::Lower
            && (b'A' as u16..=b'Z' as u16).contains(&character)
        {
            character += (b'a' - b'A') as u16;
        }

        let in_set = edit.filter_characters.borrow().contains(&character);
        if if edit.whitelist.get() {
            !in_set
        } else {
            in_set
        } {
            character = edit.replacement.get();
        }
        character
    }
    pub fn character_index(chars: &[Rc<RichTextEditCharacter>], index: i32) -> i32 {
        index.clamp(0, chars.len() as i32)
    }
    pub fn is_control(character: u16) -> bool {
        matches!(character, 0..=0x1F | 0x7F..=0x9F | 0xAD | 0x600..=0x603 | 0x6DD | 0x70F | 0x17B4 | 0x17B5 | 0x200B..=0x200F | 0x202A..=0x202E | 0x2060..=0x2064 | 0x206A..=0x206F | 0xFEFF | 0xFFF9..=0xFFFB)
    }
}

impl Default for RichTextEditWindowBase {
    fn default() -> Self {
        Self::new()
    }
}

fn is_key_handler<T: ?Sized>(this: &T) -> bool {
    KeyMap::get_handler()
        .is_some_and(|handler| std::ptr::addr_eq(Rc::as_ptr(&handler), this as *const T))
}

pub trait RichTextEditWindow: RichTextWindow + EventIHandler {
    fn rich_text_edit_window_base(&self) -> &RichTextEditWindowBase;
    fn rich_text_edit_window_rc(&self) -> Rc<dyn RichTextEditWindow>;
    fn on_focus(&self) {
        rich_text_edit_window_on_focus(self)
    }
    fn on_unfocus(&self) {
        rich_text_edit_window_on_unfocus(self)
    }
    fn has_text(&self) -> bool {
        self.rich_text_edit_window_base().text.get_element_count() != 0
    }
    fn reset_text(&self, value: &str) {
        self.clear_text();
        self.set_text(value);
    }
    fn set_max_length(&self, length: i32) {
        if length >= 0 {
            self.rich_text_edit_window_base().max_length.set(length);
        }
    }
    fn set_use_style(&self, value: bool) {
        let base = self.rich_text_edit_window_base();
        let changed = value != base.use_style.get();
        base.use_style.set(value);
        if changed {
            self.rebuild();
        }
    }
    fn set_password(&self, value: bool) {
        let base = self.rich_text_edit_window_base();
        let changed = value != base.password.get();
        base.password.set(value);
        if changed {
            self.rebuild();
        }
    }
    fn set_ime(&self, value: bool) {
        self.rich_text_edit_window_base().ime_enabled.set(value);
        if is_key_handler(self) {
            Ime::enable(value);
        }
    }
    fn set_pass_cancel(&self, value: bool) {
        let base = self.rich_text_edit_window_base();
        if base.pass_cancel.get() == value {
            return;
        }

        base.pass_cancel.set(value);
        if is_key_handler(self) {
            if base.pass_cancel.get() {
                EventIHandler::remove(self, UserCommand::Cancel);
            } else {
                EventIHandler::add(self, UserCommand::Cancel);
            }
        }
    }
    fn clear_text(&self) {
        let base = self.rich_text_edit_window_base();
        base.chars.borrow_mut().clear();
        base.cursor.set(0);
        self.rebuild();
    }
    fn set_text(&self, text: &str) {
        let base = self.rich_text_edit_window_base();
        base.chars.borrow_mut().clear();
        let edit_character = RichTextEditCharacter::new();
        edit_character.attributes.copy_from(&base.attributes);
        for character in text.encode_utf16() {
            if character == 0 {
                break;
            }
            if base.max_length.get() != 0
                && base.chars.borrow().len() as u32 >= base.max_length.get() as u32
            {
                break;
            }
            edit_character
                .character
                .set(RichTextEditWindowBase::convert(base, character));
            let copy = RichTextEditCharacter::duplicate(&edit_character);
            base.chars.borrow_mut().push(copy);
        }
        base.cursor.set(base.chars.borrow().len() as i32);
        self.rebuild();
    }
    fn get_length(&self) -> i32 {
        self.rich_text_edit_window_base().chars.borrow().len() as i32
    }
    fn get_text(&self, buffer: &mut String, size: i32) -> i32 {
        let chars = self.rich_text_edit_window_base().chars.borrow();
        let length = chars.len() as i32;
        if size <= 0 {
            return length;
        }

        let count = if size - 1 < length { size - 1 } else { length };
        let copy: Vec<u16> = chars
            .iter()
            .take(count as usize)
            .map(|character| character.character.get())
            .collect();
        *buffer = String::from_utf16_lossy(&copy);
        count + 1
    }
    fn focus(&self) {
        self.show();
        KeyMap::push_handler(self.rich_text_edit_window_rc());
        EventIHandler::add(self, UserCommand::Key);
        EventIHandler::add(self, UserCommand::Character);
        if self.rich_text_edit_window_base().pass_cancel.get() {
            EventIHandler::remove(self, UserCommand::Cancel);
        } else {
            EventIHandler::add(self, UserCommand::Cancel);
        }
        Ime::enable(self.rich_text_edit_window_base().ime_enabled.get());
        self.on_focus();
    }
    fn unfocus(&self, hide: bool) {
        self.on_unfocus();
        EventIHandler::remove(self, UserCommand::Key);
        EventIHandler::remove(self, UserCommand::Character);
        EventIHandler::remove(self, UserCommand::Cancel);
        KeyMap::remove_handler(&(self.rich_text_edit_window_rc() as Rc<dyn EventIHandler>));
        if hide {
            self.hide();
        }
        Ime::enable(false);
    }
    fn add_filter_characters(&self, characters: Option<&str>, count: i32) {
        if let Some(characters) = characters {
            let units: Vec<u16> = characters.encode_utf16().collect();
            let mut count = count;
            while count != 0 {
                count = count.wrapping_sub(1);
                let character = if count < units.len() as i32 {
                    units[count as usize]
                } else {
                    0
                };
                self.rich_text_edit_window_base()
                    .filter_characters
                    .borrow_mut()
                    .insert(character);
            }
        }
    }
    fn handle_key(&self, state: &Rc<dyn KeyMapState>) -> bool {
        rich_text_edit_window_handle_key(self, state)
    }
    fn handle_character(&self, state: &Rc<dyn KeyMapState>) -> bool {
        rich_text_edit_window_handle_character(self, state)
    }
    fn append_text(&self, start: i32, count: i32) {
        if count <= 0 {
            return;
        }

        let base = self.rich_text_edit_window_base();
        let mut buffer = vec![0u16; (count + 1) as usize];
        {
            let chars = base.chars.borrow();
            for character_index in 0..count as usize {
                buffer[character_index] = if base.password.get() {
                    '*' as u16
                } else {
                    chars[start as usize + character_index].character.get()
                };
            }
        }
        let end = buffer
            .iter()
            .position(|&character| character == 0)
            .unwrap_or(buffer.len());
        let node = TextNode::new_new_text_length(&String::from_utf16_lossy(&buffer[..end]), -1)
            as Rc<dyn RdlNode>;
        base.text
            .render_display_list_base()
            .nodes
            .borrow_mut()
            .push(RdlEntry::new(&node));
    }
    fn rebuild(&self) {
        let base = self.rich_text_edit_window_base();
        self.clear();
        self.append_node(&(RdlReferenceNode::new(base.prefix.clone()) as Rc<dyn RdlNode>));
        self.append_node(&(RdlReferenceNode::new(base.text.clone()) as Rc<dyn RdlNode>));
        base.text
            .render_display_list_base()
            .nodes
            .borrow_mut()
            .clear();
        let chars = base.chars.borrow().clone();
        if chars.is_empty() {
            return;
        }

        let current = TextRenderAttributes::duplicate(&chars[0].attributes);
        let node = if base.use_style.get() {
            RdlReferenceNode::new(base.style.clone()) as Rc<dyn RdlNode>
        } else {
            TextAttributesNode::new_new_attributes_new_mask_new_default_mask(
                &current, 0xFFFFFFFF, 0,
            ) as Rc<dyn RdlNode>
        };
        base.text
            .render_display_list_base()
            .nodes
            .borrow_mut()
            .push(RdlEntry::new(&node));

        let mut start = 0;
        if !base.use_style.get() {
            for (character_index, character) in chars.iter().enumerate() {
                if character.attributes.value.get() != current.value.get() {
                    self.append_text(start, character_index as i32 - start);
                    current.copy_from(&character.attributes);
                    let node = TextAttributesNode::new_new_attributes_new_mask_new_default_mask(
                        &current, 0xFFFFFFFF, 0,
                    ) as Rc<dyn RdlNode>;
                    base.text
                        .render_display_list_base()
                        .nodes
                        .borrow_mut()
                        .push(RdlEntry::new(&node));
                    start = character_index as i32;
                }
            }
        }
        if start < chars.len() as i32 {
            self.append_text(start, chars.len() as i32 - start);
        }
    }
    fn set_cursor(&self, position: i32) {
        let base = self.rich_text_edit_window_base();
        let chars = base.chars.borrow();
        let count = chars.len() as i32;
        let upper = if count < position { count } else { position };
        base.cursor.set(if 0 < upper { upper } else { 0 });
        if count == 0 {
            return;
        }
        let cursor = base.cursor.get();
        if cursor == count {
            base.attributes
                .copy_from(&chars[(count - 1) as usize].attributes);
        } else if cursor > 0 {
            base.attributes
                .copy_from(&chars[(cursor - 1) as usize].attributes);
        } else {
            base.attributes.copy_from(&chars[0].attributes);
        }
    }
}

pub fn rich_text_edit_window_on_focus<This: RichTextEditWindow + ?Sized>(_this: &This) {}

pub fn rich_text_edit_window_on_unfocus<This: RichTextEditWindow + ?Sized>(_this: &This) {}

pub fn rich_text_edit_window_delete<This: RichTextEditWindow + ?Sized>(this: &This) {
    let base = this.rich_text_edit_window_base();
    base.style.delete();
    base.text.delete();
    base.prefix.delete();
    <dyn EventIHandler>::destruct(&(this.rich_text_edit_window_rc() as Rc<dyn EventIHandler>));
    rich_text_window_delete(this);
}

pub fn rich_text_edit_window_update<This: RichTextEditWindow + ?Sized>(this: &This) {
    rich_text_window_update(this);
    let base = this.rich_text_edit_window_base();
    base.blink_time
        .set(base.blink_time.get() - FrameTiming::get_delta() as f32);
    if base.blink_time.get() <= 0.0 {
        base.cursor_on.set(!base.cursor_on.get());
        while base.blink_time.get() < 0.0 {
            base.blink_time
                .set(base.blink_time.get() + RichTextEditWindowBase::CURSOR_BLINK_TIME);
        }
    }
}

pub fn rich_text_edit_window_draw<This: RichTextEditWindow + ?Sized>(this: &This) {
    base_rich_text_window_draw(this);
    if !this.window3_d_base().visible.get() || !is_key_handler(this) {
        return;
    }

    let base = this.rich_text_edit_window_base();
    let window = this.base_rich_text_window_base();
    OpenGl::depth_mask(false);
    OpenGl::disable(GlCapability::DepthTest);
    OpenGl::disable(GlCapability::CullFace);
    OpenGl::disable(GlCapability::Blend);
    OpenGl::push_projection();
    OpenGl::ortho_screen();
    window.context().reset_to_default();
    window.context().set_position_y(0);
    window.context().set_position_x(0);
    let mut cursor_x = 0.0f32;
    let mut cursor_y = 0.0f32;
    let mut cursor_height = 0.0f32;
    let context: Rc<dyn TextRenderContext> = window.context();
    if window.lines.get_element_position(
        &context,
        base.prefix.get_element_count() + base.cursor.get(),
        &mut cursor_x,
        &mut cursor_y,
        &mut cursor_height,
    ) {
        let mut scroll_left = 0;
        let mut scroll_top = 0;
        this.get_scroll(&mut scroll_left, &mut scroll_top);
        cursor_x -= scroll_left as f32;
        cursor_height = cursor_height * RichTextEditWindowBase::CURSOR_SCALE
            - RichTextEditWindowBase::CURSOR_INSET * 2.0;
        cursor_y = cursor_y - scroll_top as f32 + RichTextEditWindowBase::CURSOR_INSET;
        let pixel_width = window.pixel_width.get() as f32;
        let pixel_height = window.pixel_height.get() as f32;
        if cursor_x >= 0.0
            && pixel_width > cursor_x
            && cursor_y < pixel_height
            && -cursor_height < cursor_y
        {
            if cursor_y < 0.0 {
                cursor_height += cursor_y;
                cursor_y = 0.0;
            } else if cursor_y + cursor_height >= pixel_height {
                cursor_height = pixel_height - cursor_y;
            }
            let screen_rectangle = window.screen_rectangle.get();
            cursor_x += screen_rectangle.left as f32;
            cursor_y += screen_rectangle.top as f32;
            if base.ime_enabled.get() {
                Ime::set_caret(
                    FloatConversion::float_to_int(cursor_x),
                    FloatConversion::float_to_int(cursor_y),
                    FloatConversion::float_to_int(cursor_height),
                );
            }
            if base.cursor_on.get() {
                let color = base.cursor_color;
                OpenGl::color4ubv(&[color.r, color.g, color.b, color.a]);
                OpenGl::disable(GlCapability::Texture2D);
                OpenGl::begin(PrimitiveMode::Lines);
                OpenGl::vertex3f(cursor_x, cursor_y, 0.0);
                OpenGl::vertex3f(cursor_x, cursor_y + cursor_height, 0.0);
                OpenGl::end();
            }
        }
    }
    OpenGl::pop_projection();
    OpenGl::enable(GlCapability::DepthTest);
    OpenGl::depth_mask(true);
}

pub fn rich_text_edit_window_handle<This: RichTextEditWindow + ?Sized>(
    this: &This,
    event: UserCommand,
) -> bool {
    if event == UserCommand::Cancel {
        if KeyMap::state().key_map_state_base().from_keyboard.get() {
            KeyMap::send_event(UserCommand::Cancel, false);
            return true;
        }
        return false;
    }
    if event == UserCommand::Character {
        return this.handle_character(&KeyMap::state());
    }
    if event == UserCommand::Key {
        return this.handle_key(&KeyMap::state());
    }
    false
}

pub fn rich_text_edit_window_handle_key<This: RichTextEditWindow + ?Sized>(
    this: &This,
    state: &Rc<dyn KeyMapState>,
) -> bool {
    if !this.window3_d_base().active.get() {
        return false;
    }
    let state = state.key_map_state_base();
    if !state.down.get() {
        return false;
    }

    let base = this.rich_text_edit_window_base();
    let attributes = &base.attributes;
    let style_key = !base.use_style.get() && state.modifiers.get().control;
    let mut handled = true;
    match state.key.get() {
        VirtualKey::B => {
            if style_key {
                attributes.set_bold(if attributes.bold() == 0 { 1 } else { 0 });
            } else {
                handled = false;
            }
        }
        VirtualKey::I => {
            if style_key {
                attributes.set_italic(if attributes.italic() == 0 { 1 } else { 0 });
            } else {
                handled = false;
            }
        }
        VirtualKey::U => {
            if style_key {
                attributes.set_underline(if attributes.underline() == 0 { 1 } else { 0 });
            } else {
                handled = false;
            }
        }
        VirtualKey::Add => {
            if style_key {
                if attributes.face() < 31 {
                    attributes.set_face(attributes.face() + 1);
                }
            } else {
                handled = false;
            }
        }
        VirtualKey::Subtract => {
            if style_key {
                if attributes.face() > 0 {
                    attributes.set_face(attributes.face() - 1);
                }
            } else {
                handled = false;
            }
        }
        VirtualKey::Left => this.set_cursor(base.cursor.get() - 1),
        VirtualKey::Right => this.set_cursor(base.cursor.get() + 1),
        VirtualKey::Back => {
            if base.cursor.get() > 0 {
                this.set_cursor(base.cursor.get() - 1);
                let index = RichTextEditWindowBase::character_index(
                    &base.chars.borrow(),
                    base.cursor.get(),
                );
                base.chars.borrow_mut().remove(index as usize);
                this.rebuild();
            }
        }
        VirtualKey::Tab | VirtualKey::Insert => handled = false,
        VirtualKey::Home => this.set_cursor(0),
        VirtualKey::End => this.set_cursor(base.chars.borrow().len() as i32),
        VirtualKey::Delete => {
            let index =
                RichTextEditWindowBase::character_index(&base.chars.borrow(), base.cursor.get());
            if index != base.chars.borrow().len() as i32 {
                base.chars.borrow_mut().remove(index as usize);
                this.set_cursor(base.cursor.get());
                this.rebuild();
            }
        }
        VirtualKey::Escape => {
            if let Some(parent) = this.window3_d_base().parent() {
                parent.handle_command(
                    WindowCommand::EditCancelled,
                    Some(&this.window_control_rc()),
                    0,
                );
            }
            return true;
        }
        VirtualKey::Return => {
            if let Some(parent) = this.window3_d_base().parent() {
                parent.handle_command(
                    WindowCommand::EditEntered,
                    Some(&this.window_control_rc()),
                    0,
                );
            }
            return true;
        }
        _ => handled = false,
    }
    handled
}

pub fn rich_text_edit_window_handle_character<This: RichTextEditWindow + ?Sized>(
    this: &This,
    state: &Rc<dyn KeyMapState>,
) -> bool {
    if !this.window3_d_base().active.get() {
        return false;
    }

    let base = this.rich_text_edit_window_base();
    let mut character = state.key_map_state_base().character.get();
    if RichTextEditWindowBase::is_control(character) {
        return true;
    }

    character = RichTextEditWindowBase::convert(base, character);
    if base.max_length.get() == 0
        || (base.chars.borrow().len() as u32) < base.max_length.get() as u32
    {
        let edit_character = RichTextEditCharacter::new();
        edit_character.attributes.copy_from(&base.attributes);
        edit_character.character.set(character);
        let index =
            RichTextEditWindowBase::character_index(&base.chars.borrow(), base.cursor.get());
        base.chars
            .borrow_mut()
            .insert(index as usize, edit_character);
        this.set_cursor(base.cursor.get() + 1);
        this.rebuild();
    }
    true
}

pub fn rich_text_edit_window_on_mouse_button<This: RichTextEditWindow + ?Sized>(
    this: &This,
    mouse_event: &Rc<WindowEvent>,
) -> bool {
    if let Some(parent) = this.window3_d_base().parent() {
        return parent.on_mouse_button(mouse_event);
    }
    window_control_on_mouse_button(this, mouse_event)
}

impl LinkTree<dyn Window3D> for RichTextEditWindowBase {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for RichTextEditWindowBase {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        rich_text_edit_window_delete(self)
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        crate::interface::window_control_as_control(self)
    }
    fn hit_test(&self, mouse: Vector) -> bool {
        crate::interface::base_rich_text_window_hit_test(self, mouse)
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
        rich_text_edit_window_update(self)
    }
    fn update_disabled(&self) {
        crate::interface::base_rich_text_window_update_disabled(self)
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        rich_text_edit_window_on_mouse_button(self, mouse_event)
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
        rich_text_edit_window_draw(self)
    }
}

impl WindowControl for RichTextEditWindowBase {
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

impl BaseRichTextWindow for RichTextEditWindowBase {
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

impl RichTextWindow for RichTextEditWindowBase {
    fn rich_text_window_base(&self) -> &RichTextWindowBase {
        &self.base
    }
    fn rich_text_window_rc(&self) -> Rc<dyn RichTextWindow> {
        self.rc()
    }
}

impl RichTextEditWindow for RichTextEditWindowBase {
    fn rich_text_edit_window_base(&self) -> &RichTextEditWindowBase {
        self
    }
    fn rich_text_edit_window_rc(&self) -> Rc<dyn RichTextEditWindow> {
        self.rc()
    }
}

impl IDataViewOwner for RichTextEditWindowBase {}

impl EventIHandler for RichTextEditWindowBase {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        rich_text_edit_window_handle(self, event)
    }
}
