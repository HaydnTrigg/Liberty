use crate::bases::LocationController;
use crate::common::FrameTiming;
use crate::common::Letterbox;
use crate::common::ResourceStrings;
use crate::common::TextAlignment;
use crate::common::utf16_length;
use crate::flight::HudReceiver;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceColors;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::TextControl;
use crate::interface::TextSpec;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::WindowManager;
use crate::interface::window_control_delete;
use crate::interface::window3_d_setup;
use crate::screens::MissionObjectiveWindow;
use crate::screens::NeuroNet;
use crate::screens::Player;
use crate::screens::create_window;
use crate::screens::current;
use crate::screens::to_upper_invariant;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_game::FormatArgument;
use liberty_game::ResourceFormat;
use liberty_game::common::StringId;
use liberty_game::common::Universe;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static NEURO_NET_ARRIVAL_TEXT_WINDOW: RefCell<Option<Rc<NeuroNetArrivalText>>> = RefCell::new(Default::default());
}

pub struct NeuroNetArrivalText {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    text: RefCell<Option<Rc<dyn TextControl>>>,
    pub show_time_left: Cell<f32>,
    pub delay: Cell<f32>,
    pub shows_system_name: Cell<bool>,
}

impl NeuroNetArrivalText {
    pub fn with_window<R>(f: impl FnOnce(&RefCell<Option<Rc<NeuroNetArrivalText>>>) -> R) -> R {
        NEURO_NET_ARRIVAL_TEXT_WINDOW.with(f)
    }
    pub const IDS_ARRIVAL_PLACE: StringId = StringId(1372);
    pub const IDS_ARRIVAL_SYSTEM: StringId = StringId(1373);
    pub const IDS_ARRIVAL_SYSTEM_REGION: StringId = StringId(1374);
    pub const TYPE_INTERVAL_MILLISECONDS: i32 = 60;
    pub const IDS_FIRST_LIBERTY_SYSTEM: StringId = StringId(196609);
    pub const IDS_LAST_LIBERTY_SYSTEM: StringId = StringId(196613);
    pub const IDS_FIRST_BRETONIA_SYSTEM: StringId = StringId(196614);
    pub const IDS_LAST_BRETONIA_SYSTEM: StringId = StringId(196619);
    pub const IDS_FIRST_RHEINLAND_SYSTEM: StringId = StringId(196620);
    pub const IDS_LAST_RHEINLAND_SYSTEM: StringId = StringId(196625);
    pub const IDS_FIRST_KUSARI_SYSTEM: StringId = StringId(196626);
    pub const IDS_LAST_KUSARI_SYSTEM: StringId = StringId(196632);
    pub const IDS_LIBERTY: StringId = StringId(1249);
    pub const IDS_BRETONIA: StringId = StringId(1250);
    pub const IDS_KUSARI: StringId = StringId(1251);
    pub const IDS_RHEINLAND: StringId = StringId(1252);
    pub fn new() -> Rc<Self> {
        let window = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            text: RefCell::new(None),
            show_time_left: Cell::new(0.0),
            delay: Cell::new(0.0),
            shows_system_name: Cell::new(false),
        });
        Self::with_window(|cell| *cell.borrow_mut() = Some(window.clone()));
        window
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn text(&self) -> Rc<dyn TextControl> {
        current(&self.text).expect("The arrival text window has no text.")
    }

    pub fn show_base(&self, time: f32) {
        if !Player::is_docked() {
            return;
        }
        self.shows_system_name.set(false);
        let base_name = LocationController::instance().get_base_name();
        let system_name = Self::get_system_name();
        if base_name == StringId::None || system_name == StringId::None {
            return;
        }
        let result = Self::set_two_names(
            &self.text(),
            Self::IDS_ARRIVAL_PLACE,
            base_name,
            system_name,
        );
        let length = utf16_length(&result);
        if time > 0.0 {
            let delay = time
                - (length as f32 * (Self::TYPE_INTERVAL_MILLISECONDS as f32 / 1000.0)
                    + self.show_time_left.get());
            self.delay.set(if delay < 0.0 { 0.0 } else { delay });
        }
    }
    pub fn show_system_bool(&self, delayed: bool) {
        self.shows_system_name.set(true);
        let system_name = Self::get_system_name();
        let region_name = Self::get_region_name(system_name);
        if system_name == StringId::None {
            return;
        }
        if region_name != StringId::None {
            Self::set_two_names(
                &self.text(),
                Self::IDS_ARRIVAL_SYSTEM_REGION,
                system_name,
                region_name,
            );
        } else {
            let format_text = ResourceStrings::load(Self::IDS_ARRIVAL_SYSTEM, 64);
            let system_name_text = ResourceStrings::load(system_name, NeuroNet::BUFFER_SIZE / 2);
            let result = to_upper_invariant(&ResourceFormat::format_wide(
                &format_text,
                &[FormatArgument::Text(system_name_text)],
            ));
            self.text().replace_text(Some(&result));
            self.delay.set(2.0);
        }
        if delayed {
            self.delay.set(2.0);
        }
    }
    pub fn show_location(&self, name: StringId) {
        self.shows_system_name.set(false);
        let system_name = Self::get_system_name();
        if name == StringId::None || system_name == StringId::None {
            return;
        }
        Self::set_two_names(&self.text(), Self::IDS_ARRIVAL_PLACE, name, system_name);
        self.delay.set(2.0);
    }
    pub fn is_shown(&self) -> bool {
        self.text().window3_d_base().visible.get()
    }
    pub fn show_base_arrival(time: f32) {
        if let Some(window) = Self::get_window() {
            window.show_base(time);
        }
    }
    pub fn show_system() {
        if let Some(window) = Self::get_window() {
            window.show_system_bool(false);
        }
    }
    pub fn show_system_delayed() {
        if let Some(window) = Self::get_window() {
            window.show_system_bool(true);
        }
    }
    pub fn show_arrival_location(name: StringId) {
        if let Some(window) = Self::get_window() {
            window.show_location(name);
        }
    }
    pub fn show_string(time: f32, ids: StringId) {
        if let Some(window) = Self::get_window() {
            window.delay.set(time);
            window.shows_system_name.set(false);
            window.text().replace_text_ids(ids);
        }
    }
    pub fn finish() {
        if let Some(window) = Self::with_window(current) {
            if window.delay.get() > 0.0 {
                if window.delay.get() > 1.0 {
                    window.delay.set(1.0);
                }
            } else {
                WindowManager::destroy(Some(&window.window3_d_rc()));
            }
        }
    }
    pub fn close_window() {
        WindowManager::destroy(
            Self::with_window(current)
                .map(|window| window.window3_d_rc())
                .as_ref(),
        );
    }
    pub fn get_region_name(system_name: StringId) -> StringId {
        if (Self::IDS_FIRST_LIBERTY_SYSTEM..=Self::IDS_LAST_LIBERTY_SYSTEM).contains(&system_name) {
            return Self::IDS_LIBERTY;
        }
        if (Self::IDS_FIRST_BRETONIA_SYSTEM..=Self::IDS_LAST_BRETONIA_SYSTEM).contains(&system_name)
        {
            return Self::IDS_BRETONIA;
        }
        if (Self::IDS_FIRST_RHEINLAND_SYSTEM..=Self::IDS_LAST_RHEINLAND_SYSTEM)
            .contains(&system_name)
        {
            return Self::IDS_RHEINLAND;
        }
        if (Self::IDS_FIRST_KUSARI_SYSTEM..=Self::IDS_LAST_KUSARI_SYSTEM).contains(&system_name) {
            return Self::IDS_KUSARI;
        }
        StringId::None
    }
    pub fn get_system_name() -> StringId {
        Universe::get_system(Player::system()).map_or(StringId::None, |system| system.get_name())
    }
    pub fn set_two_names(
        text: &Rc<dyn TextControl>,
        ids_format: StringId,
        ids_first_name: StringId,
        ids_second_name: StringId,
    ) -> String {
        let format_text = ResourceStrings::load(ids_format, 64);
        let first_name = ResourceStrings::load(ids_first_name, NeuroNet::BUFFER_SIZE / 2);
        let second_name = ResourceStrings::load(ids_second_name, NeuroNet::BUFFER_SIZE / 2);
        let result = to_upper_invariant(&ResourceFormat::format_wide(
            &format_text,
            &[
                FormatArgument::Text(first_name),
                FormatArgument::Text(second_name),
            ],
        ));
        text.replace_text(Some(&result));
        result
    }
    pub fn get_window() -> Option<Rc<NeuroNetArrivalText>> {
        if Self::with_window(current).is_none() {
            create_window::<NeuroNetArrivalText>("NN_ArrivalText", "NN_ArrivalText", None, None);
        }
        Self::with_window(current)
    }
}

