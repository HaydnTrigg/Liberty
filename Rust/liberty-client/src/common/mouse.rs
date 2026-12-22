use crate::ClientCensus;
use crate::ClientConfig;
use crate::ConfigOption;
use crate::PerformanceOptionsCallbackClass;
use crate::PerformanceOptionsCallbackClassBase;
use crate::common::CursorBlend;
use crate::common::DisplayManager;
use crate::common::FrameTiming;
use crate::common::LibraryTexture;
use crate::common::OpenGl;
use crate::common::PrimitiveMode;
use crate::common::ScopedTextureClamp;
use crate::common::Shape;
use crate::common::ShapeMap;
use crate::common::ShapeMapBase;
use crate::interface::KeyMap;
use crate::interface::KeyMapState;
use crate::interface::KeyMapStateBase;
use crate::interface::UserCommand;
use crate::screens::NeuroNet;
use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_game::ResourceFormat;
use liberty_game::common::CensusScope;
use liberty_game::common::CensusWriter;
use liberty_game::common::IniReaderExtensionsTrait;
use liberty_game::common::StringId;
use liberty_graphics::BlendFactor;
use liberty_graphics::CullMode;
use liberty_graphics::ScopedState;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use liberty_platform::VirtualKey;
use liberty_platform::WindowMessage;
use liberty_platform::eq_ignore_case;
use liberty_platform::input;
use liberty_platform::interop::Point;
use liberty_rendering::interop::RenderHost;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static MOUSE_POSITION: Cell<Point> = Cell::new(Default::default());
    static MOUSE_WHEEL: Cell<i32> = Cell::new(Default::default());
    static MOUSE_LEFT_DOWN: Cell<bool> = Cell::new(Default::default());
    static MOUSE_RIGHT_DOWN: Cell<bool> = Cell::new(Default::default());
    static MOUSE_MIDDLE_DOWN: Cell<bool> = Cell::new(Default::default());
    static MOUSE_IS_ENABLED: Cell<bool> = const { Cell::new(true) };
    static MOUSE_CURSORS_LOADED: Cell<bool> = Cell::new(Default::default());
    static MOUSE_CURRENT_CURSOR: RefCell<Option<Rc<MouseCursor>>> = RefCell::new(Default::default());
    static MOUSE_DEFAULT_CURSOR_NAME: RefCell<String> = RefCell::new("".to_string());
    static MOUSE_CURSORS: RefCell<Vec<Rc<MouseCursor>>> = RefCell::new(Default::default());
    static MOUSE_CURSOR_SHAPES: Rc<dyn ShapeMap> = Mouse::initial_cursor_shapes();
    static MOUSE_MOUSE_EVENT_BUTTON_KEYS: RefCell<Vec<VirtualKey>> = RefCell::new(vec![
        KeyMap::KEY_BUTTON0,
        KeyMap::KEY_BUTTON1,
        KeyMap::KEY_BUTTON2,
        KeyMap::KEY_BUTTON3,
        KeyMap::KEY_BUTTON4,
        KeyMap::KEY_BUTTON5,
        KeyMap::KEY_BUTTON6,
        KeyMap::KEY_BUTTON7,
        KeyMap::KEY_WHEEL,
    ]);
}

pub struct Mouse;

