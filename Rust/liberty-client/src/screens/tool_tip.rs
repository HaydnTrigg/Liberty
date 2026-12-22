use crate::ClientConfig;
use crate::ConfigOption;
use crate::PerformanceOptions;
use crate::common::Font;
use crate::common::GlCapability;
use crate::common::Letterbox;
use crate::common::Mouse;
use crate::common::OpenGl;
use crate::common::PrimitiveMode;
use crate::common::ResourceStrings;
use crate::common::Rgba;
use crate::common::TextAlignment;
use crate::common::TextBox;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceColors;
use crate::interface::KeyBinding;
use crate::interface::KeyMap;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::MouseRay;
use crate::interface::TextWindow;
use crate::interface::TextWindowBase;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowManager;
use crate::interface::text_window_delete;
use crate::interface::text_window_setup;
use crate::screens::NeuroNet;
use crate::screens::Rollover;
use crate::screens::ToolTipInfo;
use crate::screens::current;
use crate::screens::same_object;
use liberty_engine::mathematics::Vector;
use liberty_platform::VirtualKey;
use liberty_platform::interop::Point;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static TOOL_TIP_WINDOW: RefCell<Option<Rc<ToolTip>>> = RefCell::new(Default::default());

    static TOOL_TIP_LAST_MOUSE_POSITION: Cell<Point> = Cell::new(Default::default());
}

pub(crate) fn draw_popup(window: &TextWindowBase, text_width: f32, align: TextAlignment) {
    OpenGl::depth_mask(false);
    OpenGl::disable(GlCapability::DepthTest);
    OpenGl::disable(GlCapability::CullFace);
    let translation = window.base.transform.get().translation;
    window.text.set_size(text_width, translation.z);
    let text_size = window.text.get_size();
    window.width.set(text_size.width as f32);
    window.height.set(text_size.height as f32);
    let screen_position = Font::to_screen(translation);
    ToolTip::draw_box(
        screen_position.x.floor(),
        screen_position.y.floor(),
        window.width.get() + 3.0,
        window.height.get() + 2.0,
        window.back_color.get(),
    );
    Font::set_color(window.color.get());
    let text_box = TextBox::new();
    text_box.x.set(screen_position.x + 1.0);
    text_box.y.set(screen_position.y);
    text_box.width.set(window.width.get());
    text_box.height.set(window.height.get());
    text_box.horizontal_align.set(align);
    text_box.vertical_align.set(TextAlignment::Near);
    text_box.draw_text(Some(&window.text), 0.0, 0.0);
    OpenGl::enable(GlCapability::DepthTest);
    OpenGl::depth_mask(true);
}

pub struct ToolTip {
    pub this: Weak<Self>,
    pub base: TextWindowBase,
    pub shown_tip: Rc<ToolTipInfo>,
    pub was_shown: Cell<bool>,
    pub dismissed: Cell<bool>,
    pub instant_show_time_left: Cell<f32>,
    pub hover_time: Cell<f32>,
    pub requested: Cell<bool>,
}

