use crate::LinkedList;
use crate::common::ArchetypeRoot;
use crate::common::EngineObject;
use crate::common::EngineObjectBase;
use crate::common::LinkedSpaceObject;
use crate::common::ObjectId;
use crate::common::PerSide;
use crate::common::PhysicsArchetypePart;
use crate::common::PhysicsSystemCollisionStateManager;
use crate::common::PhysicsSystemCreateParameters;
use crate::common::PhysicsSystemObjectController;
use crate::common::PhysicsSystemPhantom;
use crate::common::Side;
use crate::common::SystemId;
use crate::common::UpdateLevel;
use glam::{Affine3, Mat3, Vec3};
use liberty_engine::scene::BoundingSphere;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::IInstanceHandler;
use liberty_physics::world::IPhysicsObjectUser;
use liberty_physics::world::PhysicsBody;
use liberty_physics::world::PhysicsShape;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static GAME_OBJECT_MADE: Cell<i64> = Cell::new(Default::default());
    static GAME_OBJECT_OBJECT_LIST: PerSide<RefCell<LinkedList<Rc<dyn GameObject>>>> = Default::default();
    static GAME_OBJECT_SHIP_LIST: PerSide<RefCell<LinkedList<Rc<dyn GameObject>>>> = Default::default();
    static GAME_OBJECT_BEAM_LIST: PerSide<RefCell<LinkedList<Rc<dyn GameObject>>>> = Default::default();
    static GAME_OBJECT_GUIDED_LIST: PerSide<RefCell<LinkedList<Rc<dyn GameObject>>>> = Default::default();
    static GAME_OBJECT_LOOT_LIST: PerSide<RefCell<LinkedList<Rc<dyn GameObject>>>> = Default::default();
    static GAME_OBJECT_MINE_LIST: PerSide<RefCell<LinkedList<Rc<dyn GameObject>>>> = Default::default();
    static GAME_OBJECT_COUNTERMEASURE_LIST: PerSide<RefCell<LinkedList<Rc<dyn GameObject>>>> = Default::default();
    static GAME_OBJECT_SOLAR_LIST: PerSide<RefCell<LinkedList<Rc<dyn GameObject>>>> = Default::default();
    static GAME_OBJECT_ASTEROID_LIST: PerSide<RefCell<LinkedList<Rc<dyn GameObject>>>> = Default::default();
    static GAME_OBJECT_DYNAMIC_ASTEROID_LIST: PerSide<RefCell<LinkedList<Rc<dyn GameObject>>>> = Default::default();
    static GAME_OBJECT_EQUIPMENT_LIST: PerSide<RefCell<LinkedList<Rc<dyn GameObject>>>> = Default::default();
    static GAME_OBJECT_CREATION_ORDER_INSTANCE: Rc<GameObjectCreationOrder> = GameObjectCreationOrder::initial_instance();
}

#[derive(Default)]
pub struct GameObjectBase {
    pub this: Weak<Self>,
    pub base: EngineObjectBase,
    pub creation_order: i64,
    pub object_class: GameObjectClass,
    pub system: Cell<SystemId>,
    pub physical: RefCell<Option<Rc<PhysicsBody>>>,
    pub surface_extents: RefCell<Option<Rc<PhysicsArchetypePart>>>,
    pub multipart: RefCell<Option<Rc<PhysicsShape>>>,
    pub controller: RefCell<Option<Rc<dyn PhysicsSystemObjectController>>>,
    pub parts: RefCell<Vec<Rc<GameObjectPartInstance>>>,
    pub anim_technique: Cell<u32>,
    pub phantoms: RefCell<Vec<Rc<PhysicsSystemPhantom>>>,
    pub collision_state_manager: RefCell<Option<Rc<PhysicsSystemCollisionStateManager>>>,
    pub archetype: RefCell<Option<Rc<dyn ArchetypeRoot>>>,
    pub reference_count: Cell<u32>,
    pub server_wrapper: RefCell<Option<Weak<dyn LinkedSpaceObject>>>,
    pub client_wrapper: RefCell<Option<Weak<dyn LinkedSpaceObject>>>,
}