impl Mouse {
    pub fn position() -> Point {
        MOUSE_POSITION.with(Cell::get)
    }
    pub fn set_position(value: Point) {
        MOUSE_POSITION.with(|cell| cell.set(value));
    }
    pub fn wheel() -> i32 {
        MOUSE_WHEEL.with(Cell::get)
    }
    pub fn set_wheel(value: i32) {
        MOUSE_WHEEL.with(|cell| cell.set(value));
    }
    pub fn left_down() -> bool {
        MOUSE_LEFT_DOWN.with(Cell::get)
    }
    pub fn set_left_down(value: bool) {
        MOUSE_LEFT_DOWN.with(|cell| cell.set(value));
    }
    pub fn right_down() -> bool {
        MOUSE_RIGHT_DOWN.with(Cell::get)
    }
    pub fn set_right_down(value: bool) {
        MOUSE_RIGHT_DOWN.with(|cell| cell.set(value));
    }
    pub fn middle_down() -> bool {
        MOUSE_MIDDLE_DOWN.with(Cell::get)
    }
    pub fn set_middle_down(value: bool) {
        MOUSE_MIDDLE_DOWN.with(|cell| cell.set(value));
    }
    pub const MAX_CURSORS: u32 = 20;
    pub fn cursors_loaded() -> bool {
        MOUSE_CURSORS_LOADED.with(Cell::get)
    }
    pub fn set_cursors_loaded(value: bool) {
        MOUSE_CURSORS_LOADED.with(|cell| cell.set(value));
    }
    pub fn with_current_cursor<R>(f: impl FnOnce(&RefCell<Option<Rc<MouseCursor>>>) -> R) -> R {
        MOUSE_CURRENT_CURSOR.with(f)
    }
    pub fn with_default_cursor_name<R>(f: impl FnOnce(&RefCell<String>) -> R) -> R {
        MOUSE_DEFAULT_CURSOR_NAME.with(f)
    }
    pub fn with_cursors<R>(f: impl FnOnce(&RefCell<Vec<Rc<MouseCursor>>>) -> R) -> R {
        MOUSE_CURSORS.with(f)
    }
    fn initial_cursor_shapes() -> Rc<dyn ShapeMap> {
        ShapeMapBase::new_rc()
    }
    pub fn cursor_shapes() -> Rc<dyn ShapeMap> {
        MOUSE_CURSOR_SHAPES.with(Clone::clone)
    }
    pub fn is_arrow_cursor() -> bool {
        Mouse::with_current_cursor(|cursor| {
            cursor
                .borrow()
                .as_ref()
                .is_some_and(|cursor| eq_ignore_case(&cursor.name.borrow(), "Arrow"))
        })
    }
    pub fn set_cursor(name: Option<&str>, remember: bool) {
        if remember {
            Mouse::with_default_cursor_name(|default| {
                *default.borrow_mut() = name.unwrap_or("").to_string()
            });
        }

        if !Mouse::cursors_loaded() {
            return;
        }

        let current = Mouse::with_current_cursor(|cursor| cursor.borrow().clone());
        if current.as_ref().is_some_and(|current| {
            name.is_some_and(|name| eq_ignore_case(&current.name.borrow(), name))
        }) {
            return;
        }

        let cursor = Mouse::find_cursor(name);
        if cursor.is_none()
            && name.is_some_and(|name| !name.is_empty() && !eq_ignore_case(name, "DEFAULT"))
        {
            Log::warning(&format!("missing cursor ({})", name.unwrap_or("")));
        }

        let changed = match (cursor.as_ref(), current.as_ref()) {
            (Some(cursor), Some(current)) => !Rc::ptr_eq(cursor, current),
            (None, None) => false,
            _ => true,
        };
        if changed {
            Mouse::with_current_cursor(|current| *current.borrow_mut() = cursor.clone());
            if let Some(cursor) = cursor.as_ref()
                && cursor.frame_count.get() > 0
            {
                cursor.shown_frame.set(0);
            }
        }
    }
    pub fn load_cursors() {
        Mouse::cursor_shapes().load("mouse.ini");
        Mouse::read_cursors("mouse.ini");
        Mouse::set_cursors_loaded(true);
        Mouse::set_cursor(Some("DEFAULT"), false);
    }
    pub fn shutdown() {
        Mouse::with_current_cursor(|cursor| *cursor.borrow_mut() = None);
        Mouse::with_cursors(|cursors| cursors.borrow_mut().clear());
        Mouse::cursor_shapes().unload();
        Mouse::set_cursors_loaded(false);
    }
    pub fn handle_events() {
        let mut event = input::MouseEvent::default();
        while input::Mouse::next_event(&mut event) {
            if event.moved {
                let mouse_event = MouseMouseEvent::new();
                mouse_event.moved.set(true);
                Mouse::handle_event(&mouse_event);
            } else {
                Mouse::handle_event(&MouseMouseEvent::new_button_pressed_double_click(
                    event.button,
                    event.pressed,
                    event.double_click,
                ));
            }
        }
    }
    pub fn update() {
        if !Mouse::cursors_loaded() {
            return;
        }

        let state = input::Mouse::update();
        Mouse::set_position(Point {
            x: state.x,
            y: state.y,
        });
        Mouse::set_wheel(state.wheel);
        Mouse::set_left_down(state.left_down);
        Mouse::set_right_down(state.right_down);
        Mouse::set_middle_down(state.middle_down);

        if !Mouse::is_enabled() {
            return;
        }

        let current = Mouse::with_current_cursor(|cursor| cursor.borrow().clone());
        if let Some(current) = current.as_ref() {
            current.update(&Mouse::cursor_shapes(), FrameTiming::total_time() as f32);
        }

        if !ClientConfig::is_option_on(ConfigOption::Interface)
            || !ClientConfig::is_option_on(ConfigOption::DrawMouse)
        {
            return;
        }

        let Some(cursor) = current else {
            return;
        };

        let Some(shape) = cursor.shape.borrow().clone() else {
            return;
        };

        let mut viewport = [0; 4];
        OpenGl::get_viewport(&mut viewport);
        OpenGl::set_viewport_to_camera(None);
        OpenGl::ortho_screen();
        let pipeline = RenderHost::pipeline();
        let depth_enable_state = ScopedState::new(&pipeline, |states| &mut states.z_enable, false);
        let cull_mode_state =
            ScopedState::new(&pipeline, |states| &mut states.cull_mode, CullMode::None);
        let alpha_test_state =
            ScopedState::new(&pipeline, |states| &mut states.alpha_test_enable, false);
        OpenGl::bind_texture(shape.get_pipeline_handle(0));

        let clamp = ScopedTextureClamp::new();

        OpenGl::color4ubv(&[
            cursor.red.get(),
            cursor.green.get(),
            cursor.blue.get(),
            cursor.alpha.get(),
        ]);

        let mut source_blend = BlendFactor::One;
        let mut destination_blend = BlendFactor::Zero;
        match cursor.blend.get() {
            CursorBlend::Additive => {
                source_blend = BlendFactor::One;
                destination_blend = BlendFactor::One;
            }
            CursorBlend::InverseColor => {
                source_blend = BlendFactor::One;
                destination_blend = BlendFactor::InverseSourceColor;
            }
            CursorBlend::AlphaAdditive => {
                source_blend = BlendFactor::SourceAlpha;
                destination_blend = BlendFactor::One;
            }
            CursorBlend::Alpha => {
                source_blend = BlendFactor::SourceAlpha;
                destination_blend = BlendFactor::InverseSourceAlpha;
            }
            CursorBlend::AlphaInverseColor => {
                source_blend = BlendFactor::SourceAlpha;
                destination_blend = BlendFactor::InverseSourceColor;
            }
            _ => {}
        }

        let source_blend_state =
            ScopedState::new(&pipeline, |states| &mut states.source_blend, source_blend);
        let destination_blend_state = ScopedState::new(
            &pipeline,
            |states| &mut states.destination_blend,
            destination_blend,
        );
        let alpha_blend_state = ScopedState::new(
            &pipeline,
            |states| &mut states.alpha_blend_enable,
            cursor.blend.get() != CursorBlend::None,
        );

        let mut corners = [0.0f32; 8];
        let position = Mouse::position();
        if cursor.get_corners(&mut corners, position.x, position.y) {
            OpenGl::begin(PrimitiveMode::Quads);
            OpenGl::tex_coord2f(shape.u0.get(), shape.v0.get());
            OpenGl::vertex3f(corners[0], corners[1], 0.0);
            OpenGl::tex_coord2f(shape.u1.get(), shape.v0.get());
            OpenGl::vertex3f(corners[2], corners[3], 0.0);
            OpenGl::tex_coord2f(shape.u1.get(), shape.v1.get());
            OpenGl::vertex3f(corners[4], corners[5], 0.0);
            OpenGl::tex_coord2f(shape.u0.get(), shape.v1.get());
            OpenGl::vertex3f(corners[6], corners[7], 0.0);
            OpenGl::end();
        }

        drop(alpha_blend_state);
        drop(destination_blend_state);
        drop(source_blend_state);
        clamp.dispose();
        drop(alpha_test_state);
        drop(cull_mode_state);
        drop(depth_enable_state);
        OpenGl::set_viewport(viewport[0], viewport[1], viewport[2], viewport[3]);
    }
    pub fn set_window_active(active: bool, width: i32, height: i32, fullscreen: bool) {
        input::Mouse::set_move_width(DisplayManager::layout_width());
        input::Mouse::set_area(active, width, height, fullscreen);
    }
    pub fn census_cursors(census: &Rc<CensusWriter>) {
        census.section(Some("client.cursor"));
        census.flag(Some("cursor.loaded"), Mouse::cursors_loaded());
        ClientCensus::write_shape_map(census, "cursor.shape", &Mouse::cursor_shapes());
        let cursors = Mouse::with_cursors(|cursors| cursors.borrow().clone());
        for (cursor_index, cursor) in cursors.iter().enumerate() {
            let scope = CensusScope::new(census.clone(), &format!("cursor[{cursor_index}]"));
            census.text(Some("nickname"), Some(&cursor.name.borrow()));
            census.text(Some("shape"), Some(&cursor.shape_name.borrow()));
            census.real(Some("hotspot.x"), cursor.hotspot_x.get());
            census.real(Some("hotspot.y"), cursor.hotspot_y.get());
            census.integer(Some("color.r"), i64::from(cursor.red.get()));
            census.integer(Some("color.g"), i64::from(cursor.green.get()));
            census.integer(Some("color.b"), i64::from(cursor.blue.get()));
            census.integer(Some("color.a"), i64::from(cursor.alpha.get()));
            census.integer(Some("blend"), i64::from(cursor.blend.get().0));
            census.real(Some("scale"), cursor.scale.get());
            census.real(Some("angle"), cursor.angle.get());
            census.real(Some("spin"), cursor.spin.get());
            census.text(Some("anim"), Some(&cursor.animation_name.borrow()));
            census.integer(Some("anim.frames"), i64::from(cursor.frame_count.get()));
            census.real(Some("anim.fps"), cursor.frames_per_second.get());
            scope.dispose();
        }
        let count_scope = CensusScope::new(census.clone(), "cursor");
        census.integer(Some("count"), cursors.len() as i64);
        count_scope.dispose();
    }
    pub fn is_enabled() -> bool {
        MOUSE_IS_ENABLED.with(Cell::get)
    }
    pub fn set_is_enabled(value: bool) {
        MOUSE_IS_ENABLED.with(|cell| cell.set(value));
    }
    pub fn find_cursor(name: Option<&str>) -> Option<Rc<MouseCursor>> {
        let name = name?;

        let mut wanted_name = name.to_string();
        if eq_ignore_case(name, "DEFAULT") {
            wanted_name = Mouse::with_default_cursor_name(|default| default.borrow().clone());
        }

        let cursors = Mouse::with_cursors(|cursors| cursors.borrow().clone());
        cursors
            .into_iter()
            .find(|cursor| eq_ignore_case(&cursor.name.borrow(), &wanted_name))
    }
    pub fn add_cursor(name: Option<&str>) -> Option<Rc<MouseCursor>> {
        if Mouse::with_cursors(|cursors| cursors.borrow().len()) as u32 >= Mouse::MAX_CURSORS {
            Log::warning(&format!("too many cursors, {} skipped", name.unwrap_or("")));
            return None;
        }

        let cursor = MouseCursor::new();
        *cursor.name.borrow_mut() = name.unwrap_or("").to_string();
        Mouse::with_cursors(|cursors| cursors.borrow_mut().push(cursor.clone()));
        Some(cursor)
    }
    pub fn read_cursors(file: &str) {
        let path = DataFolder::path(file);

        let mut ini = IniReader::new();
        if !ini.open(&path) {
            return;
        }

        while ini.read_header() {
            if !ini.is_header("Cursor") {
                continue;
            }

            let mut cursor: Option<Rc<MouseCursor>> = None;
            while ini.read_value() {
                if ini.is_value("nickname") {
                    cursor = Mouse::add_cursor(Some(&ini.get_string(0)));
                    break;
                }
            }

            let Some(cursor) = cursor else {
                continue;
            };

            while ini.read_value() {
                if ini.is_value("shape") {
                    *cursor.shape_name.borrow_mut() = ini.get_string(0);
                } else if ini.is_value("hotspot") {
                    cursor.hotspot_x.set(ini.get_number(0) as f32);
                    cursor.hotspot_y.set(ini.get_number(1) as f32);
                } else if ini.is_value("blend") {
                    cursor.blend.set(CursorBlend(FloatConversion::double_to_int(
                        ini.get_number(0),
                    )));
                } else if ini.is_value("color") {
                    let red = FloatConversion::double_to_int(ini.get_number(0));
                    let green = FloatConversion::double_to_int(ini.get_number(1));
                    let blue = FloatConversion::double_to_int(ini.get_number(2));
                    let mut alpha = FloatConversion::double_to_int(ini.get_number(3));
                    if alpha == 0 {
                        alpha = 255;
                    }

                    cursor.set_color(red, green, blue, alpha);
                } else if ini.is_value("anim") {
                    *cursor.animation_name.borrow_mut() = ini.get_string(0);
                    cursor
                        .frame_count
                        .set(FloatConversion::double_to_int(ini.get_number(1)) as u32);
                    cursor.frames_per_second.set(ini.get_number(2) as f32);
                } else if ini.is_value("angle") {
                    cursor.angle.set(ini.get_number(0) as f32);
                } else if ini.is_value("spin") {
                    cursor.spin.set(ini.get_number(0) as f32);
                } else if ini.is_value("scale") {
                    cursor.scale.set(ini.get_number(0) as f32);
                }
            }
        }
    }
    pub fn handle_event(event: &Rc<MouseMouseEvent>) {
        if event.moved.get() {
            KeyMap::send_event(UserCommand::Move, false);
        } else if event.base.key.get() != VirtualKey::None
            && !KeyMap::mouse_event(&(event.clone() as Rc<dyn KeyMapState>))
            && event.button == 0
            && event.base.down.get()
        {
            NeuroNet::on_click(WindowMessage::LeftButtonDown);
        }
    }
}

