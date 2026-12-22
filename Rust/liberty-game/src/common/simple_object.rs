use crate::common::ArchetypeRoot;
use crate::common::ClientId;
use crate::common::GameObject;
use crate::common::GameObjectBase;
use crate::common::GameObjectClass;
use crate::common::ICommonObjectLink;
use crate::common::IWatchable;
use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::common::SpaceObjectDatabase;
use crate::common::StringId;
use crate::common::UniverseZone;
use crate::common::WatchableState;
use indexmap::IndexSet;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

pub struct SimpleObjectBase {
    pub base: GameObjectBase,
    pub targetable: Cell<bool>,
    pub current_flight_zone: RefCell<Option<Rc<dyn UniverseZone>>>,
    pub zone_immersion_factor: Cell<f32>,
    pub object_database: RefCell<Option<Rc<dyn SpaceObjectDatabase>>>,
    pub id: Cell<ObjectId>,
    pub owner_player: Cell<ClientId>,
    pub hit_points: Cell<f32>,
    pub damaged_hardpoints: RefCell<IndexSet<String>>,
    pub physical_center: Cell<Vector>,
    pub physical_radius: Cell<f32>,
    pub r#type: Cell<ObjectType>,
    pub watchable_state: Rc<WatchableState>,
}

impl SimpleObjectBase {
    pub fn new(object_class: GameObjectClass) -> Self {
        Self {
            base: GameObjectBase::new(object_class),
            targetable: Cell::new(true),
            current_flight_zone: RefCell::new(None),
            zone_immersion_factor: Cell::new(0.0),
            object_database: RefCell::new(None),
            id: Cell::new(ObjectId::default()),
            owner_player: Cell::new(ClientId::default()),
            hit_points: Cell::new(0.0),
            damaged_hardpoints: RefCell::new(IndexSet::new()),
            physical_center: Cell::new(Vector::default()),
            physical_radius: Cell::new(-1.0),
            r#type: Cell::new(ObjectType::None),
            watchable_state: WatchableState::new(),
        }
    }
    pub fn cast(object: Option<&Rc<dyn GameObject>>) -> Option<Rc<dyn SimpleObject>> {
        object.and_then(|object| object.as_simple_object())
    }
    pub fn cast_base(base: Option<&Rc<dyn ICommonObjectLink>>) -> Option<Rc<dyn SimpleObject>> {
        match base {
            Some(base) => SimpleObjectBase::cast(base.common_object().as_ref()),
            None => None,
        }
    }
}

