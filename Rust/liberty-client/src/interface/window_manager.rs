use crate::common::CameraDistances;
use crate::common::DisplayManager;
use crate::common::EngineCamera;
use crate::common::EngineCameraBase;
use crate::common::EngineLightBase;
use crate::common::Font;
use crate::common::GlCapability;
use crate::common::ModelLibraries;
use crate::common::ModelLibraryRegister;
use crate::common::Mouse;
use crate::common::OpenGl;
use crate::interface::ButtonIcons;
use crate::interface::EventIHandler;
use crate::interface::IWindowSetup;
use crate::interface::KeyMap;
use crate::interface::KeyMapState;
use crate::interface::ModelCache;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::WindowCast;
use crate::interface::WindowEvent;
use crate::interface::WindowEventType;
use crate::interface::WindowKey;
use crate::interface::WireControls;
use crate::interface::anchor;
use crate::interface::same_window;
use crate::screens::NeuroNetMainButton;
use crate::screens::Rollover;
use crate::screens::ToolTip;
use glam::{Vec2, Vec3};
use indexmap::IndexMap;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::cameras::ViewPane;
use liberty_files::DataFolder;
use liberty_platform::VirtualKey;
use liberty_platform::eq_ignore_case;
use liberty_platform::interop::Point;
use liberty_rendering::interop::RenderHost;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub type WindowCreator = Rc<dyn Fn() -> Rc<dyn Window3D>>;

thread_local! {
    static WINDOW_MANAGER_MODAL_COUNT: Cell<i32> = Cell::new(Default::default());
    static WINDOW_MANAGER_NEURO_NET_DIALOG_OPEN: Cell<bool> = Cell::new(Default::default());
    static WINDOW_MANAGER_CAMERA: Rc<dyn EngineCamera> = WindowManager::initial_camera();
    static WINDOW_MANAGER_WHOLE_WINDOW_CAMERA: Rc<dyn EngineCamera> = WindowManager::initial_camera();
    static WINDOW_MANAGER_WINDOW_FACTORIES: RefCell<IndexMap<String, WindowCreator>> = RefCell::new(WindowManager::initial_window_factories());
    static WINDOW_MANAGER_OPEN_HEAD: RefCell<Option<Rc<WindowManagerWindowNode>>> = RefCell::new(Default::default());
    static WINDOW_MANAGER_OPEN_TAIL: RefCell<Option<Rc<WindowManagerWindowNode>>> = RefCell::new(Default::default());
    static WINDOW_MANAGER_CLOSED_HEAD: RefCell<Option<Rc<WindowManagerWindowNode>>> = RefCell::new(Default::default());
    static WINDOW_MANAGER_MOUSE_OVER: RefCell<Option<Rc<dyn Window3D>>> = RefCell::new(Default::default());
    static WINDOW_MANAGER_FOCUS_WINDOW: RefCell<Option<Rc<dyn Window3D>>> = RefCell::new(Default::default());
    static WINDOW_MANAGER_CAPTURE: RefCell<Option<Rc<dyn Window3D>>> = RefCell::new(Default::default());
    static WINDOW_MANAGER_BLINK: Cell<bool> = Cell::new(Default::default());
    static WINDOW_MANAGER_BLINK_TIME: Cell<f32> = Cell::new(Default::default());
    static WINDOW_MANAGER_MOUSE_PIXEL: Cell<Option<Point>> = const { Cell::new(None) };
    static WINDOW_MANAGER_SHIFT: Cell<(i32, i32)> = const { Cell::new((0, 0)) };
    static WINDOW_MANAGER_DRAWING: Cell<bool> = const { Cell::new(false) };
    static WINDOW_MANAGER_INTERFACE_MATERIALS: RefCell<Option<Rc<ModelLibraries>>> = RefCell::new(Default::default());
    static WINDOW_MANAGER_WINDOW_EVENTS: RefCell<Option<Rc<WindowManagerWindowEvents>>> = RefCell::new(Default::default());
}

type WindowFactory = fn() -> Rc<dyn Window3D>;

