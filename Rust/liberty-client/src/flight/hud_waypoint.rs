use crate::ClientConfig;
use crate::ConfigOption;
use crate::common::Mouse;
use crate::common::ResourceStrings;
use crate::flight::ClientGameObject;
use crate::flight::ClientObjectCast;
use crate::flight::ClientSolar;
use crate::flight::Hud;
use crate::flight::HudContactList;
use crate::flight::HudItemState;
use crate::flight::IHudItem;
use crate::flight::ObjectDatabase;
use crate::flight::Space;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::window_control_delete;
use crate::interface::window3_d_update_disabled;
use crate::screens::Messaging;
use crate::screens::Player;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeRoot;
use liberty_game::common::BaseWatcher;
use liberty_game::common::FormattedText;
use liberty_game::common::GameObject;
use liberty_game::common::IdString;
use liberty_game::common::LinkedSpaceObject;
use liberty_game::common::NicknameId;
use liberty_game::common::ObjectId;
use liberty_game::common::ReputationGroupId;
use liberty_game::common::ReputationVibe;
use liberty_game::common::SimpleObjectBase;
use liberty_game::common::SolarCreateParameters;
use liberty_game::common::StringId;
use liberty_game::common::SubObjectIds;
use liberty_game::common::SystemId;
use liberty_game::common::Watcher;
use liberty_platform::Settings;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static HUD_WAYPOINT_REACHED_DISTANCE: Cell<f32> = Cell::new(Settings::number("Hud", "WaypointReachedDistance", 300.0) as f32);
    static HUD_WAYPOINT_OBJECTIVE_REACHED_LINE: Cell<u32> = Cell::new(NicknameId::create(Some("objective_reached")));
    static HUD_WAYPOINT_CURRENT: RefCell<Option<Rc<HudWaypoint>>> = RefCell::new(Default::default());
}

pub struct HudWaypoint {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub solar: Rc<Watcher<Rc<dyn LinkedSpaceObject>>>,
    pub next_solar_number: Cell<i32>,
    pub angle: Cell<f32>,
    pub is_player_waypoint: Cell<bool>,
    pub waypoint_index: Cell<i32>,
    pub fade: Cell<f32>,
    pub reached: Cell<bool>,
    pub waypoint_number: Cell<i32>,
    pub targeted: Cell<bool>,
    pub item_state: Rc<HudItemState>,
}