pub trait SimpleObject: GameObject + IWatchable {
    fn simple_object_base(&self) -> &SimpleObjectBase;
    fn simple_object_rc(&self) -> Rc<dyn SimpleObject>;
    fn get_id(&self) -> ObjectId {
        self.simple_object_base().id.get()
    }
    fn get_object_type(&self) -> ObjectType {
        self.simple_object_base().r#type.get()
    }
    fn get_owner_player(&self) -> ClientId {
        self.simple_object_base().owner_player.get()
    }
    fn is_targetable(&self) -> bool {
        simple_object_is_targetable(self)
    }
    fn required_object_database(&self) -> Rc<dyn SpaceObjectDatabase> {
        self.simple_object_base()
            .object_database
            .borrow()
            .clone()
            .expect("The object is in no object database.")
    }
    fn initialize_physics(&self, velocity: Vector, angular_velocity: Vector);
    fn targetable(&self) -> bool {
        self.simple_object_base().targetable.get()
    }
    fn set_targetable(&self, value: bool) {
        self.simple_object_base().targetable.set(value);
    }
    fn initialize(&self, parameters: &Rc<dyn SimpleObjectCreateParameters>) {
        simple_object_initialize(self, parameters)
    }
    fn update_zones(&self) {
        let base = self.simple_object_base();
        let database = base.object_database.borrow().clone();
        let Some(database) = database else {
            base.zone_immersion_factor.set(0.0);
            *base.current_flight_zone.borrow_mut() = None;
            return;
        };
        let mut position = self.get_position();
        if crate::common::GameMode::is_multiplayer_server()
            && base.owner_player.get() != ClientId::none()
        {
            let controller = self.game_object_base().controller.borrow().clone();
            let remote = controller.and_then(|controller| {
                let any: Rc<dyn Any> = controller;
                any.downcast::<crate::common::RemotePhysicsController>()
                    .ok()
            });
            if let Some(remote) = remote {
                if crate::common::IRemotePhysicsSimulation::get_sample_count(&*remote) == 0 {
                    *base.current_flight_zone.borrow_mut() = None;
                    return;
                }
                position = crate::common::IRemotePhysicsSimulation::get_latest_update(&*remote);
            }
        }
        let zone = database.required_system().find_flight_zone(position);
        *base.current_flight_zone.borrow_mut() = zone.clone();
        if let Some(zone) = zone {
            base.zone_immersion_factor.set(zone.get_immersion(position));
        } else {
            base.zone_immersion_factor.set(0.0);
        }
    }
    fn get_scanner_interference(&self) -> f32 {
        let mut interference = 0.0f32;
        let zone = self
            .simple_object_base()
            .current_flight_zone
            .borrow()
            .clone();
        if let Some(zone) = zone {
            let zone_interference = zone.get_interference();
            if zone_interference > 0.0 {
                interference =
                    zone_interference * self.simple_object_base().zone_immersion_factor.get();
            }
        }
        if interference < 1.0 {
            interference
        } else {
            1.0
        }
    }
    fn cache_physical_properties(&self) {
        simple_object_cache_physical_properties(self)
    }
    fn get_name(&self) -> StringId {
        simple_object_get_name(self)
    }
    fn connect(&self, database: Option<Rc<dyn SpaceObjectDatabase>>) {
        simple_object_connect(self, database)
    }
    fn disconnect(&self, database: Option<&Rc<dyn SpaceObjectDatabase>>) {
        simple_object_disconnect(self, database)
    }
    fn get_max_hit_points(&self) -> f32 {
        self.get_archetype().archetype_root_base().hit_points.get()
    }
    fn get_hit_points(&self) -> f32 {
        self.simple_object_base().hit_points.get()
    }
    fn set_hit_points(&self, hit_points: f32) {
        simple_object_set_hit_points(self, hit_points)
    }
    fn get_relative_health(&self) -> f32 {
        self.get_hit_points() / self.get_max_hit_points()
    }
    fn set_owner_player(&self, player: ClientId) {
        self.simple_object_base().owner_player.set(player);
    }
}

pub fn simple_object_is_targetable<This: SimpleObject + ?Sized>(this: &This) -> bool {
    this.simple_object_base().targetable.get()
}

pub fn simple_object_watchable_state<This: SimpleObject + ?Sized>(
    this: &This,
) -> Rc<WatchableState> {
    this.simple_object_base().watchable_state.clone()
}

pub fn simple_object_destruct<This: SimpleObject + ?Sized>(this: &This) {
    crate::common::PhysicsSystem::set_collision_state(&this.game_object_rc(), false);
    let watchable: Rc<dyn IWatchable> = this.simple_object_rc();
    <dyn IWatchable>::destruct(&watchable);
    crate::common::game_object_destruct(this);
}

pub fn simple_object_initialize<This: SimpleObject + ?Sized>(
    this: &This,
    parameters: &Rc<dyn SimpleObjectCreateParameters>,
) {
    let parameters = parameters.simple_object_create_parameters_base();
    let base = this.simple_object_base();
    base.id.set(parameters.id.get());
    this.connect(parameters.object_database.borrow().clone());
    base.owner_player.set(parameters.owner_player.get());
    let hit_points = parameters.hit_points.get();
    if hit_points == -1.0 {
        base.hit_points.set(this.get_max_hit_points());
    } else if hit_points < 0.0 {
        liberty_platform::Log::error(&format!(
            "ARCH({}) ID(0x{:X}) SimpleObject.Initialize: Negative init_hit_pts ({:.6})",
            this.get_archetype()
                .archetype_root_base()
                .nickname
                .get()
                .get_string(),
            base.id.get().value,
            hit_points
        ));
        base.hit_points.set(0.5);
    } else if hit_points > this.get_max_hit_points() {
        let max_hit_points = this.get_archetype().archetype_root_base().hit_points.get();
        liberty_platform::Log::error(&format!(
            "ARCH({}) ID(0x{:X}) SimpleObject.Initialize: init_hit_pts ({:.6}) greater than max ({:.6})",
            this.get_archetype()
                .archetype_root_base()
                .nickname
                .get()
                .get_string(),
            base.id.get().value,
            hit_points,
            max_hit_points
        ));
        base.hit_points.set(max_hit_points);
    } else {
        base.hit_points.set(hit_points);
    }
    this.set_position(parameters.position.get());
    this.set_orientation(parameters.orientation.get());
    let instance = this.engine_object_base().instance.borrow().clone();
    if let Some(instance) = instance {
        instance.update_joints();
    }
    this.initialize_physics(parameters.velocity.get(), parameters.angular_velocity.get());
}