const WINDOW_FACTORIES: [(&str, WindowFactory); 64] = [
    ("ButtonControl", || {
        crate::interface::ButtonControlBase::new_rc()
    }),
    ("ToggleButtonControl", || {
        crate::interface::ToggleButtonControl::new()
    }),
    ("RichTextButtonControl", || {
        crate::interface::RichTextButtonControl::new()
    }),
    ("CargoBarControl", || {
        crate::interface::CargoBarControl::new()
    }),
    ("RichTextWin", || {
        crate::interface::RichTextWindowBase::new_rc()
    }),
    ("RichTextEditWin", || {
        crate::interface::RichTextEditWindowBase::new_rc()
    }),
    ("ScrollControl", || crate::interface::ScrollControl::new()),
    (crate::interface::ServerFilter::DIALOG_TYPE, || {
        crate::interface::ServerFilterServerFilterDialog::new()
    }),
    ("ShipViewControl", || {
        crate::interface::ShipViewControlBase::new_rc()
    }),
    ("StaticControl", || crate::interface::StaticControl::new()),
    ("TextControl", || {
        crate::interface::TextControlBase::new_rc()
    }),
    ("EditControl", || crate::interface::EditControl::new()),
    ("UIFastTable", || {
        crate::interface::UIFastTableBase::new_rc()
    }),
    ("UIScrollTable", || crate::interface::UIScrollTable::new()),
    ("UIScroll", || crate::interface::UIScrollBase::new_rc()),
    ("UICycle", || crate::interface::UICycle::new()),
    ("UIStaticText", || crate::interface::UIStaticText::new()),
    ("UITextMsgButton", || {
        crate::interface::UITextMessageButton::new()
    }),
    ("UITextEdit", || crate::interface::UITextEdit::new()),
    ("UIListBox", || crate::interface::UIListBox::new()),
    ("UIWinObject", || crate::interface::UIWindowObject::new()),
    ("UIWinDeform", || crate::interface::UIWindowDeform::new()),
    ("UIRichTextWin", || {
        crate::interface::UIRichTextWindow::new()
    }),
    ("UIShipViewControl", || {
        crate::interface::UIShipViewControl::new()
    }),
    ("WinControl", || {
        crate::interface::WindowControlBase::new_rc()
    }),
    ("WireStaticControl", || {
        crate::interface::WireStaticControlBase::new_rc()
    }),
    ("WireButtonControl", || {
        crate::interface::WireButtonControlBase::new_rc()
    }),
    ("RichTextWireButtonControl", || {
        crate::interface::RichTextWireButtonControl::new()
    }),
    ("NavBar", || crate::bases::NavBar::new()),
    ("NN_ArrivalText", || {
        crate::screens::NeuroNetArrivalText::new()
    }),
    ("NN_MainButton", || {
        crate::screens::NeuroNetMainButton::new()
    }),
    ("ChatTextInputDisplay", || {
        crate::screens::ChatTextInputDisplay::new()
    }),
    ("NN_GroupControl", || {
        crate::screens::NeuroNetGroupControl::new()
    }),
    ("MsgWin", || crate::screens::MessageWindow::new()),
    ("ChatControl", || crate::screens::ChatControl::new()),
    ("NN_CommodityByBase", || {
        crate::screens::NeuroNetCommodityByBase::new()
    }),
    ("NN_Exit", || crate::screens::NeuroNetExit::new()),
    ("NN_NetworkOperation", || {
        crate::screens::NeuroNetNetworkOperation::new()
    }),
    ("BlockingDialog", || crate::screens::BlockingDialog::new()),
    ("NN_Error", || crate::screens::NeuroNetError::new()),
    ("NN_Prompt", || crate::screens::NeuroNetPrompt::new()),
    ("NN_Help", || crate::screens::NeuroNetHelp::new()),
    ("NN_Inventory", || {
        crate::screens::NeuroNetInventoryBase::new_rc()
    }),
    ("NN_Dealer", || crate::screens::NeuroNetDealer::new()),
    ("NN_LoadSave", || crate::screens::NeuroNetLoadSave::new()),
    ("NN_Confirm", || crate::screens::NeuroNetConfirm::new()),
    ("NeuroNetMissionMessage", || {
        crate::screens::NeuroNetMissionMessage::new()
    }),
    ("NN_MissionVendor", || {
        crate::screens::NeuroNetMissionVendor::new()
    }),
    ("NeuroNetNavMap", || crate::screens::NeuroNetNavMap::new()),
    ("NN_News", || crate::screens::NeuroNetNews::new()),
    ("NN_OfferDialog", || {
        crate::screens::NeuroNetOfferDialog::new()
    }),
    ("NN_Pause", || crate::screens::NeuroNetPause::new()),
    ("NN_PlayerInfo", || {
        crate::screens::NeuroNetPlayerInfo::new()
    }),
    ("NN_Preferences", || {
        crate::screens::NeuroNetPreferences::new()
    }),
    ("NN_Repair", || crate::screens::NeuroNetRepair::new()),
    ("Rollover", || crate::screens::Rollover::new()),
    ("NN_Scanner", || crate::screens::NeuroNetScanner::new()),
    ("NN_ShipTrader", || {
        crate::screens::NeuroNetShipTrader::new()
    }),
    ("NeuroNetStoryStar", || {
        crate::screens::NeuroNetStoryStar::new()
    }),
    ("MissionObjectiveWindow", || {
        crate::screens::MissionObjectiveWindow::new()
    }),
    ("MissionLogMoveToNNWindow", || {
        crate::screens::MissionLogMoveToNeuroNetWindowBase::new_rc()
    }),
    ("MissionLogMoveFromNNWindow", || {
        crate::screens::MissionLogMoveFromNeuroNetWindow::new()
    }),
    ("ToolTip", || crate::screens::ToolTip::new()),
    ("NN_Trade", || crate::screens::NeuroNetTrade::new()),
];

const HANDLED_EVENTS: [UserCommand; 12] = [
    UserCommand::Move,
    UserCommand::Wheel,
    UserCommand::Button0,
    UserCommand::Button1,
    UserCommand::Button2,
    UserCommand::Button3,
    UserCommand::Button4,
    UserCommand::Button5,
    UserCommand::Button6,
    UserCommand::Button7,
    UserCommand::Key,
    UserCommand::Character,
];