#[derive(Default)]
pub struct MouseMouseSpeedOption {
    pub this: Weak<Self>,
    pub base: PerformanceOptionsCallbackClassBase,
}

impl MouseMouseSpeedOption {
    pub fn new() -> Rc<Self> {
        let base = PerformanceOptionsCallbackClassBase::new(Some("mouse_speed".to_string()), None);
        base.name_text_id.set(StringId(1501));
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl PerformanceOptionsCallbackClass for MouseMouseSpeedOption {
    fn performance_options_callback_class_base(&self) -> &PerformanceOptionsCallbackClassBase {
        &self.base
    }
    fn performance_options_callback_class_rc(&self) -> Rc<dyn PerformanceOptionsCallbackClass> {
        self.rc()
    }
    fn apply(&self, value: f32) {
        let speed = value.clamp(0.0, 1.0);

        input::Mouse::set_speed(speed * 1.75 + 0.25);
    }
}

#[derive(Default)]
pub struct MouseCursor {
    pub this: Weak<Self>,
    pub name: RefCell<String>,
    pub shape: RefCell<Option<Rc<Shape>>>,
    pub shape_name: RefCell<String>,
    pub hotspot_x: Cell<f32>,
    pub hotspot_y: Cell<f32>,
    pub red: Cell<u8>,
    pub green: Cell<u8>,
    pub blue: Cell<u8>,
    pub alpha: Cell<u8>,
    pub blend: Cell<CursorBlend>,
    pub scale: Cell<f32>,
    pub angle: Cell<f32>,
    pub spin: Cell<f32>,
    pub frame_count: Cell<u32>,
    pub shown_frame: Cell<u32>,
    pub frames_per_second: Cell<f32>,
    pub animation_name: RefCell<String>,
}

impl MouseCursor {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            name: RefCell::new("".to_string()),
            shape: RefCell::new(Default::default()),
            shape_name: RefCell::new("".to_string()),
            hotspot_x: Cell::new(Default::default()),
            hotspot_y: Cell::new(Default::default()),
            red: Cell::new(255),
            green: Cell::new(255),
            blue: Cell::new(255),
            alpha: Cell::new(255),
            blend: Cell::new(CursorBlend::Additive),
            scale: Cell::new(1.0),
            angle: Cell::new(Default::default()),
            spin: Cell::new(Default::default()),
            frame_count: Cell::new(Default::default()),
            shown_frame: Cell::new(Default::default()),
            frames_per_second: Cell::new(Default::default()),
            animation_name: RefCell::new("".to_string()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_color(&self, red: i32, green: i32, blue: i32, alpha: i32) {
        self.red.set(MouseCursor::clamp_component(red));
        self.green.set(MouseCursor::clamp_component(green));
        self.blue.set(MouseCursor::clamp_component(blue));
        self.alpha.set(MouseCursor::clamp_component(alpha));
    }
    pub fn clamp_component(value: i32) -> u8 {
        let value = value.clamp(0, 255);

        value as u8
    }
    pub fn get_corners(&self, corners: &mut [f32], screen_x: i32, screen_y: i32) -> bool {
        let screen_scale = DisplayManager::layout_width() as f32 / 800.0;
        let Some(shape) = self.shape.borrow().clone() else {
            Log::warning(&format!("missing shape ({})", self.name.borrow()));
            return false;
        };

        let width = shape.width.get() as f32;
        let height = shape.height.get() as f32;
        let sine = f64::from(self.angle.get()).sin() as f32 * self.scale.get() * screen_scale;
        let cosine = f64::from(self.angle.get()).cos() as f32 * self.scale.get() * screen_scale;
        let origin_x =
            screen_x as f32 - cosine * self.hotspot_x.get() + sine * self.hotspot_y.get();
        let origin_y =
            screen_y as f32 - sine * self.hotspot_x.get() - cosine * self.hotspot_y.get();

        corners[0] = origin_x;
        corners[1] = origin_y;
        corners[2] = origin_x + cosine * width;
        corners[3] = origin_y + sine * width;
        corners[4] = origin_x + cosine * width - sine * height;
        corners[5] = origin_y + sine * width + cosine * height;
        corners[6] = origin_x - sine * height;
        corners[7] = origin_y + cosine * height;
        true
    }
    pub fn update(&self, shapes: &Rc<dyn ShapeMap>, time: f32) {
        if !self.animation_name.borrow().is_empty()
            && (self.frame_count.get() > 1 || self.shape_name.borrow().is_empty())
        {
            if self.frames_per_second.get() != 0.0 && self.frame_count.get() != 0 {
                self.shown_frame.set(
                    (FloatConversion::float_to_int(time * self.frames_per_second.get()) as u32)
                        % self.frame_count.get(),
                );
            }

            let name = ResourceFormat::format(
                &self.animation_name.borrow(),
                &[self.shown_frame.get().into()],
            );
            *self.shape_name.borrow_mut() = name;
            *self.shape.borrow_mut() = None;
        }

        if self.shape.borrow().is_none() {
            let name = self.shape_name.borrow().clone();
            let shape = shapes.find_shape(Some(&name));
            *self.shape.borrow_mut() = shape.clone();
            if shape.is_none() {
                Log::warning(&format!("missing cursor shape ({name})"));
            }
        }

        if self.spin.get() != 0.0 {
            self.angle.set(time * self.spin.get());
        }
    }
}

#[derive(Default)]
pub struct MouseMouseEvent {
    pub this: Weak<Self>,
    pub base: KeyMapStateBase,
    pub moved: Cell<bool>,
    pub button: i32,
}

impl MouseMouseEvent {
    fn with_button_keys<R>(f: impl FnOnce(&RefCell<Vec<VirtualKey>>) -> R) -> R {
        MOUSE_MOUSE_EVENT_BUTTON_KEYS.with(f)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: KeyMapStateBase::new(),
            moved: Cell::new(Default::default()),
            button: Default::default(),
        })
    }
    pub fn new_button_pressed_double_click(
        button: i32,
        pressed: bool,
        double_click: bool,
    ) -> Rc<Self> {
        let base = KeyMapStateBase::new();
        if (button as u32) >= 9 {
            base.key.set(VirtualKey::None);
        } else {
            base.key.set(MouseMouseEvent::with_button_keys(|keys| {
                keys.borrow()[button as usize]
            }));
            base.down.set(pressed);
            base.repeat.set(false);
            base.double_click.set(double_click);
        }
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            moved: Cell::new(false),
            button,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl KeyMapState for MouseMouseEvent {
    fn key_map_state_base(&self) -> &KeyMapStateBase {
        &self.base
    }
    fn key_map_state_rc(&self) -> Rc<dyn KeyMapState> {
        self.rc()
    }
}