impl GameObjectBase {
    fn made() -> i64 {
        GAME_OBJECT_MADE.with(Cell::get)
    }
    fn set_made(value: i64) {
        GAME_OBJECT_MADE.with(|cell| cell.set(value));
    }
    pub const ANIM_OWN_OBJECT: i32 = 0;
    pub const ANIM_GOLEM: i32 = 1;
    pub const ANIM_ATTACHED: i32 = 2;
    pub fn with_object_list<R>(f: impl FnOnce(&RefCell<LinkedList<Rc<dyn GameObject>>>) -> R) -> R {
        GAME_OBJECT_OBJECT_LIST.with(|sides| f(Side::pick(sides)))
    }
    pub fn with_ship_list<R>(f: impl FnOnce(&RefCell<LinkedList<Rc<dyn GameObject>>>) -> R) -> R {
        GAME_OBJECT_SHIP_LIST.with(|sides| f(Side::pick(sides)))
    }
    pub fn with_beam_list<R>(f: impl FnOnce(&RefCell<LinkedList<Rc<dyn GameObject>>>) -> R) -> R {
        GAME_OBJECT_BEAM_LIST.with(|sides| f(Side::pick(sides)))
    }
    pub fn with_guided_list<R>(f: impl FnOnce(&RefCell<LinkedList<Rc<dyn GameObject>>>) -> R) -> R {
        GAME_OBJECT_GUIDED_LIST.with(|sides| f(Side::pick(sides)))
    }
    pub fn with_loot_list<R>(f: impl FnOnce(&RefCell<LinkedList<Rc<dyn GameObject>>>) -> R) -> R {
        GAME_OBJECT_LOOT_LIST.with(|sides| f(Side::pick(sides)))
    }
    pub fn with_mine_list<R>(f: impl FnOnce(&RefCell<LinkedList<Rc<dyn GameObject>>>) -> R) -> R {
        GAME_OBJECT_MINE_LIST.with(|sides| f(Side::pick(sides)))
    }
    pub fn with_countermeasure_list<R>(
        f: impl FnOnce(&RefCell<LinkedList<Rc<dyn GameObject>>>) -> R,
    ) -> R {
        GAME_OBJECT_COUNTERMEASURE_LIST.with(|sides| f(Side::pick(sides)))
    }
    pub fn with_solar_list<R>(f: impl FnOnce(&RefCell<LinkedList<Rc<dyn GameObject>>>) -> R) -> R {
        GAME_OBJECT_SOLAR_LIST.with(|sides| f(Side::pick(sides)))
    }
    pub fn with_asteroid_list<R>(
        f: impl FnOnce(&RefCell<LinkedList<Rc<dyn GameObject>>>) -> R,
    ) -> R {
        GAME_OBJECT_ASTEROID_LIST.with(|sides| f(Side::pick(sides)))
    }
    pub fn with_dynamic_asteroid_list<R>(
        f: impl FnOnce(&RefCell<LinkedList<Rc<dyn GameObject>>>) -> R,
    ) -> R {
        GAME_OBJECT_DYNAMIC_ASTEROID_LIST.with(|sides| f(Side::pick(sides)))
    }
    pub fn with_equipment_list<R>(
        f: impl FnOnce(&RefCell<LinkedList<Rc<dyn GameObject>>>) -> R,
    ) -> R {
        GAME_OBJECT_EQUIPMENT_LIST.with(|sides| f(Side::pick(sides)))
    }
    pub fn new(object_class: GameObjectClass) -> Self {
        let creation_order = Self::made().wrapping_add(1);
        Self::set_made(creation_order);
        Self {
            this: Weak::new(),
            base: EngineObjectBase::new(),
            creation_order,
            object_class,
            system: Cell::new(SystemId::default()),
            physical: RefCell::new(None),
            surface_extents: RefCell::new(None),
            multipart: RefCell::new(None),
            controller: RefCell::new(None),
            parts: RefCell::new(Vec::new()),
            anim_technique: Cell::new(Self::ANIM_OWN_OBJECT as u32),
            phantoms: RefCell::new(Vec::new()),
            collision_state_manager: RefCell::new(None),
            archetype: RefCell::new(None),
            reference_count: Cell::new(0),
            server_wrapper: RefCell::new(None),
            client_wrapper: RefCell::new(None),
        }
    }
    pub fn new_rc(object_class: GameObjectClass) -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new(object_class);
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn alloc(object_class: GameObjectClass) -> Rc<dyn GameObject> {
        let object: Rc<dyn GameObject> = match object_class {
            GameObjectClass::Object => GameObjectBase::new_rc(GameObjectClass::Object),
            GameObjectClass::Beam => crate::common::Beam::new(GameObjectClass::Beam),
            GameObjectClass::Guided => crate::common::Guided::new(GameObjectClass::Guided),
            GameObjectClass::Mine => crate::common::Mine::new(GameObjectClass::Mine),
            GameObjectClass::Countermeasure => {
                crate::common::CounterMeasure::new(GameObjectClass::Countermeasure)
            }
            GameObjectClass::Ship => crate::common::Ship::new(),
            GameObjectClass::Solar => crate::common::Solar::new(GameObjectClass::Solar),
            GameObjectClass::Loot => crate::common::Loot::new(GameObjectClass::Loot),
            GameObjectClass::Asteroid => crate::common::Asteroid::new(),
            GameObjectClass::DynamicAsteroid => crate::common::DynamicAsteroid::new(),
            GameObjectClass::EquipmentObject => {
                crate::common::EquipmentObject::new(GameObjectClass::EquipmentObject)
            }
        };
        let base = object.game_object_base();
        base.reference_count
            .set(base.reference_count.get().wrapping_add(1));
        Self::with_class_list(object_class, |list| {
            list.add_last(object.clone());
        });
        object
    }
    pub fn find(id: ObjectId, object_class: GameObjectClass) -> Option<Rc<dyn GameObject>> {
        for object in Self::class_list(object_class) {
            if let Some(simple) = object.as_simple_object()
                && simple.get_id() == id
            {
                object.add_reference();
                return Some(object);
            }
        }
        None
    }
    pub fn release_all() {}
    pub fn with_class_list<R>(
        object_class: GameObjectClass,
        f: impl FnOnce(&LinkedList<Rc<dyn GameObject>>) -> R,
    ) -> R {
        match object_class {
            GameObjectClass::Object => Self::with_object_list(|list| f(&list.borrow())),
            GameObjectClass::Beam => Self::with_beam_list(|list| f(&list.borrow())),
            GameObjectClass::Guided => Self::with_guided_list(|list| f(&list.borrow())),
            GameObjectClass::Mine => Self::with_mine_list(|list| f(&list.borrow())),
            GameObjectClass::Countermeasure => {
                Self::with_countermeasure_list(|list| f(&list.borrow()))
            }
            GameObjectClass::Ship => Self::with_ship_list(|list| f(&list.borrow())),
            GameObjectClass::Solar => Self::with_solar_list(|list| f(&list.borrow())),
            GameObjectClass::Loot => Self::with_loot_list(|list| f(&list.borrow())),
            GameObjectClass::Asteroid => Self::with_asteroid_list(|list| f(&list.borrow())),
            GameObjectClass::DynamicAsteroid => {
                Self::with_dynamic_asteroid_list(|list| f(&list.borrow()))
            }
            GameObjectClass::EquipmentObject => Self::with_equipment_list(|list| f(&list.borrow())),
        }
    }
    pub fn class_list(object_class: GameObjectClass) -> Vec<Rc<dyn GameObject>> {
        Self::with_class_list(object_class, |list| list.values())
    }
    pub fn collect_attached(
        object: Option<&Rc<dyn GameObject>>,
        instance: Option<&Rc<EngineInstance>>,
        objects: &mut Vec<Rc<dyn GameObject>>,
    ) {
        let Some(instance) = instance else {
            return;
        };
        for child in instance.children() {
            let child_object = crate::common::Hierarchy::require_object(Some(&child));
            if !object.is_some_and(|object| Rc::ptr_eq(&child_object, object)) {
                if !objects
                    .iter()
                    .any(|existing| Rc::ptr_eq(existing, &child_object))
                {
                    objects.push(child_object.clone());
                }
                let child_instance = child_object.engine_object_base().instance.borrow().clone();
                GameObjectBase::collect_attached(
                    Some(&child_object),
                    child_instance.as_ref(),
                    objects,
                );
            } else {
                GameObjectBase::collect_attached(object, Some(&child), objects);
            }
        }
    }
}