fn is_pickable(window: &Rc<dyn Window3D>) -> bool {
    let base = window.window3_d_base();
    base.active.get() && base.visible.get() && base.pickable.get()
}

fn depth(window: &Rc<dyn Window3D>) -> f32 {
    window.window3_d_base().transform.get().translation.z
}

fn update_window(window: &Rc<dyn Window3D>) {
    if window.window3_d_base().active.get() {
        window.update();
    } else {
        window.update_disabled();
    }
}

pub struct WindowManager;

impl WindowManager {
    pub fn modal_count() -> i32 {
        WINDOW_MANAGER_MODAL_COUNT.with(Cell::get)
    }
    pub fn set_modal_count(value: i32) {
        WINDOW_MANAGER_MODAL_COUNT.with(|cell| cell.set(value));
    }
    pub fn neuro_net_dialog_open() -> bool {
        WINDOW_MANAGER_NEURO_NET_DIALOG_OPEN.with(Cell::get)
    }
    pub fn set_neuro_net_dialog_open(value: bool) {
        WINDOW_MANAGER_NEURO_NET_DIALOG_OPEN.with(|cell| cell.set(value));
    }
    fn initial_window_factories() -> IndexMap<String, WindowCreator> {
        WINDOW_FACTORIES
            .iter()
            .map(|&(name, factory)| (name.to_string(), Rc::new(factory) as WindowCreator))
            .collect()
    }
    fn open_head() -> Option<Rc<WindowManagerWindowNode>> {
        Self::with_open_head(|head| head.borrow().clone())
    }
    fn find_open(mut matches: impl FnMut(&Rc<dyn Window3D>) -> bool) -> Option<Rc<dyn Window3D>> {
        let mut node = Self::open_head();
        while let Some(current) = node {
            if let Some(window) = current.window()
                && matches(&window)
            {
                return Some(window);
            }
            node = current.next();
        }
        None
    }
    fn capturing_window() -> Option<Rc<dyn Window3D>> {
        Self::find_open(|window| {
            window
                .as_control()
                .is_some_and(|control| control.window_control_base().has_capture.get())
        })
    }
    fn initial_camera() -> Rc<dyn EngineCamera> {
        EngineCameraBase::new_rc()
    }
    pub fn camera() -> Rc<dyn EngineCamera> {
        WINDOW_MANAGER_CAMERA.with(Clone::clone)
    }
    pub fn whole_window_camera() -> Rc<dyn EngineCamera> {
        WINDOW_MANAGER_WHOLE_WINDOW_CAMERA.with(Clone::clone)
    }
    pub const BLINK_PERIOD: f32 = 0.3;
    pub const BLACK_PLANE: &str = "Interface\\NeuroNet\\MISC_bigblackplane.3db";
    pub const DIMMING_FRAME: &str = "Interface\\NeuroNet\\Options\\alt-f4window.cmp";
    const WHOLE_WINDOW_MODELS: [&str; 2] = [Self::BLACK_PLANE, Self::DIMMING_FRAME];
    pub const INTERFACE_FOV_X: f32 = 27.216;
    pub const WINDOW_LAYERS: u32 = 8;
    pub fn with_window_factories<R>(
        f: impl FnOnce(&RefCell<IndexMap<String, WindowCreator>>) -> R,
    ) -> R {
        WINDOW_MANAGER_WINDOW_FACTORIES.with(f)
    }
    pub fn with_open_head<R>(
        f: impl FnOnce(&RefCell<Option<Rc<WindowManagerWindowNode>>>) -> R,
    ) -> R {
        WINDOW_MANAGER_OPEN_HEAD.with(f)
    }
    pub fn with_open_tail<R>(
        f: impl FnOnce(&RefCell<Option<Rc<WindowManagerWindowNode>>>) -> R,
    ) -> R {
        WINDOW_MANAGER_OPEN_TAIL.with(f)
    }
    pub fn with_closed_head<R>(
        f: impl FnOnce(&RefCell<Option<Rc<WindowManagerWindowNode>>>) -> R,
    ) -> R {
        WINDOW_MANAGER_CLOSED_HEAD.with(f)
    }
    pub fn with_focus_window<R>(f: impl FnOnce(&RefCell<Option<Rc<dyn Window3D>>>) -> R) -> R {
        WINDOW_MANAGER_FOCUS_WINDOW.with(f)
    }
    pub fn blink_time() -> f32 {
        WINDOW_MANAGER_BLINK_TIME.with(Cell::get)
    }
    pub fn set_blink_time(value: f32) {
        WINDOW_MANAGER_BLINK_TIME.with(|cell| cell.set(value));
    }
    pub fn with_interface_materials<R>(
        f: impl FnOnce(&RefCell<Option<Rc<ModelLibraries>>>) -> R,
    ) -> R {
        WINDOW_MANAGER_INTERFACE_MATERIALS.with(f)
    }
    pub fn with_window_events<R>(
        f: impl FnOnce(&RefCell<Option<Rc<WindowManagerWindowEvents>>>) -> R,
    ) -> R {
        WINDOW_MANAGER_WINDOW_EVENTS.with(f)
    }
    pub fn draw() {
        WINDOW_MANAGER_DRAWING.set(true);
        Self::begin_draw();
        WireControls::begin();
        ButtonIcons::load();

        let list = WindowManagerDrawList::new();
        let mut node = Self::open_head();
        while let Some(current) = node {
            if let Some(window) = current.window()
                && window.window3_d_base().parent().is_none()
                && window.window3_d_base().visible.get()
            {
                list.add(&window);
            }
            node = current.next();
        }
        let windows = list.windows.borrow().clone();
        for layer in 0..Self::WINDOW_LAYERS {
            for window in &windows {
                if window.window3_d_base().layer.get() == layer {
                    Self::draw_anchored(window);
                }
            }
        }

        ButtonIcons::flush();
        WireControls::flush();
        Font::flush();
        Mouse::update();
        Self::end_draw();
        WINDOW_MANAGER_DRAWING.set(false);
    }
    pub fn layout_origin() -> Vec2 {
        let camera = Self::camera();
        let base = camera.engine_camera_base();
        base.center.get()
            - Vec2::new(
                DisplayManager::layout_width() as f32,
                DisplayManager::layout_height() as f32,
            ) * 0.5
    }
    pub fn unanchored(point: Vec3) -> Vec3 {
        let (shift_x, shift_y) = WINDOW_MANAGER_SHIFT.get();
        let camera = Self::camera();
        let base = camera.engine_camera_base();
        Vec3::new(
            point.x - shift_x as f32 * point.z / base.pixels_per_unit.get().x,
            point.y - shift_y as f32 * point.z / base.pixels_per_unit.get().y,
            point.z,
        )
    }
    pub fn draw_anchored(window: &Rc<dyn Window3D>) {
        if window.as_control().is_some_and(|control| {
            Self::WHOLE_WINDOW_MODELS.iter().any(|model| {
                eq_ignore_case(&control.window_control_base().model_file.borrow(), model)
            })
        }) {
            return Self::with_whole_window(|| window.draw());
        }
        Self::with_own_anchor(window, || window.draw());
    }
    pub fn anchor_of(window: &Rc<dyn Window3D>) -> Option<Vec2> {
        let bar = window
            .window3_d_base()
            .parent()
            .and_then(|parent| NeuroNetMainButton::cast_window(&parent));
        bar.and_then(|bar| bar.anchor_of(window))
            .or_else(|| window.anchor())
    }
    pub fn resolved_anchor(window: &Rc<dyn Window3D>) -> Vec2 {
        let mut current = Some(window.clone());
        while let Some(window) = current {
            if let Some(anchor) = Self::anchor_of(&window) {
                return anchor;
            }
            current = window.window3_d_base().parent();
        }
        anchor::CENTRE
    }
    pub fn with_anchor<R>(anchor: Vec2, f: impl FnOnce() -> R) -> R {
        let shift: (i32, i32) = anchor::shift(anchor).into();
        let previous = WINDOW_MANAGER_SHIFT.get();
        if shift == previous {
            return f();
        }
        Self::shift_camera(shift);
        let result = f();
        Self::shift_camera(previous);
        result
    }
    pub fn with_own_anchor<R>(window: &Rc<dyn Window3D>, f: impl FnOnce() -> R) -> R {
        match Self::anchor_of(window) {
            Some(anchor) => Self::with_anchor(anchor, f),
            None => f(),
        }
    }
    pub fn anchored<R>(window: &Rc<dyn Window3D>, f: impl FnOnce() -> R) -> R {
        Self::with_anchor(Self::resolved_anchor(window), f)
    }
    fn with_whole_window<R>(f: impl FnOnce() -> R) -> R {
        Self::set_pane(DisplayManager::window_pane());
        let result = f();
        Self::shift_camera(WINDOW_MANAGER_SHIFT.get());
        result
    }
    fn shift_camera(shift: (i32, i32)) {
        WINDOW_MANAGER_SHIFT.set(shift);
        Self::set_pane(ViewPane::new(
            shift.0,
            shift.1,
            DisplayManager::screen_width() - 1 + shift.0,
            DisplayManager::screen_height() - 1 + shift.1,
        ));
    }
    fn set_pane(pane: ViewPane) {
        let drawing = WINDOW_MANAGER_DRAWING.get();
        if drawing {
            WireControls::flush();
            WireControls::begin();
        }
        Self::camera().set_pane(pane);
        if drawing {
            let camera = Self::get_camera();
            OpenGl::set_viewport_to_camera(Some(&camera));
            OpenGl::set_camera(Some(&camera));
        }
    }
    pub fn begin_draw() {
        OpenGl::disable(GlCapability::Lighting);
        OpenGl::disable(GlCapability::Texture2D);
        OpenGl::disable(GlCapability::CullFace);
        OpenGl::disable(GlCapability::DepthTest);
        OpenGl::disable(GlCapability::Fog);
        let camera = Self::get_camera();
        OpenGl::set_viewport_to_camera(Some(&camera));
        OpenGl::set_camera(Some(&camera));
        RenderHost::batcher().set_sorting(false);
        EngineLightBase::disable_all();
        let pipeline = RenderHost::pipeline();
        pipeline.borrow_mut().states().ambient = 0xFFFFFFFF;
        pipeline.borrow_mut().states().dither_enable = false;
    }
    pub fn end_draw() {
        RenderHost::batcher().set_sorting(true);
    }
    pub fn has_capture() -> bool {
        Self::capturing_window().is_some()
    }
    pub fn draw_children(window: &Rc<dyn Window3D>) {
        window.draw_own();
    }
    pub fn get_blink_time() -> f32 {
        Self::blink_time() / Self::BLINK_PERIOD
    }
    pub fn reset_blink() {
        Self::set_blink(false);
        Self::set_blink_time(Self::BLINK_PERIOD * 0.5);
    }
    pub fn initialize(width: i32, height: i32) {
        for (camera, pane) in [
            (Self::camera(), ViewPane::new(0, 0, width - 1, height - 1)),
            (Self::whole_window_camera(), DisplayManager::window_pane()),
        ] {
            camera.set_viewport(pane);
            camera.set_clip(
                CameraDistances::INTERFACE_Z_NEAR,
                CameraDistances::INTERFACE_Z_FAR,
            );
            camera.set_fov_x(Self::INTERFACE_FOV_X);
        }

        if Self::with_window_events(|events| events.borrow().is_none()) {
            let window_events = WindowManagerWindowEvents::new();
            Self::with_window_events(|events| *events.borrow_mut() = Some(window_events));
        }

        Mouse::load_cursors();
        WireControls::startup();

        const INTERFACE_MATERIALS: &str = "interface\\interface.generic.vms";
        if let Some(archive) = DataFolder::open_archive(INTERFACE_MATERIALS) {
            let materials = ModelLibraryRegister::load_from(
                &archive.root(),
                Some(INTERFACE_MATERIALS),
                true,
                -1,
            );
            Self::with_interface_materials(|interface_materials| {
                *interface_materials.borrow_mut() = materials
            });
        }
    }
    pub fn shutdown() {
        Self::set_focus(None);
        Self::set_capture(None);
        Self::remove_closed();

        let mut node = Self::open_head();
        while let Some(current) = node {
            let next = current.next();
            if let Some(window) = current.window() {
                Self::close(&window);
            }
            node = next;
        }
        Self::remove_closed();
        let mut node = Self::with_open_head(RefCell::take);
        while let Some(current) = node {
            node = current.next.take();
            current.previous.take();
        }
        Self::with_open_tail(RefCell::take);

        ModelCache::instance().release();
        let mut materials = Self::with_interface_materials(RefCell::take);
        ModelLibraryRegister::release(&mut materials);
        Mouse::shutdown();
        WireControls::shutdown();

        if let Some(events) = Self::with_window_events(RefCell::take) {
            events.delete();
        }
    }
    pub fn set_focus(window: Option<Rc<dyn Window3D>>) {
        Self::with_focus_window(|focus| focus.replace(window));
    }
    pub fn set_capture_window3_d(window: Rc<dyn Window3D>) {
        Self::release_capture(Some(&window));
        *window.window3_d_base().next_capture.borrow_mut() = Self::capture();
        Self::set_capture(Some(window));
    }
    pub fn release_capture(window: Option<&Rc<dyn Window3D>>) {
        let mut last: Option<Rc<dyn Window3D>> = None;
        let mut node = Self::capture();
        while let Some(current) = node {
            let next = current.window3_d_base().next_capture.borrow().clone();
            if same_window(Some(&current), window) {
                match last {
                    Some(last) => *last.window3_d_base().next_capture.borrow_mut() = next,
                    None => Self::set_capture(next),
                }
                current.window3_d_base().next_capture.take();
                return;
            }
            last = Some(current);
            node = next;
        }
    }
    pub fn find_by_type(r#type: Option<&str>) -> Option<Rc<dyn Window3D>> {
        let r#type = r#type?;
        Self::find_open(|window| {
            window
                .window3_d_base()
                .r#type
                .borrow()
                .as_deref()
                .is_some_and(|name| eq_ignore_case(name, r#type))
        })
    }
    pub fn find(name: Option<&str>) -> Option<Rc<dyn Window3D>> {
        Self::find_open(
            |window| match (window.window3_d_base().name.borrow().as_deref(), name) {
                (Some(window_name), Some(name)) => eq_ignore_case(window_name, name),
                (None, None) => true,
                _ => false,
            },
        )
    }
    pub fn get_camera() -> Rc<dyn IRenderCamera> {
        Self::camera()
    }
    pub fn create_window(
        name: Option<String>,
        r#type: Option<String>,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> Option<Rc<dyn Window3D>> {
        let r#type = r#type?;
        let factory =
            Self::with_window_factories(|factories| factories.borrow().get(&r#type).cloned())?;

        let window = factory();
        *window.window3_d_base().r#type.borrow_mut() = Some(r#type);
        if !window.setup(parent, setup) {
            window.delete();
            return None;
        }
        window.window3_d_base().set_name(name);
        Some(window)
    }
    pub fn require_new_window<T: WindowCast + ?Sized>(
        name: Option<&str>,
        r#type: &str,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> Rc<T> {
        let window = Self::create_window(
            name.map(str::to_string),
            Some(r#type.to_string()),
            parent,
            setup,
        )
        .unwrap_or_else(|| panic!("The {type} window could not be made."));
        T::cast_window(&window).unwrap_or_else(|| {
            panic!(
                "Unable to cast the {type} window to {}.",
                std::any::type_name::<T>()
            )
        })
    }
    pub fn open(window: Option<&Rc<dyn Window3D>>) {
        Self::append_node(window.cloned());
    }
    pub fn close(window: &Rc<dyn Window3D>) {
        let base = window.window3_d_base();
        if base.is_closed.get() {
            return;
        }
        base.is_closed.set(true);

        if same_window(
            Self::with_focus_window(|focus| focus.borrow().clone()).as_ref(),
            Some(window),
        ) {
            Self::set_focus(None);
        }
        if same_window(Self::capture().as_ref(), Some(window)) {
            Self::set_capture(None);
        }
        if same_window(Self::mouse_over().as_ref(), Some(window)) {
            Self::set_mouse_over(None);
        }

        let Some(node) = Self::find_node(Some(window)) else {
            return;
        };

        Self::set_parent(Some(window), None);
        node.window.take();
        let closed = Self::with_closed_head(|head| head.replace(Some(node.clone())));
        *node.next_closed.borrow_mut() = closed;
    }
    pub fn resize(width: i32, height: i32) {
        WINDOW_MANAGER_SHIFT.set((0, 0));
        Self::camera().set_pane(ViewPane::new(0, 0, width - 1, height - 1));
        Self::whole_window_camera().set_pane(DisplayManager::window_pane());
    }
    pub fn set_parent(window: Option<&Rc<dyn Window3D>>, parent: Option<Rc<dyn Window3D>>) {
        if let Some(window) = window {
            let base = window.window3_d_base();
            let old_parent = base.parent();
            if !same_window(old_parent.as_ref(), parent.as_ref()) {
                if let Some(old_parent) = old_parent {
                    old_parent.window3_d_base().base.unlink(Some(window));
                }
                base.set_parent(parent.as_ref());
                if let Some(parent) = parent {
                    parent.window3_d_base().base.link(window.clone());
                }
            }
        }
    }
    pub fn update(delta_time: f64) {
        Self::set_blink_time(Self::blink_time() + delta_time as f32);
        while Self::blink_time() > Self::BLINK_PERIOD {
            Self::set_blink_time(Self::blink_time() - Self::BLINK_PERIOD);
            Self::set_blink(!Self::blink());
        }

        ToolTip::update_f64(delta_time);
        Rollover::update_f64(delta_time);

        let window = if Mouse::is_enabled() {
            Self::find_mouse_window()
        } else {
            None
        };
        let mouse_over = Self::mouse_over();
        if !same_window(mouse_over.as_ref(), window.as_ref()) {
            if let Some(mouse_over) = mouse_over {
                mouse_over.on_mouse_leave(Self::mouse_position());
            }
            Self::set_mouse_over(window.clone());
            if let Some(window) = window {
                window.on_mouse_enter(Self::mouse_position());
                window.on_mouse_over(Self::mouse_position());
            }
        }

        if Self::modal_count() != 0
            && let Some(window) = Self::capturing_window()
        {
            Self::anchored(&window, || update_window(&window));
            Self::remove_closed();
            return;
        }

        let mut node = Self::open_head();
        while let Some(current) = node {
            if let Some(top) = current.window()
                && top.window3_d_base().parent().is_none()
            {
                Self::with_own_anchor(&top, || update_window(&top));
            }
            node = current.next();
        }
        Self::remove_closed();
    }
    pub fn destroy(window: Option<&Rc<dyn Window3D>>) {
        if let Some(window) = window {
            let mut child = window.window3_d_base().child();
            while let Some(current) = child {
                let next = current.window3_d_base().next();
                Self::destroy(Some(&current));
                child = next;
            }
            window.on_close();
            window.delete();
        }
    }
    pub fn find_window() -> Option<Rc<dyn Window3D>> {
        let mut found: Option<Rc<dyn Window3D>> = None;
        let mut found_order = -1;
        let mut node = Self::open_head();
        while let Some(current) = node {
            node = current.next();
            let Some(window) = current.window().filter(is_pickable) else {
                continue;
            };
            if !Self::is_shown(Some(&window)) {
                continue;
            }

            let order = Self::get_order(&window);
            if (order > found_order
                || order == found_order
                    && found
                        .as_ref()
                        .is_some_and(|found| depth(&window) > depth(found)))
                && Self::anchored(&window, || window.hit_test(Self::mouse_position()))
            {
                found = Some(window);
                found_order = order;
            }
        }
        found
    }
    pub fn find_window_owner(owner: Option<&Rc<dyn Window3D>>) -> Option<Rc<dyn Window3D>> {
        let mut found: Option<Rc<dyn Window3D>> = None;
        let mut found_order = -1;
        let mut node = Self::open_head();
        while let Some(current) = node {
            node = current.next();
            let Some(window) = current.window().filter(is_pickable) else {
                continue;
            };
            if !window.is_descendant_of(owner) && !same_window(Some(&window), owner) {
                continue;
            }

            let order = Self::get_order(&window);
            let nearer = if order > found_order {
                Self::is_shown(Some(&window))
            } else {
                order == found_order
                    && found
                        .as_ref()
                        .is_some_and(|found| depth(&window) > depth(found))
            };
            if nearer && Self::anchored(&window, || window.hit_test(Self::mouse_position())) {
                found = Some(window);
                found_order = order;
            }
        }
        found
    }
    pub fn mouse_over() -> Option<Rc<dyn Window3D>> {
        WINDOW_MANAGER_MOUSE_OVER.with(|cell| cell.borrow().clone())
    }
    pub fn set_mouse_over(value: Option<Rc<dyn Window3D>>) {
        WINDOW_MANAGER_MOUSE_OVER.with(|cell| *cell.borrow_mut() = value);
    }
    pub fn capture() -> Option<Rc<dyn Window3D>> {
        WINDOW_MANAGER_CAPTURE.with(|cell| cell.borrow().clone())
    }
    pub fn set_capture(value: Option<Rc<dyn Window3D>>) {
        WINDOW_MANAGER_CAPTURE.with(|cell| *cell.borrow_mut() = value);
    }
    pub fn blink() -> bool {
        WINDOW_MANAGER_BLINK.with(Cell::get)
    }
    pub fn set_blink(value: bool) {
        WINDOW_MANAGER_BLINK.with(|cell| cell.set(value));
    }
    pub fn mouse_position() -> Vec3 {
        let Some(mouse) = WINDOW_MANAGER_MOUSE_PIXEL.get() else {
            return Vec3::new(0.0, 0.0, -1.0);
        };
        let camera = Self::camera();
        let point = camera.screen_to_view(Vec2::new(mouse.x as f32, mouse.y as f32));
        let mut direction = camera.engine_camera_base().transform.get().matrix3 * point;
        direction = direction.normalize();
        direction
    }
    pub fn find_node(window: Option<&Rc<dyn Window3D>>) -> Option<Rc<WindowManagerWindowNode>> {
        let mut node = Self::open_head();
        while let Some(current) = node {
            if same_window(current.window().as_ref(), window) {
                return Some(current);
            }
            node = current.next();
        }
        None
    }
    pub fn append_node(window: Option<Rc<dyn Window3D>>) {
        let node = WindowManagerWindowNode::new();
        *node.window.borrow_mut() = window;
        let tail = Self::with_open_tail(|tail| tail.replace(Some(node.clone())));
        match &tail {
            Some(tail) => *tail.next.borrow_mut() = Some(node.clone()),
            None => Self::with_open_head(|head| *head.borrow_mut() = Some(node.clone())),
        }
        *node.previous.borrow_mut() = tail;
    }
    pub fn remove_closed() {
        let mut node = Self::with_closed_head(RefCell::take);
        while let Some(current) = node {
            let next_closed = current.next_closed.take();
            let previous = current.previous.borrow().clone();
            let next = current.next();
            match &previous {
                Some(previous) => *previous.next.borrow_mut() = next.clone(),
                None => Self::with_open_head(|head| *head.borrow_mut() = next.clone()),
            }
            match &next {
                Some(next) => *next.previous.borrow_mut() = previous,
                None => Self::with_open_tail(|tail| *tail.borrow_mut() = previous),
            }
            node = next_closed;
        }
    }
    pub fn update_mouse_position() {
        WINDOW_MANAGER_MOUSE_PIXEL.set(Some(Mouse::position()));
    }
    pub fn is_shown(window: Option<&Rc<dyn Window3D>>) -> bool {
        let mut current = window.cloned();
        while let Some(window) = current {
            if !window.window3_d_base().visible.get() {
                return false;
            }
            current = window.window3_d_base().parent();
        }
        true
    }
    pub fn get_order(window: &Rc<dyn Window3D>) -> i32 {
        let mut order = window.get_pick_order();
        if order == 0 {
            let mut current = Some(window.clone());
            while let Some(window) = current {
                order += 1;
                current = window.window3_d_base().parent();
            }
        }
        order
    }
    pub fn find_mouse_window() -> Option<Rc<dyn Window3D>> {
        let capture = Self::capture();
        if capture.is_none() {
            return Self::find_window();
        }

        Self::find_window_owner(capture.as_ref()).or_else(Self::capture)
    }
    pub fn set_mouse_over_window3_d(window: Option<Rc<dyn Window3D>>) {
        let mouse_over = Self::mouse_over();
        if !same_window(mouse_over.as_ref(), window.as_ref()) {
            if let Some(mouse_over) = mouse_over {
                Self::anchored(&mouse_over, || {
                    mouse_over.on_mouse_leave(Self::mouse_position())
                });
            }
            Self::set_mouse_over(window.clone());
            if let Some(window) = &window {
                Self::anchored(window, || window.on_mouse_enter(Self::mouse_position()));
            }
        }
        if let Some(window) = window {
            Self::anchored(&window, || window.on_mouse_over(Self::mouse_position()));
        }
    }
    pub fn key_event(state: &Rc<dyn KeyMapState>) -> bool {
        let state = state.key_map_state_base();
        let key = WindowKey {
            released: !state.down.get(),
            down: state.down.get(),
        };

        if let Some(focus) = Self::with_focus_window(|focus| focus.borrow().clone()) {
            return focus.on_key(state.key.get(), key);
        }

        Self::find_open(|window| window.on_key(state.key.get(), key)).is_some()
    }
}

#[derive(Default)]
pub struct WindowManagerWindowNode {
    pub this: Weak<Self>,
    pub previous: RefCell<Option<Rc<WindowManagerWindowNode>>>,
    pub next: RefCell<Option<Rc<WindowManagerWindowNode>>>,
    pub window: RefCell<Option<Rc<dyn Window3D>>>,
    pub next_closed: RefCell<Option<Rc<WindowManagerWindowNode>>>,
}

impl WindowManagerWindowNode {
    pub fn window(&self) -> Option<Rc<dyn Window3D>> {
        self.window.borrow().clone()
    }
    pub fn next(&self) -> Option<Rc<WindowManagerWindowNode>> {
        self.next.borrow().clone()
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            previous: RefCell::new(Default::default()),
            next: RefCell::new(Default::default()),
            window: RefCell::new(Default::default()),
            next_closed: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

#[derive(Default)]
pub struct WindowManagerDrawList {
    pub this: Weak<Self>,
    pub count: Cell<i32>,
    pub windows: RefCell<Vec<Rc<dyn Window3D>>>,
}

impl WindowManagerDrawList {
    pub const MAX_WINDOWS: i32 = 1024;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            count: Cell::new(0),
            windows: RefCell::new(Vec::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn add(&self, window: &Rc<dyn Window3D>) {
        let order = window.window3_d_base().z_order.get();
        if order == 0 {
            WindowManager::draw_anchored(window);
            return;
        }
        if self.count.get() >= Self::MAX_WINDOWS {
            return;
        }

        let mut windows = self.windows.borrow_mut();
        let mut index = windows.len();
        if windows
            .last()
            .is_some_and(|last| order <= last.window3_d_base().z_order.get())
        {
            index = windows
                .iter()
                .position(|other| {
                    let other_order = other.window3_d_base().z_order.get();
                    order < other_order || order == other_order && depth(window) < depth(other)
                })
                .unwrap_or(index);
        }
        windows.insert(index, window.clone());
        self.count.set(self.count.get() + 1);
    }
}

#[derive(Default)]
pub struct WindowManagerWindowEvents {
    pub this: Weak<Self>,
}

impl WindowManagerWindowEvents {
    pub fn new() -> Rc<Self> {
        let events = Rc::new_cyclic(|this| Self { this: this.clone() });
        for event in HANDLED_EVENTS {
            events.add(event);
        }
        events
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        self.remove_all();
        <dyn EventIHandler>::destruct(&self.event_handler_rc());
    }
    pub fn button(&self, event: UserCommand) -> bool {
        let button_event = WindowEvent::new();
        button_event.key.set(VirtualKey(
            KeyMap::KEY_BUTTON0.0 - (event.0 - UserCommand::Button0.0),
        ));
        let state = KeyMap::state();
        let state = state.key_map_state_base();
        button_event.r#type.set(if !state.down.get() {
            WindowEventType::Released
        } else if state.double_click.get() {
            WindowEventType::DoubleClicked
        } else {
            WindowEventType::Pressed
        });

        let mut handled = false;
        let mut window = WindowManager::capture();
        while let Some(current) = window.filter(|_| !handled) {
            let next = current.window3_d_base().next_capture.borrow().clone();
            let target = WindowManager::find_window_owner(Some(&current));
            if let Some(target) = &target {
                handled = WindowManager::anchored(target, || target.on_mouse_button(&button_event));
            }
            if !handled && !same_window(target.as_ref(), Some(&current)) {
                handled =
                    WindowManager::anchored(&current, || current.on_mouse_button(&button_event));
            }
            window = next;
        }
        if !handled && let Some(target) = WindowManager::find_window() {
            handled = WindowManager::anchored(&target, || target.on_mouse_button(&button_event));
        }
        handled
    }
    pub fn r#move(&self) -> bool {
        WindowManager::update_mouse_position();
        let window = WindowManager::find_mouse_window();
        WindowManager::set_mouse_over_window3_d(window.clone());
        window.is_some()
    }
    pub fn wheel(&self) -> bool {
        let window = WindowManager::capture().or_else(WindowManager::find_window);
        window.is_some_and(|window| WindowManager::anchored(&window, || window.on_mouse_wheel()))
    }
    pub fn character(&self) -> bool {
        if let Some(focus) = WindowManager::with_focus_window(|focus| focus.borrow().clone()) {
            return focus.on_character();
        }

        WindowManager::find_open(|window| window.on_character()).is_some()
    }
}

impl EventIHandler for WindowManagerWindowEvents {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        match event {
            UserCommand::Button0
            | UserCommand::Button1
            | UserCommand::Button2
            | UserCommand::Button3
            | UserCommand::Button4
            | UserCommand::Button5
            | UserCommand::Button6
            | UserCommand::Button7 => self.button(event),
            UserCommand::Move => self.r#move(),
            UserCommand::Wheel => self.wheel(),
            UserCommand::Key => WindowManager::key_event(&KeyMap::state()),
            UserCommand::Character => self.character(),
            _ => false,
        }
    }
}
