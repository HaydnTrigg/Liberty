use crate::ClientCensus;
use crate::ClientConfig;
use crate::ClientMain;
use crate::ConfigOption;
use crate::common::DisplayManager;
use crate::common::FrameTiming;
use crate::common::Letterbox;
use crate::common::Mouse;
use crate::common::ShapeMap;
use crate::common::ShapeMapBase;
use crate::flight::ClientGameObject;
use crate::flight::HudButton;
use crate::flight::HudContactList;
use crate::flight::HudCore;
use crate::flight::HudCruiseProgress;
use crate::flight::HudDamageIndicator;
use crate::flight::HudManeuvers;
use crate::flight::HudReceiver;
use crate::flight::HudStatus;
use crate::flight::HudSteer;
use crate::flight::HudTarget;
use crate::flight::HudTargetableObjects;
use crate::flight::HudWaypoint;
use crate::flight::IHudItem;
use crate::flight::PlayerControls;
use crate::flight::ShipKeyCommand;
use crate::flight::Space;
use crate::flight::StaticBlendMode;
use crate::interface::InterfaceSound;
use crate::interface::InterfaceSoundId;
use crate::interface::UserCommand;
use crate::interface::WindowManager;
use crate::screens::NeuroNet;
use crate::screens::Player;
use indexmap::IndexMap;
use liberty_engine::cameras::ViewPane;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_game::common::CensusScope;
use liberty_game::common::CensusWriter;
use liberty_game::common::EquippedObject;
use liberty_game::common::ObjectId;
use liberty_game::common::Ship;
use liberty_game::common::SpaceObject;
use liberty_game::server::InterfaceState;
use liberty_platform::FloatConversion;
use liberty_platform::IgnoreCase;
use liberty_platform::Log;
use liberty_platform::WindowMessage;
use liberty_rendering::interop::RenderHost;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

pub type HudItemFactory = Rc<dyn Fn(&mut IniReader) -> Rc<dyn IHudItem>>;

thread_local! {
    static HUD_ITEM_FACTORIES: RefCell<IndexMap<IgnoreCase, HudItemFactory>> = RefCell::new(Hud::initial_item_factories());
    static HUD_FIRST_ITEM: RefCell<Option<Rc<dyn IHudItem>>> = RefCell::new(Default::default());
    static HUD_LAST_ITEM: RefCell<Option<Rc<dyn IHudItem>>> = RefCell::new(Default::default());
    static HUD_FILE: RefCell<String> = RefCell::new("".to_string());
    static HUD_SHAPES: Rc<dyn ShapeMap> = Hud::initial_shapes();
    static HUD_INTERFACE_STATE: Cell<InterfaceState> = const { Cell::new(InterfaceState::Default) };
    static HUD_HIDDEN: Cell<bool> = Cell::new(Default::default());
    static HUD_STEER_TIME: Cell<f32> = Cell::new(Default::default());
    static HUD_STEERING: Cell<bool> = Cell::new(Default::default());
    static HUD_LEFT_BUTTON_PRESSED: Cell<bool> = Cell::new(Default::default());
    static HUD_STEER_START_X: Cell<f32> = Cell::new(Default::default());
    static HUD_STEER_START_Y: Cell<f32> = Cell::new(Default::default());
    static HUD_BUTTONS_SHOWN: Cell<bool> = Cell::new(Default::default());
}

pub struct Hud;

