use crate::ClientConfig;
use crate::ClientMain;
use crate::PerformanceOptions;
use crate::PerformanceOptionsCallbackClass;
use crate::PerformanceOptionsCallbackClassBase;
use crate::common::DisplayMode;
use crate::common::Font;
use crate::common::FrameTiming;
use crate::common::GlCapability;
use crate::common::InterfaceWidth;
use crate::common::Letterbox;
use crate::common::Mouse;
use crate::common::OpenGl;
use crate::common::PerformanceMetrics;
use crate::common::end_text_frame;
use crate::interface::WindowManager;
use crate::screens::NeuroNetPreferences;
#[cfg(feature = "testing")]
use crate::test::TestDriver;
use liberty_engine::cameras::ViewPane;
use liberty_files::file_systems::FileSystem;
use liberty_game::common::GamePaths;
use liberty_game::common::RichTextLayout;
use liberty_game::common::ScreenRectangle;
use liberty_game::common::StringId;
use liberty_graphics::BuffersInfo;
use liberty_graphics::ColorDepth;
use liberty_graphics::CompareFunction;
use liberty_graphics::ScreenArea;
use liberty_graphics::TextureFilter;
use liberty_platform::GameWindow;
use liberty_platform::Log;
use liberty_platform::WindowMode;
#[cfg(feature = "testing")]
use liberty_platform::clock;
use liberty_platform::interop::user32;
use liberty_rendering::interop::RenderHost;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static DISPLAY_MANAGER_SCREEN_WIDTH: Cell<i32> = const { Cell::new(640) };
    static DISPLAY_MANAGER_SCREEN_HEIGHT: Cell<i32> = const { Cell::new(480) };
    static DISPLAY_MANAGER_LAYOUT_SIZE: Cell<(i32, i32)> = const { Cell::new((640, 480)) };
    static DISPLAY_MANAGER_BUFFER_SIZE: Cell<(u32, u32)> = const { Cell::new((0, 0)) };
    static DISPLAY_MANAGER_RELAYOUT: Cell<bool> = const { Cell::new(false) };
    static DISPLAY_MANAGER_INTERFACE_WIDTH: Cell<InterfaceWidth> = const { Cell::new(InterfaceWidth::FULL) };
    static DISPLAY_MANAGER_MARKERS_CONFINED: Cell<bool> = const { Cell::new(false) };
    static DISPLAY_MANAGER_WINDOW_PANE: Cell<ViewPane> = const { Cell::new(ViewPane::new(0, 0, 639, 479)) };
    static DISPLAY_MANAGER_GAMMA: Cell<f32> = const { Cell::new(DisplayManager::DEFAULT_GAMMA) };
    static DISPLAY_MANAGER_DITHER: Cell<bool> = const { Cell::new(true) };
    static DISPLAY_MANAGER_MIP_FILTER: Cell<TextureFilter> = const { Cell::new(TextureFilter::Point) };
    static DISPLAY_MANAGER_IS_DEVICE_READY: Cell<bool> = const { Cell::new(true) };
    static DISPLAY_MANAGER_WINDOW_ACTIVE: Cell<bool> = const { Cell::new(true) };
    static DISPLAY_MANAGER_WINDOW_MODE: Cell<WindowMode> = const { Cell::new(WindowMode::Windowed) };
    static DISPLAY_MANAGER_SCENE_BEGUN: Cell<bool> = Cell::new(Default::default());
    static DISPLAY_MANAGER_SHUTTING_DOWN: Cell<bool> = Cell::new(Default::default());
    static DISPLAY_MANAGER_SCREEN_SHOT_COUNT: Cell<i32> = Cell::new(Default::default());
}

pub struct DisplayManager;

impl DisplayManager {
    pub const DEFAULT_GAMMA: f32 = 1.3;
    const DEVICE_LOST_TEXT: &str = "The graphics device stopped working.";