pub trait GameObject: EngineObject + IPhysicsObjectUser {
    fn game_object_base(&self) -> &GameObjectBase;
    fn game_object_rc(&self) -> Rc<dyn GameObject>;
    fn get_velocity(&self) -> Vec3 {
        game_object_get_velocity(self)
    }
    fn get_angular_velocity(&self) -> Vec3 {
        game_object_get_angular_velocity(self)
    }
    fn add_impulse_point(&self, impulse: Vec3, point: Vec3) {
        if self.game_object_base().physical.borrow().is_some() {
            crate::common::PhysicsSystem::add_impulse_at_point(
                &self.game_object_rc(),
                impulse,
                point,
            );
        }
    }
    fn add_impulse(&self, impulse: Vec3) {
        if self.game_object_base().physical.borrow().is_some() {
            crate::common::PhysicsSystem::linear_impulse(&self.game_object_rc(), impulse, 1.0);
        }
    }
    fn get_moment_of_inertia(&self) -> Vec3 {
        if self.game_object_base().physical.borrow().is_some() {
            return crate::common::PhysicsSystem::get_moment_of_inertia(&self.game_object_rc());
        }
        Vec3::new(0.0, 0.0, 0.0)
    }
    fn hierarchy_radius(&self) -> f32 {
        let mut center = Vec3::default();
        self.hierarchy_radius_center(&mut center)
    }
    fn hierarchy_radius_center(&self, center: &mut Vec3) -> f32 {
        self.get_physical_radius(center)
    }
    fn instance_to_part(&self, instance: Option<&Rc<EngineInstance>>) -> u32 {
        let parts = self.game_object_base().parts.borrow().clone();
        for part_instance in &parts {
            let matches = match (part_instance.instance.borrow().as_ref(), instance) {
                (None, None) => true,
                (Some(left), Some(right)) => Rc::ptr_eq(left, right),
                _ => false,
            };
            if matches {
                return part_instance.part.get();
            }
        }
        0
    }
    fn is_shield_part(&self, part: u32) -> bool {
        let parts = self.game_object_base().parts.borrow().clone();
        for part_instance in &parts {
            if part_instance.part.get() == part {
                return part_instance.shield.get();
            }
        }
        false
    }
    fn part_to_instance(&self, part: u32) -> Option<Rc<EngineInstance>> {
        if self.game_object_base().multipart.borrow().is_none() {
            return self.engine_object_base().instance.borrow().clone();
        }
        let parts = self.game_object_base().parts.borrow().clone();
        for part_instance in &parts {
            if part_instance.part.get() == part {
                return part_instance.instance.borrow().clone();
            }
        }
        None
    }
    fn required_physical(&self) -> Rc<PhysicsBody> {
        self.game_object_base()
            .physical
            .borrow()
            .clone()
            .expect("The object is not in the physics simulation.")
    }
    fn required_collision_state_manager(&self) -> Rc<PhysicsSystemCollisionStateManager> {
        self.game_object_base()
            .collision_state_manager
            .borrow()
            .clone()
            .expect("The object has no collision states.")
    }
    fn add_reference(&self) {
        let base = self.game_object_base();
        base.reference_count
            .set(base.reference_count.get().wrapping_add(1));
    }
    fn release(&self) -> u32 {
        let base = self.game_object_base();
        let count = base.reference_count.get().wrapping_sub(1);
        base.reference_count.set(count);
        if count == 0 {
            self.delete();
        }
        count
    }
    fn open(&self, root: Rc<dyn ArchetypeRoot>) {
        game_object_open(self, root)
    }
    fn update(&self, delta: f32, level: UpdateLevel) -> i32 {
        game_object_update(self, delta, level)
    }
    fn get_archetype(&self) -> Rc<dyn ArchetypeRoot> {
        self.game_object_base()
            .archetype
            .borrow()
            .clone()
            .expect("The object has no archetype.")
    }
    fn disable_controllers(&self) {
        game_object_disable_controllers(self)
    }
    fn enable_controllers(&self) {
        game_object_enable_controllers(self)
    }
    fn get_surface_extents(&self, minimum: &mut Vec3, maximum: &mut Vec3) -> bool {
        game_object_get_surface_extents(self, minimum, maximum)
    }
    fn flag_part_as_shield(&self, part: u32) {
        let parts = self.game_object_base().parts.borrow().clone();
        for part_instance in &parts {
            if part_instance.part.get() == part {
                part_instance.shield.set(true);
                return;
            }
        }
    }
    fn remake_physical(&self, parameters: &Rc<PhysicsSystemCreateParameters>, mass: f32) {
        game_object_emake_physical(self, parameters, mass)
    }
    fn unmake_physical(&self) {
        game_object_unmake_physical(self)
    }
    fn enable_collisions(&self, enable: bool) {
        let this = self.game_object_rc();
        let mut objects = vec![this.clone()];
        let instance = self.engine_object_base().instance.borrow().clone();
        GameObjectBase::collect_attached(Some(&this), instance.as_ref(), &mut objects);
        for object in &objects {
            if object.game_object_base().physical.borrow().is_some() {
                crate::common::PhysicsSystem::set_collision_state(object, enable);
            }
        }
    }
    fn get_physical_radius(&self, center: &mut Vec3) -> f32 {
        game_object_get_physical_radius(self, center)
    }
    fn get_center_of_mass(&self) -> Vec3 {
        game_object_get_center_of_mass(self)
    }
    fn get_mass(&self) -> f32 {
        game_object_get_mass(self)
    }
    fn beam_object(&self, position: Vec3, orientation: Mat3, wake: bool) {
        game_object_beam_object(self, position, orientation, wake)
    }
}