impl LinkTree<dyn Window3D> for NeuroNetArrivalText {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for NeuroNetArrivalText {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        Self::with_window(|cell| *cell.borrow_mut() = None);
        window_control_delete(self);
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
            Some("ArrivalText"),
            TextSpec {
                font: Some("PageHeader"),
                position: Vector::new(-0.45, 0.24, 0.0),
                hardpoint: None,
                width: 0.95,
                height: 0.06,
                ids: StringId::None,
                justification: TextAlignment::Near,
                tool_tip: StringId::None,
            },
            true,
        );
        *self.text.borrow_mut() = Some(text.clone());
        text.set_custom_color(InterfaceColors::light_green(), true);
        text.hide();
        self.set_offset(Vector::new(0.0, 0.0, -1.0));
        self.move_to(self.window3_d_base().transform.get().translation);
        self.show_time_left.set(2.0);
        self.delay.set(4.0);
        window3_d_setup(self, parent, setup)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        if NeuroNet::is_window_open() {
            WindowManager::destroy(Some(&self.window3_d_rc()));
            return;
        }
        let text = self.text();
        let visible = &text.window3_d_base().visible;
        if self.shows_system_name.get() {
            if Letterbox::is_on() {
                text.hide();
                return;
            }
            if self.delay.get() <= 0.0 {
                text.show();
            }
        }
        let objective_shown = || MissionObjectiveWindow::with_instance(current).is_some();
        let shown = visible.get();
        if self.delay.get() <= 0.0
            && shown
            && (objective_shown() || HudReceiver::is_speaker_shown())
        {
            WindowManager::destroy(Some(&self.window3_d_rc()));
            return;
        }
        self.update_own();
        if !visible.get() {
            if !objective_shown() && !HudReceiver::is_speaker_shown() {
                self.delay
                    .set((self.delay.get() as f64 - FrameTiming::get_delta()) as f32);
                if self.delay.get() < 0.0 {
                    text.show();
                }
            }
        } else if !text.text_control_base().typing.get() {
            self.show_time_left
                .set((self.show_time_left.get() as f64 - FrameTiming::get_delta()) as f32);
            if self.show_time_left.get() < 0.0 {
                WindowManager::destroy(Some(&self.window3_d_rc()));
                return;
            }
        }
        if !shown && visible.get() {
            text.type_out(Self::TYPE_INTERVAL_MILLISECONDS as u32);
        }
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
    fn draw(&self) {
        crate::interface::window_control_draw(self)
    }
}

impl WindowControl for NeuroNetArrivalText {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
}

impl IDataViewOwner for NeuroNetArrivalText {}