impl HudWaypoint {
    fn reached_distance() -> f32 {
        HUD_WAYPOINT_REACHED_DISTANCE.with(Cell::get)
    }
    pub fn objective_reached_line() -> u32 {
        HUD_WAYPOINT_OBJECTIVE_REACHED_LINE.with(Cell::get)
    }
    pub fn set_objective_reached_line(value: u32) {
        HUD_WAYPOINT_OBJECTIVE_REACHED_LINE.with(|cell| cell.set(value));
    }
    pub fn current() -> Option<Rc<HudWaypoint>> {
        Self::with_current(|cell| cell.borrow().clone())
    }
    pub fn with_current<R>(f: impl FnOnce(&RefCell<Option<Rc<HudWaypoint>>>) -> R) -> R {
        HUD_WAYPOINT_CURRENT.with(f)
    }
    pub fn new() -> Rc<Self> {
        let waypoint = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            solar: Watcher::new(None),
            next_solar_number: Cell::new(0),
            angle: Cell::new(0.0),
            is_player_waypoint: Cell::new(false),
            waypoint_index: Cell::new(0),
            fade: Cell::new(0.0),
            reached: Cell::new(false),
            waypoint_number: Cell::new(0),
            targeted: Cell::new(false),
            item_state: HudItemState::new(),
        });
        Self::with_current(|cell| *cell.borrow_mut() = Some(waypoint.clone()));
        waypoint.setup(None, None);
        waypoint.angle.set(0.0);
        waypoint
            .base
            .base
            .set_name(Some("HUD_Waypoint".to_string()));
        waypoint.next_solar_number.set(-1);
        waypoint.waypoint_number.set(-1);
        *waypoint.base.base.r#type.borrow_mut() = Some("HUD_Waypoint".to_string());
        waypoint.is_player_waypoint.set(false);
        waypoint.fade.set(1.0);
        waypoint.reached.set(false);
        waypoint.targeted.set(false);
        waypoint
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn remove_object(&self) {
        if let Some(solar) = self.get_object() {
            solar.set_vanished(true);
            self.solar.copy_from(None);
        }
    }
    fn required_solar(&self) -> Rc<dyn ClientGameObject> {
        self.get_object().expect("The HUD waypoint has no solar.")
    }
    pub fn get_waypoint(&self, is_player_waypoint: &mut bool, index: &mut i32) -> bool {
        if self.solar.get().is_some() && self.targeted.get() {
            *is_player_waypoint = self.is_player_waypoint.get();
            *index = self.waypoint_index.get();
            return true;
        }
        false
    }
    pub fn set_waypoint(
        &self,
        position: Vector,
        is_player_waypoint: bool,
        index: i32,
        number: i32,
    ) {
        if self.solar.get().is_some()
            && is_player_waypoint == self.is_player_waypoint.get()
            && index == self.waypoint_index.get()
            && number == self.waypoint_number.get()
            && Self::is_near(self.required_solar().get_position(), position)
        {
            self.targeted.set(true);
            Hud::target_object(self.required_solar().get_id(), SubObjectIds::NONE);
            return;
        }

        self.remove_object();
        self.is_player_waypoint.set(is_player_waypoint);
        self.waypoint_index.set(index);
        self.waypoint_number.set(number);

        let archetype = Archetype::require_solar(Archetype::get_solar_id(IdString::new_name(
            Some("waypoint"),
        )));
        archetype.load();
        archetype.required_client_object().load();

        let parameters = SolarCreateParameters::new();
        let equipped = &parameters.base;
        let simple = &equipped.base;
        *simple.object_database.borrow_mut() = Some(ObjectDatabase::instance());
        let nickname = format!("waypoint_target{}", self.next_solar_number.get());
        self.next_solar_number
            .set(self.next_solar_number.get().wrapping_add(1));
        let nickname = IdString::new_name(Some(&nickname));
        parameters.nickname.set(nickname);
        simple.id.set(ObjectId::new(nickname.id));
        let vibe = nickname.id as i32;
        equipped.vibe.set(vibe);
        ReputationVibe::alloc(vibe);
        ReputationVibe::set_affiliation(vibe, ReputationGroupId::none(), false);
        let name = FormattedText::new();
        let none = FormattedText::new();
        name.begin_mad_lib(ResourceStrings::IDS_WAYPOINT);
        ReputationVibe::set_name(vibe, &name, &none, None);
        ReputationVibe::set_infocard(vibe, StringId::None);
        simple.position.set(position);

        let object = ClientSolar::new();
        object.make_common_object(&(archetype.clone() as Rc<dyn ArchetypeRoot>));
        let common_solar = object.common_solar();
        common_solar.initialize_create_parameters_2(&parameters);
        object.on_created();
        let object: Rc<dyn ClientGameObject> = object;
        ObjectDatabase::add(&object);
        archetype.release();
        common_solar.enable_collisions(false);

        Hud::target_object(object.get_id(), SubObjectIds::NONE);
        self.solar.copy_from(Some(&object.linked_space_object_rc()));
        self.targeted.set(true);
        self.reached.set(false);
        if let Some(ship) = Space::get_player()
            && (ship.get_position() - self.required_solar().get_position()).magnitude() <= 100.0
        {
            self.reached.set(true);
        }
    }
    pub fn is_at(&self, position: Vector) -> bool {
        self.solar.get().is_some()
            && self.targeted.get()
            && Self::is_near(self.required_solar().get_position(), position)
    }
    pub fn get_object(&self) -> Option<Rc<dyn ClientGameObject>> {
        self.solar
            .get()
            .map(|solar| solar.require_client_game_object())
    }
    pub fn is_near(first: Vector, second: Vector) -> bool {
        let offset = first - second;
        offset.x.abs() < 2.0 && offset.y.abs() < 2.0 && offset.z.abs() < 2.0
    }
    pub fn on_waypoints_cleared() {
        if let Some(current) = Self::current()
            && let Some(ship) = Space::get_player()
            && current.solar.get().is_some()
            && current.targeted.get()
        {
            ship.set_target(None, SubObjectIds::NONE, Player::client_id());
        }
    }
    pub fn required() -> Rc<HudWaypoint> {
        Self::current().expect("There is no HUD waypoint.")
    }
}