pub fn game_object_get_velocity<This: GameObject + ?Sized>(this: &This) -> Vec3 {
    if this.game_object_base().physical.borrow().is_some() {
        return crate::common::PhysicsSystem::get_velocity(&this.game_object_rc());
    }
    Vec3::new(0.0, 0.0, 0.0)
}

pub fn game_object_get_angular_velocity<This: GameObject + ?Sized>(this: &This) -> Vec3 {
    if this.game_object_base().physical.borrow().is_some() {
        return this.get_orientation()
            * crate::common::PhysicsSystem::get_local_angular_velocity(&this.game_object_rc());
    }
    Vec3::new(0.0, 0.0, 0.0)
}

pub fn game_object_has_part<This: GameObject + ?Sized>(this: &This, part: u32) -> bool {
    this.part_to_instance(part).is_some()
}

pub fn game_object_destruct<This: GameObject + ?Sized>(this: &This) {
    let this_rc = this.game_object_rc();
    GameObjectBase::with_class_list(this.game_object_base().object_class, |list| {
        if let Some(node) = list.find_by(|value| Rc::ptr_eq(value, &this_rc)) {
            list.remove_node(&node);
        }
    });
    let instance = this.engine_object_base().instance.borrow().clone();
    if let Some(instance) = instance {
        instance.destroy();
    }
    loop {
        let phantom = this.game_object_base().phantoms.borrow().first().cloned();
        let Some(phantom) = phantom else {
            break;
        };
        crate::common::PhysicsSystem::detach_phantom(Some(&phantom));
    }
    crate::common::PhysicsSystem::deactivate_physics(&this_rc);
    let archetype = this.game_object_base().archetype.borrow().clone();
    if let Some(archetype) = archetype {
        archetype.release();
        *this.game_object_base().archetype.borrow_mut() = None;
    }
    crate::common::engine_object_destruct(this);
}

