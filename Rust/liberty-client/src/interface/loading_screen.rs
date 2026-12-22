use crate::common::DisplayManager;
use crate::common::Font;
use crate::common::ModelLibraryRegister;
use crate::common::OpenGl;
use crate::common::ResourceStrings;
use crate::common::TextAlignment;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::ImageBase;
use crate::interface::InterfaceColors;
use crate::interface::Intro;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::StaticControl;
use crate::interface::StaticSpec;
use crate::interface::TextControl;
use crate::interface::TextSpec;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::WindowManager;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_game::common::ILoadingScreen;
use liberty_game::common::LoadingProgress;
use liberty_game::common::StringId;
use liberty_game::common::Timing;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static LOADING_SCREEN_SHOW_PROGRESS: Cell<bool> = Cell::new(Default::default());
    static LOADING_SCREEN_LOADING_SCREEN: Rc<LoadingScreenScreen> = LoadingScreen::initial_loading_screen();
}

pub struct LoadingScreen;

impl LoadingScreen {
    pub const IDS_LOADING: StringId = StringId(124);
    pub const BAR_DELAY: f64 = 2.0;
    pub const MIN_FRAME_TIME: f32 = 0.05;
    pub fn show_progress() -> bool {
        LOADING_SCREEN_SHOW_PROGRESS.with(Cell::get)
    }
    pub fn set_show_progress(value: bool) {
        LOADING_SCREEN_SHOW_PROGRESS.with(|cell| cell.set(value));
    }
    fn initial_loading_screen() -> Rc<LoadingScreenScreen> {
        LoadingScreenScreen::new()
    }
    pub fn loading_screen() -> Rc<LoadingScreenScreen> {
        LOADING_SCREEN_LOADING_SCREEN.with(Clone::clone)
    }
    pub fn start() {
        let screen = Self::loading_screen();
        screen.start.set(Timing::read_ticks());
        Self::set_show_progress(false);
        screen.clear.set(false);
    }
    pub fn destroy() {
        let screen = Self::loading_screen();
        let image = screen.image.borrow().clone();
        if let Some(image) = image {
            image.delete();
        }
        *screen.image.borrow_mut() = None;
        let bar = screen
            .bar
            .borrow()
            .clone()
            .map(|bar| bar as Rc<dyn Window3D>);
        WindowManager::destroy(bar.as_ref());
        screen.destroyed.set(true);
    }
    pub fn set_image(file: &str) {
        let screen = Self::loading_screen();
        let image = screen.image.borrow().clone();
        if let Some(image) = image {
            image.delete();
            *screen.image.borrow_mut() = None;
        }
        let image = Intro::create_image();
        *screen.image.borrow_mut() = image.clone();
        if let Some(image) = image {
            image.load(file);
        }
    }
    pub fn release_image() {
        let screen = Self::loading_screen();
        let image = screen.image.borrow().clone();
        if let Some(image) = image {
            image.delete();
            *screen.image.borrow_mut() = None;
        }
    }
    pub fn set_clear(clear: bool) {
        Self::loading_screen().clear.set(clear);
    }
    pub fn show() {
        Self::loading_screen().show();
    }
    pub fn create_bar() {
        Self::loading_screen().create_bar();
    }
    pub fn register() {
        let screen: Rc<dyn ILoadingScreen> = Self::loading_screen();
        LoadingProgress::register(Some(screen));
    }
}

pub struct LoadingScreenProgressBar {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub delta_time: Cell<f32>,
    pub text: RefCell<Option<Rc<dyn TextControl>>>,
    pub label: RefCell<String>,
    pub model: RefCell<Option<Rc<StaticControl>>>,
}

impl LoadingScreenProgressBar {
    pub fn new() -> Rc<Self> {
        let bar = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            delta_time: Cell::new(0.0),
            text: RefCell::new(None),
            label: RefCell::new(String::new()),
            model: RefCell::new(None),
        });
        LoadingScreen::set_show_progress(false);
        bar.window3_d_base().active.set(false);
        bar
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn advance(&self, delta: f32) {
        self.delta_time.set(if delta < 0.0 {
            0.0
        } else if delta < 1.0 {
            delta
        } else {
            1.0
        });
    }
    pub fn draw_bar(&self) {
        let model = self.model.borrow().clone();
        if let Some(model) = model {
            ModelLibraryRegister::update(self.delta_time.get());
            model.draw();
        }
        let text = self.text.borrow().clone();
        if let Some(text) = text {
            let color = InterfaceColors::light_blue();
            text.set_custom_color(color, true);
            text.draw();
        }
    }
}