impl ToolTip {
    pub fn with_window<R>(f: impl FnOnce(&RefCell<Option<Rc<ToolTip>>>) -> R) -> R {
        TOOL_TIP_WINDOW.with(f)
    }
    pub const BACK_COLOR: Rgba = Rgba {
        r: 0x43,
        g: 0x61,
        b: 0x70,
        a: 0xFF,
    };
    pub const TEXT_COLOR: Rgba = Rgba {
        r: 0xB9,
        g: 0xF7,
        b: 0xFF,
        a: 0xFF,
    };
    pub const TEXT_WIDTH: f32 = 0.35;
    pub const SHOW_DELAY: f32 = 0.25;
    pub const LINE_HEIGHT: f32 = -42.0;
    pub fn last_mouse_position() -> Point {
        TOOL_TIP_LAST_MOUSE_POSITION.with(Cell::get)
    }
    pub fn set_last_mouse_position(value: Point) {
        TOOL_TIP_LAST_MOUSE_POSITION.with(|cell| cell.set(value));
    }
    pub fn new() -> Rc<Self> {
        let window = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TextWindowBase::new(),
            shown_tip: ToolTipInfo::new(),
            was_shown: Cell::new(false),
            dismissed: Cell::new(false),
            instant_show_time_left: Cell::new(0.0),
            hover_time: Cell::new(0.0),
            requested: Cell::new(false),
        });
        window.initialize_default();
        window.window3_d_base().visible.set(false);
        Self::with_window(|cell| *cell.borrow_mut() = Some(window.clone()));
        window
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn is_shown_tip(&self, tip: &Rc<ToolTipInfo>) -> bool {
        let shown = &self.shown_tip;
        if shown.id.get() != tip.id.get() || shown.has_position.get() != tip.has_position.get() {
            return false;
        }
        !shown.has_position.get()
            || (shown.position.get().x == tip.position.get().x
                && shown.position.get().y == tip.position.get().y)
    }
    pub fn hide_tip(&self) {
        self.window3_d_base().visible.set(false);
        self.dismissed.set(false);
    }
    pub fn initialize_default(&self) {
        self.window3_d_base().z_order.set(10);
        self.instant_show_time_left.set(0.0);
        self.hover_time.set(0.0);
        self.was_shown.set(false);
        self.dismissed.set(false);
        self.requested.set(false);
        self.base.text.set_font(Font::find_font(Some("ToolTip")));
        self.base.text.set_wrap(true);
    }
    pub fn set_tip(&self, tip: &Rc<ToolTipInfo>) {
        self.shown_tip.id.set(tip.id.get());
        self.shown_tip.text_id.set(tip.text_id.get());
        self.shown_tip.position.set(tip.position.get());
        self.shown_tip.offset.set(tip.offset.get());
        self.shown_tip.has_position.set(tip.has_position.get());
        self.base.back_color.set(Self::BACK_COLOR);
        self.base.color.set(Self::TEXT_COLOR);
        self.base.size.set(TextWindowBase::POPUP_TEXT_SIZE);
        let mut tip_text = current(&tip.text.value)
            .unwrap_or_else(|| ResourceStrings::load(self.shown_tip.text_id.get(), 128));
        if tip_text == " " {
            self.hide_tip();
            return;
        }
        let binding = KeyBinding::new();
        if tip.command.get() != UserCommand::None
            && KeyMap::find_binding(tip.command.get(), &binding)
            && binding.key.get() != VirtualKey::None
        {
            let mut name = String::new();
            KeyMap::get_key_name(&binding, &mut name, 256);
            tip_text.push_str(" (");
            tip_text.push_str(&name);
            tip_text.push(')');
        }
        self.set_text(Some(&tip_text));
        self.place_tool_tip_info(tip);
    }
    pub fn place_tool_tip_info(&self, tip: &Rc<ToolTipInfo>) {
        WindowManager::anchored(&self.window3_d_rc(), || self.place_tool_tip(tip));
    }
    fn place_tool_tip(&self, tip: &Rc<ToolTipInfo>) {
        let camera = WindowManager::camera();
        let pane = camera.pane();
        let mut top_left = MouseRay::screen_to_world(&camera, pane.left as f32, pane.top as f32);
        let mut bottom_right = MouseRay::pixel_to_world(&camera, pane.right, pane.bottom);
        let mut position = WindowManager::mouse_position();
        position = position * (-1.0 / position.z);
        top_left = top_left * (-1.0 / top_left.z);
        bottom_right = bottom_right * (-1.0 / bottom_right.z);
        if tip.has_position.get() {
            position = tip.position.get();
            position.x -= tip.offset.get().x;
            position.y -= tip.offset.get().y;
            position = position * (-1.0 / position.z);
            position.x += 0.004;
            position.y -= 0.03;
        }
        self.base.text.set_size(
            Self::TEXT_WIDTH,
            self.window3_d_base().transform.get().translation.z,
        );
        let pixels = self.base.text.get_size().width.wrapping_add(4);
        let tip_width = pixels as f32 / (camera.horizontal_projection_constant() * camera.z_near());
        if position.x + tip_width > bottom_right.x {
            position.x = bottom_right.x - tip_width;
        }
        if position.x < top_left.x {
            position.x = top_left.x + 0.004;
        }
        let text_height = Self::LINE_HEIGHT * self.base.size.get();
        if position.y + text_height < bottom_right.y {
            position.y -= text_height * 1.5;
        }
        self.move_to(position);
    }
    pub fn tick(&self, delta_time: f64) {
        if !self.requested.get() {
            self.hide_tip();
        }
        self.requested.set(false);
        if !Mouse::is_enabled() {
            self.hide_tip();
            return;
        }
        let base = self.window3_d_base();
        if !base.visible.get() {
            base.active.set(false);
            if self.instant_show_time_left.get() > 0.0 {
                self.instant_show_time_left
                    .set(self.instant_show_time_left.get() - delta_time as f32);
                if self.instant_show_time_left.get() < 0.0 {
                    self.instant_show_time_left.set(0.0);
                }
            }
        } else {
            self.instant_show_time_left.set(Self::SHOW_DELAY);
        }
        self.was_shown.set(base.visible.get());
        base.visible.set(false);
        if Self::last_mouse_position() == Mouse::position() {
            self.hover_time
                .set(self.hover_time.get() + delta_time as f32);
        } else {
            Self::set_last_mouse_position(Mouse::position());
            self.hover_time.set(0.0);
        }
        if Mouse::left_down() || Mouse::right_down() {
            self.dismissed.set(true);
        }
    }
    pub fn request(&self, tip: &Rc<ToolTipInfo>) {
        self.requested.set(true);
        if !Mouse::is_enabled() {
            self.hide_tip();
            return;
        }
        Rollover::request_tip(tip);
        if (PerformanceOptions::require_callback("enable_tooltips")
            .performance_options_callback_class_base()
            .applied
            .get() as f64)
            < 0.999
        {
            return;
        }
        if self.dismissed.get() && self.is_shown_tip(tip) {
            self.window3_d_base().visible.set(false);
            return;
        }
        if self.dismissed.get() {
            self.dismissed.set(false);
            self.instant_show_time_left.set(0.0);
            self.hover_time.set(0.0);
        }
        if self.is_shown_tip(tip) && self.was_shown.get() {
            self.show();
            return;
        }
        if self.instant_show_time_left.get() > 0.0 || self.hover_time.get() >= Self::SHOW_DELAY {
            self.set_tip(tip);
            self.show();
        }
    }
    pub fn draw_box(left: f32, top: f32, width: f32, height: f32, color: Rgba) {
        let outline = |mode: PrimitiveMode| {
            OpenGl::begin(mode);
            OpenGl::vertex3f(left, top, 0.0);
            OpenGl::vertex3f(left + width, top, 0.0);
            OpenGl::vertex3f(left + width, top + height, 0.0);
            OpenGl::vertex3f(left, top + height, 0.0);
            OpenGl::end();
        };
        OpenGl::push_projection();
        OpenGl::ortho_screen();
        OpenGl::color4ubv(&[color.r, color.g, color.b, color.a]);
        OpenGl::disable(GlCapability::Texture2D);
        outline(PrimitiveMode::Quads);
        let edge = InterfaceColors::light_blue_alpha();
        OpenGl::color4ubv(&[edge.r, edge.g, edge.b, edge.a]);
        outline(PrimitiveMode::LineLoop);
        OpenGl::pop_projection();
    }
    pub fn update_f64(delta_time: f64) {
        if let Some(window) = Self::with_window(current) {
            window.tick(delta_time);
        }
    }
    pub fn is_requested() -> bool {
        Self::with_window(current).is_some_and(|window| window.requested.get())
    }
    pub fn get_shown_tip(tip: &Rc<ToolTipInfo>) -> bool {
        let Some(window) = Self::with_window(current) else {
            return false;
        };
        tip.id.set(window.shown_tip.id.get());
        tip.text_id.set(window.shown_tip.text_id.get());
        tip.position.set(window.shown_tip.position.get());
        tip.offset.set(window.shown_tip.offset.get());
        tip.has_position.set(window.shown_tip.has_position.get());
        true
    }
    pub fn request_tip(tip: &Rc<ToolTipInfo>) {
        if let Some(window) = Self::with_window(current) {
            window.request(tip);
        }
    }
    pub fn hide_window() {
        if let Some(window) = Self::with_window(current) {
            window.hide_tip();
        }
    }
}