pub fn game_object_destroy_instance<This: GameObject + ?Sized>(this: &This) {
    *this.engine_object_base().instance.borrow_mut() = None;
    let base = this.game_object_base();
    if base.reference_count.get() == 1 {
        base.reference_count.set(0);
        this.delete();
    }
}

pub fn game_object_open<This: GameObject + ?Sized>(this: &This, root: Rc<dyn ArchetypeRoot>) {
    root.load();
    *this.game_object_base().archetype.borrow_mut() = Some(root);
}

pub fn game_object_update<This: GameObject + ?Sized>(
    this: &This,
    _delta: f32,
    _level: UpdateLevel,
) -> i32 {
    let base = this.game_object_base();
    if base.physical.borrow().is_some() {
        let manager = base.collision_state_manager.borrow().clone();
        if let Some(manager) = manager {
            manager.update();
        }
    }
    0
}

pub fn game_object_disable_controllers<This: GameObject + ?Sized>(_this: &This) {}

pub fn game_object_enable_controllers<This: GameObject + ?Sized>(_this: &This) {}

pub fn game_object_get_surface_extents<This: GameObject + ?Sized>(
    this: &This,
    minimum: &mut Vec3,
    maximum: &mut Vec3,
) -> bool {
    let extents = this.game_object_base().surface_extents.borrow().clone();
    if let Some(extents) = extents {
        *minimum = extents.extents_min.get();
        *maximum = extents.extents_max.get();
        return true;
    }
    false
}