pub fn simple_object_open<This: SimpleObject + ?Sized>(this: &This, root: Rc<dyn ArchetypeRoot>) {
    crate::common::game_object_open(this, root);
    let base = this.simple_object_base();
    if base.r#type.get() == ObjectType::None {
        base.r#type
            .set(this.get_archetype().archetype_root_base().r#type.get());
    }
}

pub fn simple_object_get_physical_radius<This: SimpleObject + ?Sized>(
    this: &This,
    center: &mut Vector,
) -> f32 {
    let base = this.simple_object_base();
    if base.physical_radius.get() == -1.0 {
        this.cache_physical_properties();
    }
    *center = base.physical_center.get();
    base.physical_radius.get()
}

pub fn simple_object_beam_object<This: SimpleObject + ?Sized>(
    this: &This,
    position: Vector,
    orientation: Matrix3,
    wake: bool,
) {
    crate::common::game_object_beam_object(this, position, orientation, wake);
    this.cache_physical_properties();
}

pub fn simple_object_cache_physical_properties<This: SimpleObject + ?Sized>(this: &This) {
    let base = this.simple_object_base();
    if this.game_object_base().physical.borrow().is_some() {
        let mut center = base.physical_center.get();
        let radius = crate::common::PhysicsSystem::get_bounding_radius(
            &this.game_object_rc(),
            false,
            &mut center,
        );
        base.physical_center.set(center);
        base.physical_radius.set(radius);
    } else {
        base.physical_radius.set(-1.0);
        base.physical_center.set(Vector::default());
        let instance = this.engine_object_base().instance.borrow().clone();
        if let Some(instance) = instance {
            let (radius, center) = instance.get_bounding_sphere(true);
            base.physical_radius.set(radius);
            base.physical_center.set(center);
        }
        base.physical_center.set(
            this.engine_object_base()
                .transform
                .get()
                .rotate_translate(base.physical_center.get()),
        );
    }
}

pub fn simple_object_unmake_physical<This: SimpleObject + ?Sized>(this: &This) {
    crate::common::game_object_unmake_physical(this);
}

pub fn simple_object_get_name<This: SimpleObject + ?Sized>(this: &This) -> StringId {
    this.get_archetype().archetype_root_base().ids_name.get()
}

pub fn simple_object_connect<This: SimpleObject + ?Sized>(
    this: &This,
    database: Option<Rc<dyn SpaceObjectDatabase>>,
) {
    *this.simple_object_base().object_database.borrow_mut() = database;
}

pub fn simple_object_disconnect<This: SimpleObject + ?Sized>(
    this: &This,
    database: Option<&Rc<dyn SpaceObjectDatabase>>,
) {
    let base = this.simple_object_base();
    let same = match (base.object_database.borrow().as_ref(), database) {
        (None, None) => true,
        (Some(left), Some(right)) => Rc::ptr_eq(left, right),
        _ => false,
    };
    if same {
        *base.object_database.borrow_mut() = None;
    }
}

pub fn simple_object_set_hit_points<This: SimpleObject + ?Sized>(this: &This, hit_points: f32) {
    this.simple_object_base().hit_points.set(hit_points);
}

#[derive(Default)]
pub struct SimpleObjectCreateParametersBase {
    pub id: Cell<ObjectId>,
    pub object_database: RefCell<Option<Rc<dyn SpaceObjectDatabase>>>,
    pub owner_player: Cell<ClientId>,
    pub hit_points: Cell<f32>,
    pub position: Cell<Vector>,
    pub orientation: Cell<Matrix3>,
    pub velocity: Cell<Vector>,
    pub angular_velocity: Cell<Vector>,
}

impl SimpleObjectCreateParametersBase {
    pub fn new() -> Self {
        Self {
            id: Cell::new(ObjectId::default()),
            object_database: RefCell::new(None),
            owner_player: Cell::new(ClientId::default()),
            hit_points: Cell::new(-1.0),
            position: Cell::new(Vector::default()),
            orientation: Cell::new(Matrix3::identity()),
            velocity: Cell::new(Vector::default()),
            angular_velocity: Cell::new(Vector::default()),
        }
    }
}

pub trait SimpleObjectCreateParameters: Any {
    fn simple_object_create_parameters_base(&self) -> &SimpleObjectCreateParametersBase;
    fn simple_object_create_parameters_rc(&self) -> Rc<dyn SimpleObjectCreateParameters>;
}
