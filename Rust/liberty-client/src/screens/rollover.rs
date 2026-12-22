use crate::ClientConfig;
use crate::ClientMain;
use crate::ConfigOption;
use crate::PerformanceOptions;
use crate::common::Font;
use crate::common::Letterbox;
use crate::common::Mouse;
use crate::common::ResourceStrings;
use crate::common::Rgba;
use crate::common::TextAlignment;
use crate::interface::Anchor;
use crate::interface::IWindowSetup;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::TextWindow;
use crate::interface::TextWindowBase;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::text_window_delete;
use crate::interface::text_window_setup;
use crate::screens::KnowledgeMap;
use crate::screens::NeuroNet;
use crate::screens::ToolTipInfo;
use crate::screens::current;
use crate::screens::draw_popup;
use crate::screens::same_object;
use crate::screens::write_neuro_net_text;
use liberty_engine::mathematics::Vector;
use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_game::common::CensusWriter;
use liberty_game::common::StringId;
use liberty_platform::FloatConversion;
use liberty_platform::interop::Point;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static ROLLOVER_WINDOW: RefCell<Option<Rc<Rollover>>> = RefCell::new(Default::default());

    static ROLLOVER_LAST_MOUSE_POSITION: Cell<Point> = Cell::new(Default::default());
}

pub struct Rollover {
    pub this: Weak<Self>,
    pub base: TextWindowBase,
    pub shown_tip: Rc<ToolTipInfo>,
    pub rollover_table: RefCell<BTreeMap<StringId, StringId>>,
    pub show_time_left: Cell<f32>,
    pub position: Cell<Vector>,
    pub was_shown: Cell<bool>,
    pub quick_show_time_left: Cell<f32>,
    pub hover_time: Cell<f32>,
    pub position_x: Cell<f32>,
}