pub fn game_object_emake_physical<This: GameObject + ?Sized>(
    this: &This,
    parameters: &Rc<PhysicsSystemCreateParameters>,
    mass: f32,
) {
    crate::common::PhysicsSystem::remake_physical(&this.game_object_rc(), parameters, mass);
    this.enable_controllers();
}

pub fn game_object_unmake_physical<This: GameObject + ?Sized>(this: &This) {
    this.disable_controllers();
    crate::common::PhysicsSystem::unmake_physical(&this.game_object_rc());
}

pub fn game_object_get_physical_radius<This: GameObject + ?Sized>(
    this: &This,
    center: &mut Vec3,
) -> f32 {
    if this.game_object_base().physical.borrow().is_some() {
        return crate::common::PhysicsSystem::get_bounding_radius(
            &this.game_object_rc(),
            false,
            center,
        );
    }
    let mut radius = -1.0f32;
    *center = Vec3::default();
    let instance = this.engine_object_base().instance.borrow().clone();
    if let Some(instance) = instance {
        let (sphere_radius, sphere_center) = instance.get_bounding_sphere(true);
        radius = sphere_radius;
        *center = sphere_center;
    }
    *center = this
        .engine_object_base()
        .transform
        .get()
        .transform_point3(*center);
    radius
}

pub fn game_object_get_center_of_mass<This: GameObject + ?Sized>(this: &This) -> Vec3 {
    if this.game_object_base().physical.borrow().is_some() {
        return crate::common::PhysicsSystem::get_center_of_mass(&this.game_object_rc());
    }
    this.get_position()
}

pub fn game_object_get_mass<This: GameObject + ?Sized>(this: &This) -> f32 {
    if this.game_object_base().physical.borrow().is_some() {
        return crate::common::PhysicsSystem::get_mass(&this.game_object_rc());
    }
    this.get_archetype().archetype_root_base().mass.get()
}

pub fn game_object_beam_object<This: GameObject + ?Sized>(
    this: &This,
    position: Vec3,
    orientation: Mat3,
    wake: bool,
) {
    crate::common::PhysicsSystem::beam_with_children(
        &this.game_object_rc(),
        position,
        orientation,
        wake,
    );
}

impl EngineObject for GameObjectBase {
    fn engine_object_base(&self) -> &EngineObjectBase {
        &self.base
    }
    fn engine_object_rc(&self) -> Rc<dyn EngineObject> {
        self.rc()
    }
    fn destruct(&self) {
        game_object_destruct(self)
    }
}

impl GameObject for GameObjectBase {
    fn game_object_base(&self) -> &GameObjectBase {
        self
    }
    fn game_object_rc(&self) -> Rc<dyn GameObject> {
        self.rc()
    }
}

impl IInstanceHandler for GameObjectBase {
    fn bounds(&self) -> BoundingSphere {
        crate::common::engine_object_bounds(self)
    }
    fn set_bounds(&self, bounds: BoundingSphere) {
        crate::common::engine_object_set_bounds(self, bounds)
    }
    fn initialize_instance(&self, instance: &Rc<EngineInstance>) {
        crate::common::engine_object_initialize_instance(self, instance)
    }
    fn create_instance(&self) {
        crate::common::engine_object_create_instance(self)
    }
    fn destroy_instance(&self) {
        crate::common::game_object_destroy_instance(self)
    }
    fn set_position(&self, position: Vec3) {
        crate::common::engine_object_set_position(self, position)
    }
    fn get_position(&self) -> Vec3 {
        crate::common::engine_object_get_position(self)
    }
    fn set_orientation(&self, orientation: Mat3) {
        crate::common::engine_object_set_orientation(self, orientation)
    }
    fn get_orientation(&self) -> Mat3 {
        crate::common::engine_object_get_orientation(self)
    }
    fn set_transform(&self, transform: Affine3) {
        crate::common::engine_object_set_transform(self, transform)
    }
    fn get_transform(&self) -> Affine3 {
        crate::common::engine_object_get_transform(self)
    }
    fn joint_changed(&self) -> bool {
        crate::common::engine_object_joint_changed(self)
    }
}

