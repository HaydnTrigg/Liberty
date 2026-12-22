use crate::common::Font;
use crate::common::GlCapability;
use crate::common::IFont;
use crate::common::Mouse;
use crate::common::OpenGl;
use crate::common::PrimitiveMode;
use crate::common::Rgba;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceColors;
use crate::interface::KeyMap;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::StringReference;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowEvent;
use crate::interface::WindowEventType;
use crate::interface::window3_d_delete;
use crate::interface::window3_d_draw;
use crate::interface::window3_d_setup;
use crate::interface::window3_d_update;
use liberty_engine::mathematics::Vector;
use liberty_game::server::CharacterSetCharacterInfo;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static LIST_BOX_LIST_DARK: Cell<Rgba> = const { Cell::new(Rgba { r: 55, g: 73, b: 90, a: 255 }) };
    static LIST_BOX_LIST_LIGHT: Cell<Rgba> = const { Cell::new(Rgba { r: 155, g: 205, b: 255, a: 255 }) };
}

#[derive(Default)]
pub struct ListBoxBase {
    pub this: Weak<Self>,
    pub base: Window3DBase,
    pub mouse_over: Cell<i32>,
    pub blink_line: Cell<i32>,
    pub list_font: Option<Rc<dyn IFont>>,
    pub values: RefCell<Vec<Option<Rc<CharacterSetCharacterInfo>>>>,
    pub items: Vec<Rc<StringReference>>,
    pub top: Cell<i32>,
    pub width: Cell<f32>,
    pub height: Cell<f32>,
    pub frame: Cell<bool>,
    pub grid: Cell<bool>,
    pub selectable: Cell<bool>,
    pub count: Cell<i32>,
    pub lines: Cell<i32>,
    pub selected: Cell<i32>,
}