impl Rollover {
    pub fn with_window<R>(f: impl FnOnce(&RefCell<Option<Rc<Rollover>>>) -> R) -> R {
        ROLLOVER_WINDOW.with(f)
    }
    pub const BACK_COLOR: Rgba = Rgba {
        r: 0x43,
        g: 0x43,
        b: 0x43,
        a: 0xFF,
    };
    pub const TEXT_COLOR: Rgba = Rgba {
        r: 0x87,
        g: 0xC3,
        b: 0xE0,
        a: 0xFF,
    };
    pub const TEXT_WIDTH: f32 = 0.29;
    pub const TOP_Y: f32 = 0.385;
    pub const HOVER_TIME_TO_SHOW: f32 = 0.25;
    pub const QUICK_SHOW_TIME: f32 = 0.5;
    pub const INTRO_X: f32 = 0.2;
    pub fn last_mouse_position() -> Point {
        ROLLOVER_LAST_MOUSE_POSITION.with(Cell::get)
    }
    pub fn set_last_mouse_position(value: Point) {
        ROLLOVER_LAST_MOUSE_POSITION.with(|cell| cell.set(value));
    }
    pub fn new() -> Rc<Self> {
        let window = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TextWindowBase::new(),
            shown_tip: ToolTipInfo::new(),
            rollover_table: RefCell::new(BTreeMap::new()),
            show_time_left: Cell::new(0.0),
            position: Cell::new(Vector::default()),
            was_shown: Cell::new(false),
            quick_show_time_left: Cell::new(0.0),
            hover_time: Cell::new(0.0),
            position_x: Cell::new(0.0),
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
    pub fn initialize_default(&self) {
        self.window3_d_base().z_order.set(10);
        self.show_time_left.set(0.0);
        self.quick_show_time_left.set(0.0);
        self.hover_time.set(0.0);
        self.position_x.set(-0.51);
        self.was_shown.set(false);
        self.base.text.set_font(Font::find_font(Some("Rollover")));
        self.base.text.max_lines.set(4);
        self.base.text.set_wrap(true);
    }
    pub fn tick(&self, delta_time: f64) {
        let base = self.window3_d_base();
        if !Mouse::is_enabled() {
            base.visible.set(false);
            self.show_time_left.set(0.0);
            return;
        }
        if !base.visible.get() {
            base.active.set(false);
            if self.quick_show_time_left.get() > 0.0 {
                self.quick_show_time_left
                    .set(self.quick_show_time_left.get() - delta_time as f32);
                if self.quick_show_time_left.get() < 0.0 {
                    self.quick_show_time_left.set(0.0);
                }
            }
        } else {
            self.quick_show_time_left.set(Self::QUICK_SHOW_TIME);
        }
        self.was_shown.set(base.visible.get());
        if Self::last_mouse_position() == Mouse::position() {
            self.hover_time
                .set(self.hover_time.get() + delta_time as f32);
        } else {
            Self::set_last_mouse_position(Mouse::position());
            self.hover_time.set(0.0);
        }
        if self.show_time_left.get() > 0.0 {
            self.show_time_left
                .set(self.show_time_left.get() - delta_time as f32);
            if self.show_time_left.get() <= 0.0 {
                self.show_time_left.set(0.0);
                base.visible.set(false);
            }
        } else {
            base.visible.set(false);
        }
    }
    pub fn load(&self) {
        let path = DataFolder::path("interface\\Rollover.ini");
        let mut ini = IniReader::new();
        if !ini.open(&path) {
            return;
        }
        let mut table = self.rollover_table.borrow_mut();
        while ini.read_header() {
            if !ini.is_header("RolloverTable") {
                continue;
            }
            while ini.read_value() {
                if ini.is_value("map") {
                    let tip_ids = StringId(FloatConversion::float_to_int(ini.get_float(0)) as u32);
                    let rollover_ids =
                        StringId(FloatConversion::float_to_int(ini.get_float(1)) as u32);
                    table.entry(tip_ids).or_insert(rollover_ids);
                }
            }
        }
    }
    pub fn request(&self, tip: &Rc<ToolTipInfo>) {
        if !Self::can_show(&self.rc(), tip) {
            return;
        }
        if self.show_time_left.get() > 0.0 {
            return;
        }
        let shown_before = self.shown_tip.id.get() == tip.id.get() && self.was_shown.get();
        if !(shown_before
            || self.quick_show_time_left.get() > 0.0
            || self.hover_time.get() >= Self::HOVER_TIME_TO_SHOW)
        {
            return;
        }
        let rollover_ids = self
            .rollover_table
            .borrow()
            .get(&tip.text_id.get())
            .copied();
        let Some(rollover_ids) = rollover_ids else {
            return;
        };
        let base = self.window3_d_base();
        base.active.set(true);
        if self.shown_tip.id.get() == tip.id.get() {
            base.visible.set(true);
            return;
        }
        let rollover = ToolTipInfo::new();
        rollover.text_id.set(rollover_ids);
        rollover.id.set(tip.id.get());
        rollover.text.copy_from(&tip.text);
        Self::place_at_top(&self.rc());
        self.show_text_of(&rollover);
        rollover.dispose();
    }
    fn show_placed(&self, tip: &Rc<ToolTipInfo>, time: f32, place: impl FnOnce()) {
        if !Self::can_show(&self.rc(), tip) {
            return;
        }
        let base = self.window3_d_base();
        base.active.set(true);
        if self.shown_tip.id.get() == tip.id.get() && self.show_time_left.get() > 0.0 {
            base.visible.set(true);
            return;
        }
        place();
        self.show_time_left.set(time);
        self.show_text_of(tip);
    }
    fn show_text_of(&self, tip: &Rc<ToolTipInfo>) {
        self.window3_d_base().visible.set(true);
        self.shown_tip.id.set(tip.id.get());
        self.shown_tip.text_id.set(tip.text_id.get());
        if tip.text_id.get() != StringId::None {
            write_neuro_net_text(&ResourceStrings::load(
                tip.text_id.get(),
                NeuroNet::BUFFER_SIZE,
            ));
            self.set_text(Some(&NeuroNet::text()));
        } else {
            self.set_text(current(&tip.text.value).as_deref());
        }
        self.move_to(self.position.get());
        KnowledgeMap::learn(tip.text_id.get());
    }
    fn ids_tip(ids: StringId) -> Rc<ToolTipInfo> {
        let tip = ToolTipInfo::new();
        tip.id.set(ids.0 as i32);
        tip.text_id.set(ids);
        tip
    }
    pub fn show_tool_tip_info_f32(&self, tip: &Rc<ToolTipInfo>, time: f32) {
        self.show_placed(tip, time, || Self::place_at_top(&self.rc()));
    }
    pub fn show_position_x(&self, tip: &Rc<ToolTipInfo>, time: f32, position_x: f32) {
        self.show_placed(tip, time, || {
            self.position
                .set(Vector::new(position_x, Self::TOP_Y, -1.0))
        });
    }
    pub fn show_at(ids: StringId, time: f32, position_x: f32) {
        if let Some(window) = Self::with_window(current) {
            let tip = Self::ids_tip(ids);
            window.show_position_x(&tip, time, position_x);
            tip.dispose();
        }
    }
    pub fn destroy() {
        if let Some(window) = Self::with_window(current) {
            window.on_close();
            window.delete();
        }
    }
    pub fn hide_window() {
        if let Some(window) = Self::with_window(current) {
            window.show_time_left.set(0.0);
            window.window3_d_base().visible.set(false);
        }
    }
    pub fn write_census(census: &Rc<CensusWriter>) {
        census.section(Some("client.rollover"));
        let window = Self::with_window(current);
        census.flag(Some("rollover.window"), window.is_some());
        let Some(window) = window else {
            return;
        };
        let table = window.rollover_table.borrow();
        for (tip_ids, rollover_ids) in table.iter() {
            census.integer_value(Some(&format!("rollover {}", tip_ids.0)), *rollover_ids);
        }
        census.integer(Some("rollover.count"), table.len() as i64);
    }
    pub fn update_f64(delta_time: f64) {
        if let Some(window) = Self::with_window(current) {
            window.tick(delta_time);
        }
    }
    pub fn request_tip(tip: &Rc<ToolTipInfo>) {
        if let Some(window) = Self::with_window(current) {
            window.request(tip);
        }
    }
    pub fn show_tip(tip: &Rc<ToolTipInfo>, time: f32) {
        if let Some(window) = Self::with_window(current) {
            window.show_tool_tip_info_f32(tip, time);
        }
    }
    pub fn show_ids(ids: StringId, time: f32) {
        if let Some(window) = Self::with_window(current) {
            let tip = Self::ids_tip(ids);
            window.show_tool_tip_info_f32(&tip, time);
            tip.dispose();
        }
    }
    pub fn show_tip_at(tip: &Rc<ToolTipInfo>, time: f32, position_x: f32) {
        if let Some(window) = Self::with_window(current) {
            window.show_position_x(tip, time, position_x);
        }
    }
    pub fn place_at_top(window: &Rc<Rollover>) {
        let position_x = if ClientMain::in_intro() {
            Self::INTRO_X
        } else {
            window.position_x.get()
        };
        window
            .position
            .set(Vector::new(position_x, Self::TOP_Y, -1.0));
    }
    pub fn can_show(window: &Rc<Rollover>, tip: &Rc<ToolTipInfo>) -> bool {
        if tip.text_id.get() == StringId::None {
            return false;
        }
        if !Mouse::is_enabled() {
            window.window3_d_base().visible.set(false);
            return false;
        }
        PerformanceOptions::require_callback("enable_rollover")
            .performance_options_callback_class_base()
            .applied
            .get() as f64
            >= 0.999
    }
}

impl LinkTree<dyn Window3D> for Rollover {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for Rollover {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn anchor(&self) -> Option<Anchor> {
        if ClientMain::in_intro() {
            None
        } else {
            Some(Anchor::TOP_LEFT)
        }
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
        self.base.size.set(TextWindowBase::POPUP_TEXT_SIZE);
        self.base.back_color.set(Self::BACK_COLOR);
        self.base.color.set(Self::TEXT_COLOR);
        Self::place_at_top(&self.rc());
        self.load();
        true
    }
    fn on_close(&self) {
        crate::interface::text_window_on_close(self)
    }
    fn handle_command(
        &self,
        command: WindowCommand,
        _sender: Option<&Rc<dyn WindowControl>>,
        _value: i32,
    ) -> bool {
        if command == WindowCommand::Hide {
            self.window3_d_base().visible.set(false);
            return true;
        }
        false
    }
    fn draw(&self) {
        if !ClientConfig::is_option_on(ConfigOption::Interface)
            || !self.window3_d_base().visible.get()
            || Letterbox::is_on()
        {
            return;
        }
        draw_popup(&self.base, Self::TEXT_WIDTH, TextAlignment::Near);
    }
}

impl TextWindow for Rollover {
    fn text_window_base(&self) -> &TextWindowBase {
        &self.base
    }
    fn text_window_rc(&self) -> Rc<dyn TextWindow> {
        self.rc()
    }
}