    pub fn widening<T: ?Sized>(camera: *const T, pane: ViewPane) -> f32 {
        let widening = (pane.width() as f32 / Self::layout_width() as f32).max(1.0);
        if Letterbox::frames(camera) {
            widening + (1.0 - widening) * Letterbox::amount()
        } else {
            widening
        }
    }
    pub fn window_pane() -> ViewPane {
        DISPLAY_MANAGER_WINDOW_PANE.with(Cell::get)
    }
    pub fn marker_pane() -> ViewPane {
        let pane = Self::window_pane();
        if DISPLAY_MANAGER_MARKERS_CONFINED.with(Cell::get) {
            ViewPane {
                left: 0,
                right: Self::screen_width() - 1,
                ..pane
            }
        } else {
            pane
        }
    }
    pub fn set_markers_confined(confined: bool) {
        DISPLAY_MANAGER_MARKERS_CONFINED.set(confined);
    }
    pub fn window_rectangle() -> ScreenRectangle {
        let pane = Self::window_pane();
        ScreenRectangle::new_i32_i32_i32_i32(
            pane.left,
            pane.top,
            pane.width(),
            pane.bottom - pane.top + 1,
        )
    }
    pub fn layout_width() -> i32 {
        DISPLAY_MANAGER_LAYOUT_SIZE.with(Cell::get).0
    }
    pub fn layout_height() -> i32 {
        DISPLAY_MANAGER_LAYOUT_SIZE.with(Cell::get).1
    }
    pub fn screen_width() -> i32 {
        DISPLAY_MANAGER_SCREEN_WIDTH.with(Cell::get)
    }
    pub fn set_screen_width(value: i32) {
        DISPLAY_MANAGER_SCREEN_WIDTH.with(|cell| cell.set(value));
    }
    pub fn screen_height() -> i32 {
        DISPLAY_MANAGER_SCREEN_HEIGHT.with(Cell::get)
    }
    pub fn set_screen_height(value: i32) {
        DISPLAY_MANAGER_SCREEN_HEIGHT.with(|cell| cell.set(value));
    }
    pub fn static_gamma() -> f32 {
        DISPLAY_MANAGER_GAMMA.with(Cell::get)
    }
    pub fn set_static_gamma(value: f32) {
        DISPLAY_MANAGER_GAMMA.with(|cell| cell.set(value));
    }
    pub fn dither() -> bool {
        DISPLAY_MANAGER_DITHER.with(Cell::get)
    }
    pub fn set_dither(value: bool) {
        DISPLAY_MANAGER_DITHER.with(|cell| cell.set(value));
    }
    pub fn mip_filter() -> TextureFilter {
        DISPLAY_MANAGER_MIP_FILTER.with(Cell::get)
    }
    pub fn set_mip_filter(value: TextureFilter) {
        DISPLAY_MANAGER_MIP_FILTER.with(|cell| cell.set(value));
    }
    pub fn window_active() -> bool {
        DISPLAY_MANAGER_WINDOW_ACTIVE.with(Cell::get)
    }
    pub fn set_window_active(value: bool) {
        DISPLAY_MANAGER_WINDOW_ACTIVE.with(|cell| cell.set(value));
    }
    pub fn window_mode() -> WindowMode {
        DISPLAY_MANAGER_WINDOW_MODE.with(Cell::get)
    }
    pub fn set_window_mode_value(value: WindowMode) {
        DISPLAY_MANAGER_WINDOW_MODE.with(|cell| cell.set(value));
    }
    pub fn scene_begun() -> bool {
        DISPLAY_MANAGER_SCENE_BEGUN.with(Cell::get)
    }
    pub fn set_scene_begun(value: bool) {
        DISPLAY_MANAGER_SCENE_BEGUN.with(|cell| cell.set(value));
    }
    pub fn shutting_down() -> bool {
        DISPLAY_MANAGER_SHUTTING_DOWN.with(Cell::get)
    }
    pub fn set_shutting_down(value: bool) {
        DISPLAY_MANAGER_SHUTTING_DOWN.with(|cell| cell.set(value));
    }
    pub fn screen_shot_count() -> i32 {
        DISPLAY_MANAGER_SCREEN_SHOT_COUNT.with(Cell::get)
    }
    pub fn set_screen_shot_count(value: i32) {
        DISPLAY_MANAGER_SCREEN_SHOT_COUNT.with(|cell| cell.set(value));
    }
    pub fn shutdown(release: bool) {
        if !Self::shutting_down() {
            Self::set_shutting_down(true);
            let window = ClientMain::main_window();
            Self::set_window_mode(WindowMode::Windowed, 10, 10);
            if RenderHost::started() && release {
                let display = ClientConfig::current().display.clone();
                if display.width.get() > 0
                    && display.height.get() > 0
                    && !display.window_mode.get().is_windowed()
                {
                    let mode = DisplayMode::duplicate(&display);
                    mode.window_mode.set(WindowMode::Windowed);
                    Self::set_display_mode(window, &mode);
                }

                RenderHost::pipeline().borrow_mut().destroy_buffers();
            }
        }

        Self::set_shutting_down(false);
    }
    pub fn activate(active: bool) {
        Self::set_window_active(active);
        Mouse::set_window_active(
            active,
            Self::screen_width(),
            Self::screen_height(),
            !Self::window_mode().is_windowed(),
        );
    }
    pub fn is_in_scene() -> bool {
        Self::is_drawn() && Self::is_device_ready() && Self::scene_begun()
    }
    pub fn set_display_mode(window: isize, requested: &Rc<DisplayMode>) {
        let display = ClientConfig::current().display.clone();
        let mode = DisplayMode::duplicate(requested);
        let mut result = Self::create_buffers(window, &mode, &display);
        if result {
            return;
        }

        if mode.window_mode.get().is_windowed()
            && display.width.get() > 0
            && display.height.get() > 0
        {
            let color_depths = [32, 24, 16];
            for color_depth in color_depths {
                mode.color_bpp.set(color_depth);
                mode.depth_bpp.set(-1);
                result = Self::create_buffers(window, &mode, &display);
                if result {
                    return;
                }
            }
        }

        if display.width.get() > 0
            && display.height.get() > 0
            && Self::create_buffers(window, &display, &display)
        {
            return;
        }

        Self::set_window_mode(WindowMode::Windowed, 640, 480);
    }
    pub fn initialize(window: isize, requested: &Rc<DisplayMode>) -> bool {
        let mode = DisplayMode::new();
        let width: u32;
        let height: u32;
        let color_depth: i32;
        if requested.width.get() > 0 && requested.height.get() > 0 {
            mode.copy_from(requested);
            color_depth = mode.color_bpp.get();
            height = mode.height.get();
            width = mode.width.get();
        } else {
            mode.window_mode.set(requested.window_mode.get());
            mode.anti_aliasing.set(requested.anti_aliasing.get());
            (width, height) = Self::native_size();
            color_depth = 32;
        }

        let modes: [(u32, u32, i32); 3] = [
            (width, height, color_depth),
            (800, 600, color_depth),
            (800, 600, 16),
        ];

        mode.depth_bpp.set(-1);
        let display = ClientConfig::current().display.clone();
        let mut result = false;
        for (candidate_width, candidate_height, candidate_color_depth) in modes {
            mode.width.set(candidate_width);
            mode.height.set(candidate_height);
            mode.color_bpp.set(candidate_color_depth);
            result = Self::create_buffers(window, &mode, &display);
            if result {
                break;
            }
        }

        result
    }
    fn buffer_size(mode: &DisplayMode) -> (u32, u32) {
        let (width, height) = GameWindow::main().map_or((0, 0), |window| window.client_size());
        if width > 0 && height > 0 {
            (width, height)
        } else {
            (mode.width.get(), mode.height.get())
        }
    }
    fn lay_out(width: u32, height: u32) {
        DISPLAY_MANAGER_BUFFER_SIZE.with(|cell| cell.set((width, height)));
        let layout = InterfaceWidth::BOXED.area(width as i32, height as i32);
        DISPLAY_MANAGER_LAYOUT_SIZE.with(|cell| cell.set((layout.width, layout.height)));
        let area = Self::interface_width().area(width as i32, height as i32);
        Self::set_screen_width(area.width);
        Self::set_screen_height(area.height);
        if let Some(window) = GameWindow::main() {
            window.set_render_size(area.width, area.height);
        }
        RenderHost::pipeline()
            .borrow_mut()
            .set_screen_area(ScreenArea {
                x: area.x,
                y: area.y,
            });
        let pane = ViewPane::new(
            -area.x,
            -area.y,
            width as i32 - area.x - 1,
            height as i32 - area.y - 1,
        );
        DISPLAY_MANAGER_WINDOW_PANE.with(|cell| cell.set(pane));

        OpenGl::set_viewport_to_camera(None);
        RichTextLayout::initialize(Self::layout_height());
        RichTextLayout::reinitialize_fonts();
        OpenGl::init();
        Font::reset();
        WindowManager::resize(Self::screen_width(), Self::screen_height());
        let environment =
            ClientMain::with_current_environment(|environment| environment.borrow().clone());
        if let Some(environment) = environment {
            environment.refresh_view();
        }
    }
    pub fn interface_width() -> InterfaceWidth {
        DISPLAY_MANAGER_INTERFACE_WIDTH.with(Cell::get)
    }
    pub fn set_interface_width(width: InterfaceWidth) {
        if DISPLAY_MANAGER_INTERFACE_WIDTH.replace(width) != width {
            DISPLAY_MANAGER_RELAYOUT.set(true);
        }
    }
    pub fn native_size() -> (u32, u32) {
        let width = user32::get_system_metrics(user32::METRIC_SCREEN_WIDTH);
        let height = user32::get_system_metrics(user32::METRIC_SCREEN_HEIGHT);
        (width.max(0) as u32, height.max(0) as u32)
    }
    pub fn follow_window() {
        if !RenderHost::started() || !Self::is_device_ready() || Self::shutting_down() {
            return;
        }
        let Some(window) = GameWindow::main() else {
            return;
        };
        if let Some(active) = window.take_fullscreen_change() {
            let mode = if active {
                WindowMode::Fullscreen
            } else {
                WindowMode::Borderless
            };
            let display = ClientConfig::current().display.clone();
            if display.window_mode.get() != mode {
                display.window_mode.set(mode);
                Self::set_window_mode_value(mode);
                PerformanceOptions::save(NeuroNetPreferences::PERF_OPTIONS_FILE);
            }
        }
        if DISPLAY_MANAGER_RELAYOUT.replace(false) {
            let (width, height) = DISPLAY_MANAGER_BUFFER_SIZE.with(Cell::get);
            Self::lay_out(width, height);
            Mouse::set_window_active(
                Self::window_active(),
                Self::screen_width(),
                Self::screen_height(),
                !Self::window_mode().is_windowed(),
            );
        }
        let size = window.client_size();
        if size.0 == 0 || size.1 == 0 || size == DISPLAY_MANAGER_BUFFER_SIZE.with(Cell::get) {
            return;
        }
        let display = ClientConfig::current().display.clone();
        Self::make_buffers(
            ClientMain::main_window(),
            &DisplayMode::duplicate(&display),
            &display,
        );
    }
    pub fn begin_scene() -> bool {
        Self::follow_window();
        Self::set_scene_begun(false);
        if !Self::is_drawn() || !FrameTiming::begin_render() {
            Mouse::poll();
            return Self::scene_begun();
        }

        if Self::is_device_ready() {
            Self::set_scene_begun(RenderHost::pipeline().borrow_mut().begin_scene());
        }

        if !Self::scene_begun() {
            if RenderHost::pipeline().borrow().is_device_lost() {
                ClientMain::fatal_error(StringId::Invalid, Some(Self::DEVICE_LOST_TEXT));
            }
            Self::sleep_second();
            let display = ClientConfig::current().display.clone();
            if Self::create_buffers(ClientMain::main_window(), &display, &display) {
                RenderHost::pipeline().borrow_mut().clear(true, true, None);
                let presented = RenderHost::pipeline().borrow_mut().present();
                if presented {
                    Self::set_scene_begun(RenderHost::pipeline().borrow_mut().begin_scene());
                }
            }
        }

        if Self::scene_begun() {
            let dither = ClientConfig::current().display.color_bpp.get() == 16 && Self::dither();
            let pipeline = RenderHost::pipeline();
            pipeline.borrow_mut().states().dither_enable = dither;
            pipeline.borrow_mut().stage(0).mip_filter = Self::mip_filter();
        }

        Self::scene_begun()
    }
    pub fn begin_world() {
        RenderHost::pipeline().borrow_mut().begin_world();
    }
    pub fn end_world() {
        RenderHost::batcher().flush(true);
        RenderHost::pipeline().borrow_mut().end_world();
    }
    pub fn end_scene() {
        RenderHost::batcher().flush(true);
        PerformanceMetrics::draw();
        RenderHost::pipeline().borrow_mut().end_scene();
        end_text_frame();

        OpenGl::disable(GlCapability::Fog);
        OpenGl::depth_mask(true);
        OpenGl::disable(GlCapability::Blend);
        OpenGl::enable(GlCapability::DepthTest);
        OpenGl::depth_function(CompareFunction::LessEqual);
        OpenGl::enable(GlCapability::CullFace);
    }
    pub fn swap_buffers() {
        OpenGl::frame_reset();
        #[cfg(feature = "testing")]
        let start = clock::timestamp();
        let presented = RenderHost::pipeline().borrow_mut().present();
        Self::set_is_device_ready(presented);
        #[cfg(feature = "testing")]
        TestDriver::swap_timed(start);
    }
    pub fn save_screen_shot() {
        let mut path = String::new();
        if !GamePaths::get_screen_shot_path(&mut path) {
            return;
        }

        let mut file;
        loop {
            Self::set_screen_shot_count(Self::screen_shot_count().wrapping_add(1));
            let name = format!("screen{}", Self::screen_shot_count());
            file = FileSystem::join(&path, &(name + ".BMP"));
            if !FileSystem::exists(&file) {
                break;
            }
        }

        if RenderHost::started() {
            RenderHost::pipeline()
                .borrow_mut()
                .capture_next_frame(Some(&file));
        }
    }
    pub fn is_device_ready() -> bool {
        DISPLAY_MANAGER_IS_DEVICE_READY.with(Cell::get)
    }
    pub fn set_is_device_ready(value: bool) {
        DISPLAY_MANAGER_IS_DEVICE_READY.with(|cell| cell.set(value));
    }
    fn sleep_second() {
        #[cfg(not(target_arch = "wasm32"))]
        std::thread::sleep(std::time::Duration::from_millis(1000));
    }
    pub fn is_drawn() -> bool {
        Self::window_active()
            || (Self::window_mode().is_windowed() && ClientConfig::current().run_inactive.get())
    }
    pub fn set_gamma() {
        if RenderHost::started() {
            RenderHost::pipeline().borrow_mut().set_gamma_function(
                Self::static_gamma() / Self::DEFAULT_GAMMA,
                0.0,
                1.0,
                0.0,
            );
        }
    }
    pub fn set_window_mode(mode: WindowMode, width: u32, height: u32) {
        Self::set_window_mode_value(mode);
        GameWindow::main()
            .expect("There is no GameWindow where one is needed.")
            .set_mode(mode, width as i32, height as i32, Self::shutting_down());
    }
    pub fn create_buffers(
        window: isize,
        requested: &Rc<DisplayMode>,
        result: &Rc<DisplayMode>,
    ) -> bool {
        if !RenderHost::started() {
            return false;
        }

        if requested.width.get() == 0 || requested.height.get() == 0 {
            return false;
        }

        let mode = DisplayMode::duplicate(requested);
        mode.window_mode.set(mode.window_mode.get().offered());
        if mode.window_mode.get().is_windowed() {
            mode.color_bpp.set(-1);

            let (right, bottom) = Self::native_size();
            if right > 0 && bottom > 0 {
                mode.width.set(mode.width.get().min(right));
                mode.height.set(mode.height.get().min(bottom));
            }
        }

        mode.depth_bpp.set(-1);
        if !cfg!(target_arch = "wasm32")
            && (mode.window_mode.get() == WindowMode::Fullscreen)
                != (Self::window_mode() == WindowMode::Fullscreen)
        {
            RenderHost::pipeline().borrow_mut().release_surface();
        }
        Self::set_window_mode(mode.window_mode.get(), mode.width.get(), mode.height.get());
        Self::make_buffers(window, &mode, result)
    }
    fn make_buffers(window: isize, mode: &Rc<DisplayMode>, result: &Rc<DisplayMode>) -> bool {
        Self::set_is_device_ready(false);
        let (width, height) = Self::buffer_size(mode);
        let requested_buffers = BuffersInfo {
            width,
            height,
            color_depth: if mode.color_bpp.get() < 0 {
                ColorDepth::Any
            } else {
                ColorDepth(mode.color_bpp.get() as u32)
            },
            stencil_bits: mode.stencil_bpp.get() as u32,
            presentation_interval: mode.present_interval.get() as u32,
            buffer_count: mode.buffer_count.get() as u32,
            flip: mode.flip.get(),
            anti_aliasing: mode.anti_aliasing.get(),
            ..Default::default()
        };
        let mut made = BuffersInfo::default();
        let pipeline = RenderHost::pipeline();
        let created = pipeline
            .borrow_mut()
            .create_buffers(window, &requested_buffers, &mut made)
            && !pipeline.borrow().is_device_lost();
        if !created {
            Log::warning(&format!(
                "DisplayManager: failed to create buffers ({},{}) {},{}",
                mode.width.get(),
                mode.height.get(),
                mode.color_bpp.get(),
                mode.depth_bpp.get()
            ));
            return false;
        }

        result.width.set(mode.width.get());
        result.height.set(mode.height.get());
        result.color_bpp.set(made.color_depth.0 as i32);
        result.depth_bpp.set(made.depth_bits as i32);
        result.stencil_bpp.set(made.stencil_bits as i32);
        result
            .present_interval
            .set(made.presentation_interval as i32);
        result.buffer_count.set(made.buffer_count as i32);
        result.flip.set(made.flip);
        result.window_mode.set(mode.window_mode.get());
        result.anti_aliasing.set(made.anti_aliasing);

        Self::set_gamma();
        Self::lay_out(made.width, made.height);
        Mouse::set_window_active(
            Self::window_active(),
            Self::screen_width(),
            Self::screen_height(),
            !Self::window_mode().is_windowed(),
        );
        Self::set_is_device_ready(true);
        true
    }
}