impl LinkTree<dyn Window3D> for LoadingScreenProgressBar {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for LoadingScreenProgressBar {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        crate::interface::window_control_delete(self)
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        crate::interface::window_control_as_control(self)
    }
    fn hit_test(&self, mouse: Vector) -> bool {
        crate::interface::window_control_hit_test(self, mouse)
    }
    fn move_to(&self, position: Vector) {
        crate::interface::window_control_move_to(self, position)
    }
    fn turn_to(&self, orientation: Matrix3) {
        crate::interface::window_control_turn_to(self, orientation)
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        let text = self.create_text(
            Some("LoadingProgressText"),
            TextSpec {
                font: Some("PageHeader"),
                position: Vector::new(-0.095, 0.0192, 0.0),
                hardpoint: None,
                width: 0.2,
                height: 0.04,
                ids: StringId::None,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            true,
        );
        *self.text.borrow_mut() = Some(text);
        let model = self.create_static(
            Some("LoadingProgressBar"),
            StaticSpec {
                model: Some("Interface\\Intro\\objects\\FRONT_loadingbar.cmp"),
                position: Vector::new(0.0, 0.0, -1.0),
                hardpoint: None,
                size: Vector::new(0.0, 0.0, 0.0),
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: false,
                render_to_window: false,
                force_radius: 0,
            },
        );
        *self.model.borrow_mut() = Some(model);
        self.set_offset(Vector::new(0.0, 0.0, -1.0));
        let buffer = ResourceStrings::load(LoadingScreen::IDS_LOADING, 32);
        *self.label.borrow_mut() = buffer;
        let text = self.text.borrow().clone();
        if let Some(text) = text {
            let label = self.label.borrow().clone();
            text.replace_text(Some(&label));
        }
        crate::interface::window3_d_setup(self, parent, setup)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        if LoadingScreen::show_progress() {
            self.set_hidden(false);
            self.window3_d_base().active.set(true);
        } else {
            self.set_hidden(true);
            self.window3_d_base().active.set(false);
        }
        crate::interface::window3_d_update(self)
    }
    fn update_disabled(&self) {
        if LoadingScreen::show_progress() {
            self.set_hidden(false);
            self.window3_d_base().active.set(true);
        }
        crate::interface::window3_d_update_disabled(self)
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
        crate::interface::window_control_handle_command(self, command, sender, value)
    }
    fn draw(&self) {}
}

impl WindowControl for LoadingScreenProgressBar {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
}

impl IDataViewOwner for LoadingScreenProgressBar {}

#[derive(Default)]
pub struct LoadingScreenScreen {
    pub this: Weak<Self>,
    pub image: RefCell<Option<Rc<dyn ImageBase>>>,
    pub bar: RefCell<Option<Rc<LoadingScreenProgressBar>>>,
    pub start: Cell<i64>,
    pub last: Cell<i64>,
    pub clear: Cell<bool>,
    pub destroyed: Cell<bool>,
}

impl LoadingScreenScreen {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            image: RefCell::new(Default::default()),
            bar: RefCell::new(Default::default()),
            start: Cell::new(Default::default()),
            last: Cell::new(Default::default()),
            clear: Cell::new(true),
            destroyed: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn create_bar(&self) {
        if self.bar.borrow().is_none() {
            let bar = LoadingScreenProgressBar::new();
            *self.bar.borrow_mut() = Some(bar.clone());
            bar.setup(None, None);
            bar.window3_d_base()
                .set_name(Some("LoadingProgressBar".to_string()));
            *bar.window3_d_base().r#type.borrow_mut() = Some("LoadingProgressBar".to_string());
        }
    }
    pub fn show(&self) {
        LoadingScreen::set_show_progress(true);
        self.update(-1.0);
    }
    pub fn update(&self, delta: f32) {
        if self.destroyed.get() {
            return;
        }

        self.last.set(Timing::read_ticks());
        let mut ready = DisplayManager::is_in_scene();
        if ready {
            ready = DisplayManager::begin_scene();
        }
        if !ready {
            return;
        }

        OpenGl::set_viewport_to_camera(None);
        let image = self.image.borrow().clone();
        if let Some(image) = image {
            image.draw();
        } else if self.clear.get() {
            OpenGl::clear_color(0.0, 0.0, 0.0, 0.0);
            OpenGl::clear(true, true);
        }

        let bar = self.bar.borrow().clone();
        if let Some(bar) = bar
            && LoadingScreen::show_progress()
        {
            WindowManager::begin_draw();
            bar.advance(delta);
            bar.draw_bar();
            WindowManager::end_draw();
        }

        Font::flush();
        DisplayManager::end_scene();
        DisplayManager::swap_buffers();
    }
}

impl ILoadingScreen for LoadingScreenScreen {
    fn refresh(&self) {
        if !self.destroyed.get() {
            let now = Timing::read_ticks();
            if !LoadingScreen::show_progress() {
                if Timing::seconds(now - self.start.get()) > LoadingScreen::BAR_DELAY {
                    self.show();
                }
            } else {
                let delta = Timing::seconds(now - self.last.get()) as f32;
                if delta.abs() > LoadingScreen::MIN_FRAME_TIME {
                    self.update(delta);
                }
            }
        }
    }
}