impl LinkTree<dyn Window3D> for ToolTip {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for ToolTip {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        if same_object(Self::with_window(current).as_ref(), Some(&self.rc())) {
            Self::with_window(|cell| *cell.borrow_mut() = None);
        }
        self.shown_tip.delete();
        text_window_delete(self);
    }
    fn hit_test(&self, _mouse: Vector) -> bool {
        false
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        text_window_setup(self, parent, setup);
        self.window3_d_base().visible.set(false);
        self.window3_d_base().layer.set(NeuroNet::TOP_LAYER);
        true
    }
    fn on_close(&self) {
        crate::interface::text_window_on_close(self)
    }
    fn draw(&self) {
        if !ClientConfig::is_option_on(ConfigOption::Interface)
            || !ClientConfig::is_option_on(ConfigOption::DrawTextControls)
            || !self.window3_d_base().visible.get()
            || Letterbox::is_on()
        {
            return;
        }
        NeuroNet::flush_controls();
        draw_popup(&self.base, Self::TEXT_WIDTH, TextAlignment::Center);
    }
}

impl TextWindow for ToolTip {
    fn text_window_base(&self) -> &TextWindowBase {
        &self.base
    }
    fn text_window_rc(&self) -> Rc<dyn TextWindow> {
        self.rc()
    }
}