#[derive(Default)]
pub struct DisplayManagerGammaCallback {
    pub this: Weak<Self>,
    pub base: PerformanceOptionsCallbackClassBase,
}

impl DisplayManagerGammaCallback {
    pub fn new() -> Rc<Self> {
        let callback = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PerformanceOptionsCallbackClassBase::new(Some("gamma_ramp".to_string()), None),
        });
        callback
            .base
            .name_text_id
            .set(NeuroNetPreferences::IDS_OPTION_GAMMA);
        callback
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl PerformanceOptionsCallbackClass for DisplayManagerGammaCallback {
    fn performance_options_callback_class_base(&self) -> &PerformanceOptionsCallbackClassBase {
        &self.base
    }
    fn performance_options_callback_class_rc(&self) -> Rc<dyn PerformanceOptionsCallbackClass> {
        self.rc()
    }
    fn apply(&self, value: f32) {
        if value >= 0.0 {
            DisplayManager::set_static_gamma(value + 1.0);
            DisplayManager::set_gamma();
        }
    }
}

#[derive(Default)]
pub struct DisplayManagerDitherControlCallback {
    pub this: Weak<Self>,
    pub base: PerformanceOptionsCallbackClassBase,
}

impl DisplayManagerDitherControlCallback {
    pub fn new() -> Rc<Self> {
        let callback = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PerformanceOptionsCallbackClassBase::new(Some("DitherControl".to_string()), None),
        });
        callback
            .base
            .name_text_id
            .set(NeuroNetPreferences::IDS_OPTION_DITHER);
        callback
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl PerformanceOptionsCallbackClass for DisplayManagerDitherControlCallback {
    fn performance_options_callback_class_base(&self) -> &PerformanceOptionsCallbackClassBase {
        &self.base
    }
    fn performance_options_callback_class_rc(&self) -> Rc<dyn PerformanceOptionsCallbackClass> {
        self.rc()
    }
    fn apply(&self, value: f32) {
        DisplayManager::set_dither(f64::from(value) >= 0.3);
    }
}

#[derive(Default)]
pub struct DisplayManagerMipFilterControlCallback {
    pub this: Weak<Self>,
    pub base: PerformanceOptionsCallbackClassBase,
}

impl DisplayManagerMipFilterControlCallback {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PerformanceOptionsCallbackClassBase::new(
                Some("MipFilterControlCallback".to_string()),
                None,
            ),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl PerformanceOptionsCallbackClass for DisplayManagerMipFilterControlCallback {
    fn performance_options_callback_class_base(&self) -> &PerformanceOptionsCallbackClassBase {
        &self.base
    }
    fn performance_options_callback_class_rc(&self) -> Rc<dyn PerformanceOptionsCallbackClass> {
        self.rc()
    }
    fn apply(&self, _value: f32) {
        DisplayManager::set_mip_filter(TextureFilter::Point);
    }
}