impl IPhysicsObjectUser for GameObjectBase {
    fn has_part(&self, part: u32) -> bool {
        game_object_has_part(self, part)
    }
}

#[derive(Default)]
pub struct GameObjectCreationOrder {
    pub this: Weak<Self>,
}

impl GameObjectCreationOrder {
    fn initial_instance() -> Rc<GameObjectCreationOrder> {
        GameObjectCreationOrder::new()
    }
    pub fn instance() -> Rc<GameObjectCreationOrder> {
        GAME_OBJECT_CREATION_ORDER_INSTANCE.with(Clone::clone)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self { this: this.clone() })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn compare(
        &self,
        left: Option<&Rc<dyn GameObject>>,
        right: Option<&Rc<dyn GameObject>>,
    ) -> i32 {
        match (left, right) {
            (None, None) => 0,
            (Some(left), Some(right)) if Rc::ptr_eq(left, right) => 0,
            (None, Some(_)) => -1,
            (Some(_), None) => 1,
            (Some(left), Some(right)) => match left
                .game_object_base()
                .creation_order
                .cmp(&right.game_object_base().creation_order)
            {
                std::cmp::Ordering::Less => -1,
                std::cmp::Ordering::Equal => 0,
                std::cmp::Ordering::Greater => 1,
            },
        }
    }
}

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum GameObjectClass {
    #[default]
    Object = 0,
    EquipmentObject = 1,
    DynamicAsteroid = 2,
    Loot = 3,
    Asteroid = 4,
    Mine = 5,
    Countermeasure = 6,
    Beam = 7,
    Guided = 8,
    Solar = 9,
    Ship = 10,
}

#[derive(Default)]
pub struct GameObjectPartInstance {
    pub this: Weak<Self>,
    pub part: Cell<u32>,
    pub instance: RefCell<Option<Rc<EngineInstance>>>,
    pub shield: Cell<bool>,
}

impl GameObjectPartInstance {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            part: Cell::new(Default::default()),
            instance: RefCell::new(Default::default()),
            shield: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<GameObjectPartInstance> {
        let copy = GameObjectPartInstance::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<GameObjectPartInstance>) {
        self.part.set(other.part.get());
        *self.instance.borrow_mut() = other.instance.borrow().clone();
        self.shield.set(other.shield.get());
    }
}

impl dyn GameObject {
    pub fn downcast<T: GameObject>(self: &Rc<Self>) -> Option<Rc<T>> {
        let any: Rc<dyn std::any::Any> = self.clone();
        any.downcast::<T>().ok()
    }
    pub fn is<T: GameObject>(&self) -> bool {
        let any: &dyn std::any::Any = self;
        any.is::<T>()
    }
    pub fn as_simple_object(self: &Rc<Self>) -> Option<Rc<dyn crate::common::SimpleObject>> {
        use crate::common::*;
        if let Some(value) = self.as_equipped_object() {
            return Some(value);
        }
        if let Some(value) = self.as_projectile() {
            return Some(value);
        }
        if let Some(value) = self.downcast::<Loot>() {
            return Some(value);
        }
        if let Some(value) = self.downcast::<Asteroid>() {
            return Some(value);
        }
        None
    }
    pub fn as_equipped_object(self: &Rc<Self>) -> Option<Rc<dyn crate::common::EquippedObject>> {
        use crate::common::*;
        if let Some(value) = self.downcast::<Ship>() {
            return Some(value);
        }
        if let Some(value) = self.downcast::<Solar>() {
            return Some(value);
        }
        None
    }
    pub fn as_projectile(self: &Rc<Self>) -> Option<Rc<dyn crate::common::Projectile>> {
        use crate::common::*;
        if let Some(value) = self.as_munition() {
            return Some(value);
        }
        if let Some(value) = self.downcast::<Mine>() {
            return Some(value);
        }
        if let Some(value) = self.downcast::<CounterMeasure>() {
            return Some(value);
        }
        None
    }
    pub fn as_munition(self: &Rc<Self>) -> Option<Rc<dyn crate::common::Munition>> {
        use crate::common::*;
        if let Some(value) = self.downcast::<Guided>() {
            return Some(value);
        }
        if let Some(value) = self.downcast::<Beam>() {
            return Some(value);
        }
        None
    }
}