impl LinkTree<dyn Window3D> for HudWaypoint {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for HudWaypoint {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        Self::with_current(|cell| cell.take());
        self.solar.delete();
        window_control_delete(self);
        self.item_state.delete();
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
        _setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        self.set_offset(Vector::new(0.0, 0.0, -1.0));
        self.move_to(self.base.base.transform.get().translation);
        self.setup_own(parent)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        if Mouse::is_enabled()
            && ClientConfig::is_option_on(ConfigOption::Interface)
            && ClientConfig::is_option_on(ConfigOption::Hud)
            && Space::get_player().is_some()
        {
            self.set_hidden(false);
            self.update_own();
        } else {
            self.set_hidden(true);
        }
    }
    fn update_disabled(&self) {
        if Mouse::is_enabled() && Space::get_player().is_some() {
            self.set_hidden(false);
        }
        window3_d_update_disabled(self);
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

impl WindowControl for HudWaypoint {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
}

impl IDataViewOwner for HudWaypoint {}

impl IHudItem for HudWaypoint {
    fn hud_item_rc(&self) -> Rc<dyn IHudItem> {
        self.rc()
    }
    fn item_state(&self) -> Rc<HudItemState> {
        self.item_state.clone()
    }
    fn delete(&self) {
        Window3D::delete(self);
    }
    fn render(&self, delta: f32) {
        let Some(ship) = Space::get_player() else {
            return;
        };

        self.fade.set(1.0);
        if self.solar.get().is_some() && self.targeted.get() {
            let mut target = None;
            ship.get_target(&mut target);
            if let Some(target) =
                target.filter(|target| target.get_id() == self.required_solar().get_id())
            {
                let mut exists = false;
                if self.is_player_waypoint.get() {
                    let count = Player::waypoint_count();
                    for waypoint_index in 0..count {
                        if Player::get_route_waypoint(waypoint_index).number.get()
                            == self.waypoint_number.get()
                        {
                            exists = true;
                            break;
                        }
                    }
                } else {
                    let count = Player::get_objective_count();
                    let position = self.required_solar().get_position();
                    for objective_index in 0..count {
                        let mut location = Vector::default();
                        let mut system = SystemId::none();
                        if Player::require_objective(objective_index)
                            .get_location(&mut location, &mut system)
                            && Player::system() == system
                            && (location - position).magnitude_squared() < 16.0
                        {
                            exists = true;
                            break;
                        }
                    }
                }
                if !exists {
                    self.remove_object();
                    if !self.is_player_waypoint.get() {
                        HudContactList::show_objective(0);
                    }
                    return;
                }

                let distance = (ship.get_position() - target.get_position()).magnitude();
                if distance < 15.0 {
                    self.fade.set(0.0);
                } else if distance < 100.0 {
                    self.fade.set(0.01 * distance);
                }

                if !self.reached.get() && distance < 150.0 {
                    self.reached.set(true);
                    Messaging::say(Self::objective_reached_line());
                    if self.is_player_waypoint.get() {
                        for removed_index in (0..=self.waypoint_index.get()).rev() {
                            Player::remove_waypoint(removed_index);
                        }
                        self.remove_object();
                        if let Some(next) = Player::get_waypoint(0)
                            && next.system_id.get() == Player::system()
                        {
                            self.set_waypoint(next.position.get(), true, 0, next.number.get());
                        }
                    }
                }
            } else {
                self.targeted.set(false);
            }
        } else {
            let count = Player::waypoint_count();
            for waypoint_index in 0..count {
                if let Some(waypoint) = Player::get_waypoint(waypoint_index)
                    && waypoint.system_id.get() == Player::system()
                    && (ship.get_position() - waypoint.position.get()).magnitude()
                        < Self::reached_distance()
                {
                    Messaging::say(Self::objective_reached_line());
                    for removed_index in (0..=waypoint_index).rev() {
                        Player::remove_waypoint(removed_index);
                    }
                    break;
                }
            }
        }

        if self.solar.get().is_some() {
            self.angle.set(self.angle.get() + delta * 250.0);
            let mut orientation = Matrix3::default();
            orientation.set_orientation(0.0, 0.0, self.angle.get());
            if let Some(simple) =
                SimpleObjectBase::cast(self.required_solar().common_object().as_ref())
            {
                simple.set_orientation(orientation);
            }
        }
    }
}