impl Hud {
    fn initial_item_factories() -> IndexMap<IgnoreCase, HudItemFactory> {
        let factories: [(&str, HudItemFactory); 12] = [
            ("Steer", Rc::new(|ini| HudSteer::new(ini))),
            ("Button", Rc::new(|ini| HudButton::new(ini))),
            ("Receiver", Rc::new(|ini| HudReceiver::new(ini))),
            ("ContactList", Rc::new(|_| HudContactList::new())),
            ("Core", Rc::new(|_| HudCore::new())),
            ("CruiseProgress", Rc::new(|_| HudCruiseProgress::new())),
            ("DamageIndicator", Rc::new(|_| HudDamageIndicator::new())),
            ("Maneuvers", Rc::new(|ini| HudManeuvers::new(ini))),
            ("Status", Rc::new(|_| HudStatus::new())),
            ("Target", Rc::new(|_| HudTarget::new())),
            (
                "Targetable_Objects",
                Rc::new(|_| HudTargetableObjects::new()),
            ),
            ("Waypoint", Rc::new(|_| HudWaypoint::new())),
        ];
        factories
            .into_iter()
            .map(|(name, factory)| (name.into(), factory))
            .collect()
    }
    fn first_item() -> Option<Rc<dyn IHudItem>> {
        Self::with_first_item(|cell| cell.borrow().clone())
    }
    fn items() -> impl Iterator<Item = Rc<dyn IHudItem>> {
        std::iter::successors(Self::first_item(), |item| item.next())
    }
    pub fn with_item_factories<R>(
        f: impl FnOnce(&RefCell<IndexMap<IgnoreCase, HudItemFactory>>) -> R,
    ) -> R {
        HUD_ITEM_FACTORIES.with(f)
    }
    pub fn with_first_item<R>(f: impl FnOnce(&RefCell<Option<Rc<dyn IHudItem>>>) -> R) -> R {
        HUD_FIRST_ITEM.with(f)
    }
    pub fn with_last_item<R>(f: impl FnOnce(&RefCell<Option<Rc<dyn IHudItem>>>) -> R) -> R {
        HUD_LAST_ITEM.with(f)
    }
    pub fn with_static_file<R>(f: impl FnOnce(&RefCell<String>) -> R) -> R {
        HUD_FILE.with(f)
    }
    fn initial_shapes() -> Rc<dyn ShapeMap> {
        ShapeMapBase::new_rc()
    }
    pub fn shapes() -> Rc<dyn ShapeMap> {
        HUD_SHAPES.with(Clone::clone)
    }
    pub const STEER_DELAY: f32 = 0.25;
    pub const STEER_DISTANCE: f32 = 50.0;
    pub fn static_interface_state() -> InterfaceState {
        HUD_INTERFACE_STATE.with(Cell::get)
    }
    pub fn set_static_interface_state(value: InterfaceState) {
        HUD_INTERFACE_STATE.with(|cell| cell.set(value));
    }
    pub fn hidden() -> bool {
        HUD_HIDDEN.with(Cell::get)
    }
    pub fn set_hidden(value: bool) {
        HUD_HIDDEN.with(|cell| cell.set(value));
    }
    pub fn steer_time() -> f32 {
        HUD_STEER_TIME.with(Cell::get)
    }
    pub fn set_steer_time(value: f32) {
        HUD_STEER_TIME.with(|cell| cell.set(value));
    }
    pub fn steering() -> bool {
        HUD_STEERING.with(Cell::get)
    }
    pub fn set_steering(value: bool) {
        HUD_STEERING.with(|cell| cell.set(value));
    }
    pub fn left_button_pressed() -> bool {
        HUD_LEFT_BUTTON_PRESSED.with(Cell::get)
    }
    pub fn set_left_button_pressed(value: bool) {
        HUD_LEFT_BUTTON_PRESSED.with(|cell| cell.set(value));
    }
    pub fn steer_start_x() -> f32 {
        HUD_STEER_START_X.with(Cell::get)
    }
    pub fn set_steer_start_x(value: f32) {
        HUD_STEER_START_X.with(|cell| cell.set(value));
    }
    pub fn steer_start_y() -> f32 {
        HUD_STEER_START_Y.with(Cell::get)
    }
    pub fn set_steer_start_y(value: f32) {
        HUD_STEER_START_Y.with(|cell| cell.set(value));
    }
    pub fn static_buttons_shown() -> bool {
        HUD_BUTTONS_SHOWN.with(Cell::get)
    }
    pub fn set_static_buttons_shown(value: bool) {
        HUD_BUTTONS_SHOWN.with(|cell| cell.set(value));
    }
    pub fn set_file(name: Option<&str>) {
        Self::with_static_file(|cell| *cell.borrow_mut() = name.unwrap_or("").to_string());
    }
    pub fn load() {
        let mut ini = IniReader::new();
        let file = Self::with_static_file(|cell| cell.borrow().clone());
        if ini.open(&file) {
            while ini.read_header() {
                if ini.is_header("HUD") {
                    while ini.read_value() {
                        if ini.is_value("shapes") {
                            Self::shapes().load(&ini.value());
                        } else if ini.is_value("static_txm") {
                            HudReceiver::static_texture().load(&ini.value());
                        } else if ini.is_value("static_blend") {
                            HudReceiver::set_static_blend(StaticBlendMode(
                                FloatConversion::float_to_int(ini.get_float(0)),
                            ));
                        }
                    }
                    continue;
                }

                let header = ini.header().to_string();
                let factory = Self::with_item_factories(|cell| {
                    cell.borrow()
                        .get(&IgnoreCase::from(header.as_str()))
                        .cloned()
                });
                match factory.map(|factory| factory(&mut ini)) {
                    None => Log::warning(&format!("HUD - unknown INI entry '{header}'")),
                    Some(item) if item.keep() => {
                        if let Some(last) = Self::with_last_item(|cell| cell.borrow().clone()) {
                            *last.item_state().next.borrow_mut() = Some(item.clone());
                        } else {
                            Self::with_first_item(|cell| *cell.borrow_mut() = Some(item.clone()));
                        }
                        Self::with_last_item(|cell| *cell.borrow_mut() = Some(item));
                    }
                    Some(item) => item.delete(),
                }
            }
        } else {
            Log::warning(&format!("hud file not found '{file}'"));
        }

        Self::set_hidden(false);
        Self::set_steer_time(0.0);
        Self::set_steering(false);
        Self::set_left_button_pressed(false);
        Self::set_steer_start_x(0.0);
        Self::set_steer_start_y(0.0);
    }
    pub fn unload() {
        HudReceiver::static_texture().release();
        let mut item = Self::first_item();
        while let Some(current) = item {
            item = current.next();
            current.delete();
        }
        Self::with_first_item(|cell| cell.take());
        Self::with_last_item(|cell| cell.take());
        Self::shapes().unload();
    }
    pub fn set_target(object: Option<&Rc<dyn SpaceObject>>) {
        for item in Self::items() {
            item.set_target(object);
        }
    }
    pub fn render(delta: f32) {
        RenderHost::batcher().set_sorting(false);
        for item in Self::items() {
            item.render(delta);
        }
        RenderHost::batcher().set_sorting(true);
    }
    pub fn target_object(id: ObjectId, sub_object: u16) {
        let command = ShipKeyCommand::new();
        command.event.set(UserCommand::SetTarget);
        command.target.set(id);
        command.sub_target.set(sub_object);
        Space::handle_key_command(&command);
    }
    pub fn get_object_count() -> i32 {
        if HudWaypoint::current().is_some_and(|waypoint| waypoint.get_object().is_some()) {
            1
        } else {
            0
        }
    }
    pub fn get_object(index: i32) -> Rc<dyn ClientGameObject> {
        if index == 0
            && let Some(waypoint) =
                HudWaypoint::current().and_then(|waypoint| waypoint.get_object())
        {
            return waypoint;
        }
        panic!("The HUD shows no object at the index.");
    }
    pub fn get_screen_rect(top_left: Vector, bottom_right: Vector) -> ViewPane {
        let mut rect = ViewPane::default();
        let mut screen = Vector::default();
        let camera = WindowManager::camera();
        if camera.point_to_screen(&mut screen.x, &mut screen.y, &mut screen.z, top_left) {
            rect.left = FloatConversion::float_to_int(screen.x);
            rect.top = FloatConversion::float_to_int(screen.y);
        }
        if camera.point_to_screen(&mut screen.x, &mut screen.y, &mut screen.z, bottom_right) {
            rect.right = FloatConversion::float_to_int(screen.x);
            rect.bottom = FloatConversion::float_to_int(screen.y);
        }
        rect
    }
    pub fn is_shown() -> bool {
        if NeuroNet::is_window_open() {
            return true;
        }
        !Self::hidden()
    }
    pub fn is_hidden() -> bool {
        !Self::is_shown()
    }
    pub fn toggle_hidden() {
        Self::set_hidden(!Self::hidden());
        InterfaceSound::play_or_restart(InterfaceSoundId::ToggleMouseFlight);
    }
    pub fn set_buttons_shown(shown: bool) {
        Self::set_static_buttons_shown(shown);
    }
    pub fn is_mouse_steering() -> bool {
        Self::steer_time() >= Self::STEER_DELAY
    }
    pub fn update_mouse_steering() {
        let ship = Ship::cast_game_object_2(
            Space::get_player()
                .and_then(|player| player.common_object())
                .as_ref(),
        );
        let behavior = ship.as_ref().and_then(|ship| ship.get_behavior_interface());
        let mut held = false;
        if let Some(behavior) = behavior {
            held = !behavior.port.get().steerable;
        }
        if Letterbox::is_on() || ship.is_some_and(|ship| ship.is_using_tradelane()) {
            held = true;
        }

        if (Mouse::left_down() || Self::hidden()) && !held {
            if !Self::left_button_pressed() && !Self::hidden() {
                return;
            }
            if !Self::steering() && WindowManager::mouse_over().is_some() {
                Self::set_steer_time(0.0);
                return;
            }
            if Self::steer_time() == 0.0 {
                Self::set_steer_start_x(Mouse::position().x as f32);
                Self::set_steer_start_y(Self::mouse_y());
            }
            Self::set_steer_time(Self::steer_time() + FrameTiming::get_delta() as f32);
            if Self::steer_time() >= Self::STEER_DELAY {
                let x = (Mouse::position().x as f32 - DisplayManager::screen_width() as f32 * 0.5)
                    / (DisplayManager::layout_width() as f32 * 0.5);
                let y = (Self::mouse_y() - DisplayManager::screen_height() as f32 * 0.5)
                    / (DisplayManager::layout_height() as f32 * 0.5);
                PlayerControls::set_direction(x, y, 0.0);
                Self::set_steering(true);
            } else {
                let moved_x = Mouse::position().x as f32 - Self::steer_start_x();
                let moved_y = Self::mouse_y() - Self::steer_start_y();
                let distance = 800.0 / DisplayManager::layout_width() as f32 * Self::STEER_DISTANCE;
                if moved_x * moved_x + moved_y * moved_y > distance * distance {
                    Self::set_steer_time(Self::STEER_DELAY);
                }
            }
            return;
        }

        Self::set_steer_time(0.0);
        if Self::steering() {
            Self::set_steering(false);
            Self::set_left_button_pressed(false);
            PlayerControls::set_direction(0.0, 0.0, 0.0);
        }
    }
    pub fn window_message(message: WindowMessage) {
        if message == WindowMessage::LeftButtonDown {
            Self::set_left_button_pressed(true);
        }
    }
    pub fn interface_state() -> InterfaceState {
        Self::static_interface_state()
    }
    pub fn set_interface_state(state: InterfaceState) {
        Self::set_static_interface_state(state);
    }
    pub fn update_interface_state(state: InterfaceState) {
        Self::set_static_interface_state(state);
        if ClientMain::has_server() {
            ClientMain::server().set_interface_state(Player::client_id(), state);
        }
    }
    pub fn write_census(census: &Rc<CensusWriter>) {
        let load = Self::first_item().is_none();
        if load {
            Self::load();
        }

        census.section(Some("client.hud"));
        let file = Self::with_static_file(|cell| cell.borrow().clone());
        census.text(
            Some("hud.file"),
            ClientCensus::data_path(Some(&file)).as_deref(),
        );
        census.integer(
            Some("hud.static_blend"),
            HudReceiver::static_blend().0 as i64,
        );
        ClientCensus::write_shape_map(census, "hud.shape", &Self::shapes());
        let mut index = 0;
        for item in Self::items() {
            let _scope = CensusScope::new(census.clone(), &format!("hud.item[{index}]"));
            index += 1;
            census.integer_value(Some("tool_tip_id"), item.tool_tip_ids());
            let item: Rc<dyn Any> = item;
            if let Some(button) = item.downcast_ref::<HudButton>() {
                census.text(Some("action"), Some(&button.action.borrow()));
                census.integer(Some("event"), button.action_event.get().0 as i64);
                census.vector(Some("object_pos"), button.base.base_2.get().translation);
            } else if let Some(steer) = item.downcast_ref::<HudSteer>() {
                census.real(Some("radius"), steer.radius);
                census.real(Some("range"), steer.range);
            }
        }
        {
            let _scope = CensusScope::new(census.clone(), "hud.item");
            census.integer(Some("count"), index);
        }

        if load {
            Self::unload();
        }
    }
    pub fn mouse_y() -> f32 {
        if (!Self::is_shown() || Self::steer_time() >= Self::STEER_DELAY)
            && ClientConfig::is_option_on(ConfigOption::InverseMouse)
        {
            return (DisplayManager::screen_height() - Mouse::position().y) as f32;
        }
        Mouse::position().y as f32
    }
}