impl ListBoxBase {
    pub const MAX_ITEMS: i32 = 256;
    pub fn list_dark() -> Rgba {
        LIST_BOX_LIST_DARK.with(Cell::get)
    }
    pub fn set_list_dark(value: Rgba) {
        LIST_BOX_LIST_DARK.with(|cell| cell.set(value));
    }
    pub fn list_light() -> Rgba {
        LIST_BOX_LIST_LIGHT.with(Cell::get)
    }
    pub fn set_list_light(value: Rgba) {
        LIST_BOX_LIST_LIGHT.with(|cell| cell.set(value));
    }
    pub fn new() -> Self {
        let value = Self {
            this: Weak::new(),
            base: Window3DBase::new(),
            mouse_over: Cell::new(0),
            blink_line: Cell::new(0),
            list_font: None,
            values: RefCell::new(vec![None; Self::MAX_ITEMS as usize]),
            items: (0..Self::MAX_ITEMS)
                .map(|_| StringReference::new())
                .collect(),
            top: Cell::new(0),
            width: Cell::new(0.0),
            height: Cell::new(0.0),
            frame: Cell::new(false),
            grid: Cell::new(false),
            selectable: Cell::new(false),
            count: Cell::new(0),
            lines: Cell::new(0),
            selected: Cell::new(0),
        };
        value.reset_fields();
        Self {
            list_font: Font::find_font(Some("ListText")),
            ..value
        }
    }
    fn reset_fields(&self) {
        self.selected.set(-1);
        self.mouse_over.set(-1);
        self.blink_line.set(-1);
        self.count.set(0);
        self.lines.set(16);
        self.top.set(0);
        self.frame.set(true);
        self.grid.set(false);
        self.selectable.set(true);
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

pub trait ListBox: Window3D {
    fn list_box_base(&self) -> &ListBoxBase;
    fn list_box_rc(&self) -> Rc<dyn ListBox>;
    fn reset(&self) {
        self.list_box_base().reset_fields();
    }
    fn set_value(&self, index: i32, value: Option<&Rc<CharacterSetCharacterInfo>>) {
        let base = self.list_box_base();
        if index < base.count.get() && index < ListBoxBase::MAX_ITEMS {
            base.values.borrow_mut()[index as usize] = value.cloned();
        }
    }
    fn get_text(&self, index: i32) -> Option<String> {
        let base = self.list_box_base();
        if index >= 0 && index < base.count.get() && index < ListBoxBase::MAX_ITEMS {
            let line = base.items[index as usize].value.borrow().clone();
            if let Some(line) = line {
                return line.get_text();
            }
        }
        None
    }
    fn set_selected(&self, index: i32) {
        let base = self.list_box_base();
        if index >= -1 && index < base.count.get() {
            base.selected.set(index);
        }
    }
    fn set_blink_line(&self, index: i32) {
        let base = self.list_box_base();
        if index >= -1 && index < base.count.get() {
            base.blink_line.set(index);
        }
    }
    fn required_list_font(&self) -> Rc<dyn IFont> {
        self.list_box_base()
            .list_font
            .clone()
            .unwrap_or_else(|| panic!("The list box has no font."))
    }
    fn set_text(&self, index: i32, text: Option<&str>) {
        let base = self.list_box_base();
        if index >= base.count.get() || index >= ListBoxBase::MAX_ITEMS {
            return;
        }

        let item = &base.items[index as usize];
        let existing = item.value.borrow().clone();
        let line = match existing {
            Some(line) => line,
            None => {
                let line = Font::create_string();
                *item.value.borrow_mut() = Some(line.clone());
                line
            }
        };
        line.set_font(base.list_font.clone());
        line.set_text(text);
    }
    fn get_value(&self, index: i32) -> Option<Rc<CharacterSetCharacterInfo>> {
        let base = self.list_box_base();
        if index != -1 && index < base.count.get() && index < ListBoxBase::MAX_ITEMS {
            return base.values.borrow()[index as usize].clone();
        }
        None
    }
    fn add(&self, text: Option<&str>, value: Option<&Rc<CharacterSetCharacterInfo>>) {
        let base = self.list_box_base();
        if base.count.get() >= ListBoxBase::MAX_ITEMS {
            return;
        }

        let index = base.count.get();
        base.count.set(index + 1);
        self.set_text(index, text);
        self.set_value(index, value);
    }
}

pub fn list_box_delete<This: ListBox + ?Sized>(this: &This) {
    for item in this.list_box_base().items.iter().rev() {
        item.delete();
    }
    window3_d_delete(this);
}

pub fn list_box_setup<This: ListBox + ?Sized>(
    this: &This,
    parent: Option<&Rc<dyn Window3D>>,
    setup: Option<&Rc<dyn IWindowSetup>>,
) -> bool {
    this.reset();
    window3_d_setup(this, parent, setup)
}

pub fn list_box_update<This: ListBox + ?Sized>(this: &This) {
    window3_d_update(this);

    let base = this.list_box_base();
    let origin = this.window3_d_base().transform.get().translation;
    let screen_origin = Font::to_screen(origin);
    let extent = Font::size_to_screen(base.width.get(), base.height.get(), origin.z);
    base.mouse_over.set(-1);
    let mouse = Mouse::position();
    if mouse.x as f32 >= screen_origin.x
        && mouse.x as f32 <= screen_origin.x + extent.x
        && mouse.y as f32 >= screen_origin.y
        && mouse.y as f32 <= screen_origin.y + extent.y
    {
        let line_height = this.required_list_font().get_height();
        let line = FloatConversion::float_to_int(
            (Mouse::position().y as f32 - screen_origin.y) / line_height as f32,
        );
        if line >= 0 && line < base.count.get() {
            base.mouse_over.set(base.top.get() + line);
        }
    }
}

pub fn list_box_draw<This: ListBox + ?Sized>(this: &This) {
    OpenGl::disable(GlCapability::DepthTest);
    OpenGl::disable(GlCapability::Texture2D);

    let base = this.list_box_base();
    let origin = this.window3_d_base().transform.get().translation;
    let screen_origin = Font::to_screen(origin);
    let mut line_position = screen_origin;
    let extent = Font::size_to_screen(base.width.get(), base.height.get(), origin.z);
    let max_width = FloatConversion::double_to_int((extent.x as f64).floor());

    let mut text_position = [0.0f32; 2];
    let mut last = base.top.get() + base.lines.get();
    if last > base.count.get() {
        last = base.count.get();
    }
    for item_index in base.top.get()..last {
        if base.selected.get() == item_index {
            Font::set_color(InterfaceColors::yellow());
        } else if base.blink_line.get() == item_index {
            Font::set_color(InterfaceColors::blink());
        } else {
            Font::set_color(InterfaceColors::light_blue_alpha());
        }

        let line = base.items[item_index as usize].value.borrow().clone();
        if let Some(line) = line
            && let Some(text) = line.get_text()
        {
            let size = this.required_list_font().get_size(Some(&text), -1);
            let mut cut = 0;
            if size.width as i32 > max_width {
                cut = size.width.wrapping_sub(max_width as u32) as i32;
            }
            text_position[0] = line_position.x;
            text_position[1] = line_position.y;
            line.draw(&text_position, 0.0, cut as f32);
        }
        line_position.y += this.required_list_font().get_height() as u32 as f32;
    }

    OpenGl::push_projection();
    OpenGl::ortho_screen();

    let frame_left = screen_origin.x;
    let frame_top = screen_origin.y;
    let frame_right = screen_origin.x + extent.x;
    let frame_bottom = screen_origin.y + extent.y;
    let dark = ListBoxBase::list_dark();
    let light = ListBoxBase::list_light();
    if base.frame.get() {
        OpenGl::begin(PrimitiveMode::Lines);
        OpenGl::color3ubv(&[dark.r, dark.g, dark.b]);
        OpenGl::vertex3f(frame_left, frame_top, 0.0);
        OpenGl::vertex3f(frame_right, frame_top, 0.0);
        OpenGl::vertex3f(frame_left, frame_top, 0.0);
        OpenGl::vertex3f(frame_left, frame_bottom, 0.0);
        OpenGl::color3ubv(&[light.r, light.g, light.b]);
        OpenGl::vertex3f(frame_right, frame_top, 0.0);
        OpenGl::vertex3f(frame_right, frame_bottom, 0.0);
        OpenGl::vertex3f(frame_left, frame_bottom, 0.0);
        OpenGl::vertex3f(frame_right, frame_bottom, 0.0);
        OpenGl::end();
    }
    if base.grid.get() {
        let step = this.required_list_font().get_height();
        OpenGl::color3ubv(&[light.r, light.g, light.b]);
        OpenGl::begin(PrimitiveMode::Lines);
        for grid_line in 0..=base.lines.get() {
            let grid_y = frame_top + (grid_line * step) as f32;
            OpenGl::vertex3f(frame_left, grid_y, 0.0);
            OpenGl::vertex3f(frame_right, grid_y, 0.0);
        }
        OpenGl::end();
    }
    OpenGl::pop_projection();

    window3_d_draw(this);
}

pub fn list_box_hit_test<This: ListBox + ?Sized>(this: &This, mouse: Vector) -> bool {
    let base = this.list_box_base();
    let translation = this.window3_d_base().transform.get().translation;
    let hit_point = mouse * (translation.z / mouse.z);
    let delta_x = hit_point.x - translation.x;
    if delta_x >= 0.0 && delta_x <= base.width.get() {
        let delta_y = translation.y - hit_point.y;
        if delta_y >= 0.0 && delta_y <= base.height.get() {
            return true;
        }
    }
    false
}

pub fn list_box_on_mouse_button<This: ListBox + ?Sized>(
    this: &This,
    mouse_event: &Rc<WindowEvent>,
) -> bool {
    let base = this.list_box_base();
    if !base.selectable.get()
        || mouse_event.r#type.get() == WindowEventType::Released
        || mouse_event.key.get() != KeyMap::KEY_BUTTON0
    {
        return false;
    }

    base.selected.set(base.mouse_over.get());
    if base.selected.get() >= base.count.get() {
        base.selected.set(-1);
    }
    let Some(parent) = this.window3_d_base().parent() else {
        return false;
    };

    if mouse_event.r#type.get() == WindowEventType::Pressed {
        parent.handle_command(WindowCommand::ItemClicked, None, base.selected.get());
        return true;
    }
    if mouse_event.r#type.get() == WindowEventType::DoubleClicked {
        parent.handle_command(WindowCommand::ItemDoubleClicked, None, base.selected.get());
        return true;
    }
    false
}

impl LinkTree<dyn Window3D> for ListBoxBase {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for ListBoxBase {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        list_box_delete(self)
    }
    fn hit_test(&self, mouse: Vector) -> bool {
        list_box_hit_test(self, mouse)
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        list_box_setup(self, parent, setup)
    }
    fn update(&self) {
        list_box_update(self)
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        list_box_on_mouse_button(self, mouse_event)
    }
    fn draw(&self) {
        list_box_draw(self)
    }
}

impl ListBox for ListBoxBase {
    fn list_box_base(&self) -> &ListBoxBase {
        self
    }
    fn list_box_rc(&self) -> Rc<dyn ListBox> {
        self.rc()
    }
}
