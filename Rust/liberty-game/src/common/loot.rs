use crate::common::ArchetypeEquipment;
use crate::common::ArchetypeRoot;
use crate::common::EngineObject;
use crate::common::EngineObjectBase;
use crate::common::GameConstants;
use crate::common::GameObject;
use crate::common::GameObjectBase;
use crate::common::GameObjectClass;
use crate::common::ICommonObjectLink;
use crate::common::IWatchable;
use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::common::PhysicsSystem;
use crate::common::PhysicsSystemCreateParameters;
use crate::common::SimpleObject;
use crate::common::SimpleObjectBase;
use crate::common::SimpleObjectCreateParameters;
use crate::common::SimpleObjectCreateParametersBase;
use crate::common::StringId;
use crate::common::UpdateLevel;
use crate::common::WatchableState;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::BoundingSphere;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::IInstanceHandler;
use liberty_physics::world::IPhysicsObjectUser;
use liberty_platform::Log;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct Loot {
    pub this: Weak<Self>,
    pub base: SimpleObjectBase,
    pub owner: Cell<ObjectId>,
    pub ids_name: Cell<StringId>,
    pub contents: RefCell<Option<Rc<dyn ArchetypeEquipment>>>,
    pub units: Cell<u32>,
    pub contents_hit_points: Cell<f32>,
    pub owner_safe_time: Cell<f32>,
    pub tractorable_by_ai: Cell<bool>,
    pub temporary: Cell<bool>,
}

impl Loot {
    pub fn new(object_class: GameObjectClass) -> Rc<Self> {
        let base = SimpleObjectBase::new(object_class);
        base.r#type.set(ObjectType::Loot);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            owner: Cell::new(ObjectId::default()),
            ids_name: Cell::new(StringId::default()),
            contents: RefCell::new(None),
            units: Cell::new(0),
            contents_hit_points: Cell::new(0.0),
            owner_safe_time: Cell::new(0.0),
            tractorable_by_ai: Cell::new(true),
            temporary: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn contents_archetype(&self) -> Option<Rc<dyn ArchetypeEquipment>> {
        self.contents.borrow().clone()
    }
    pub fn required_contents(&self) -> Rc<dyn ArchetypeEquipment> {
        self.contents
            .borrow()
            .clone()
            .expect("The loot has no contents.")
    }
    pub fn can_ai_tractor(&self) -> bool {
        self.tractorable_by_ai.get()
    }
    pub fn cast_game_object(object: Option<&Rc<dyn GameObject>>) -> Option<Rc<Loot>> {
        object.and_then(|object| object.downcast::<Loot>())
    }
    pub fn cast_i_common_object_link(base: Option<&Rc<dyn ICommonObjectLink>>) -> Option<Rc<Loot>> {
        match base {
            Some(base) => Self::cast_game_object(base.common_object().as_ref()),
            None => None,
        }
    }
    pub fn initialize_create_parameters(&self, parms: &Rc<LootCreateParameters>) {
        self.owner.set(parms.owner.get());
        if self.owner.get() != ObjectId::none() {
            self.owner_safe_time
                .set(GameConstants::loot_owner_safe_time());
        }
        self.ids_name.set(parms.ids_name.get());
        *self.contents.borrow_mut() = parms.contents.borrow().clone();
        self.units.set(parms.units.get());
        self.contents_hit_points
            .set(parms.contents_hit_points.get());
        self.tractorable_by_ai.set(parms.can_ai_tractor.get());
        self.temporary.set(parms.temporary.get());
        let simple: Rc<dyn SimpleObjectCreateParameters> = parms.clone();
        crate::common::simple_object_initialize(self, &simple);
    }
}

impl EngineObject for Loot {
    fn engine_object_base(&self) -> &EngineObjectBase {
        &self.base.base.base
    }
    fn engine_object_rc(&self) -> Rc<dyn EngineObject> {
        self.rc()
    }
    fn destruct(&self) {
        crate::common::simple_object_destruct(self)
    }
}

impl GameObject for Loot {
    fn game_object_base(&self) -> &GameObjectBase {
        &self.base.base
    }
    fn game_object_rc(&self) -> Rc<dyn GameObject> {
        self.rc()
    }
    fn open(&self, root: Rc<dyn ArchetypeRoot>) {
        crate::common::simple_object_open(self, root)
    }
    fn update(&self, delta: f32, level: UpdateLevel) -> i32 {
        self.update_zones();
        if self.owner_safe_time.get() > 0.0 {
            self.owner_safe_time.set(self.owner_safe_time.get() - delta);
            if self.owner_safe_time.get() <= 0.0 {
                let object: Rc<dyn GameObject> = self.rc();
                PhysicsSystem::set_collision_group(
                    &object,
                    PhysicsSystem::collision_group_of(self.simple_object_base().id.get()),
                );
            }
        }
        crate::common::game_object_update(self, delta, level)
    }
    fn unmake_physical(&self) {
        crate::common::simple_object_unmake_physical(self)
    }
    fn get_physical_radius(&self, center: &mut Vector) -> f32 {
        crate::common::simple_object_get_physical_radius(self, center)
    }
    fn beam_object(&self, position: Vector, orientation: Matrix3, wake: bool) {
        crate::common::simple_object_beam_object(self, position, orientation, wake)
    }
}

impl SimpleObject for Loot {
    fn simple_object_base(&self) -> &SimpleObjectBase {
        &self.base
    }
    fn simple_object_rc(&self) -> Rc<dyn SimpleObject> {
        self.rc()
    }
    fn initialize_physics(&self, velocity: Vector, angular_velocity: Vector) {
        let parms = PhysicsSystemCreateParameters::new();
        parms.unmovable.set(false);
        parms
            .mass
            .set(self.get_archetype().archetype_root_base().mass.get());
        parms
            .system
            .set(self.required_object_database().required_system().get_id());
        let owner = self.owner.get();
        parms.collision_group.set(PhysicsSystem::collision_group_of(
            if owner != ObjectId::none() {
                owner
            } else {
                self.simple_object_base().id.get()
            },
        ));
        parms.anim_technique.set(GameObjectBase::ANIM_ATTACHED);
        let object: Rc<dyn GameObject> = self.rc();
        PhysicsSystem::make_physical(object.clone(), &parms);
        if self.game_object_base().physical.borrow().is_some() {
            PhysicsSystem::add_to_velocity(&object, velocity);
            PhysicsSystem::add_to_local_angular_velocity(
                &object,
                self.get_orientation().transpose() * angular_velocity,
            );
        } else {
            Log::error(&format!(
                "Loot.InitializePhysics failed for {} (containing {}). Verify its 'DA_archetype' data! NOT ignorable.",
                self.get_archetype()
                    .archetype_root_base()
                    .nickname
                    .get()
                    .get_string(),
                self.required_contents()
                    .archetype_root_base()
                    .nickname
                    .get()
                    .get_string()
            ));
        }
    }
    fn get_name(&self) -> StringId {
        if self.ids_name.get() != StringId::None {
            return self.ids_name.get();
        }
        self.required_contents()
            .archetype_root_base()
            .ids_name
            .get()
    }
    fn set_hit_points(&self, hit_points: f32) {
        if self
            .required_contents()
            .archetype_root_base()
            .nickname
            .get()
            .get_id()
            == self
                .get_archetype()
                .archetype_root_base()
                .nickname
                .get()
                .get_id()
        {
            self.contents_hit_points.set(hit_points);
        }
        crate::common::simple_object_set_hit_points(self, hit_points);
    }
}

impl IInstanceHandler for Loot {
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
    fn set_position(&self, position: Vector) {
        crate::common::engine_object_set_position(self, position)
    }
    fn get_position(&self) -> Vector {
        crate::common::engine_object_get_position(self)
    }
    fn set_orientation(&self, orientation: Matrix3) {
        crate::common::engine_object_set_orientation(self, orientation)
    }
    fn get_orientation(&self) -> Matrix3 {
        crate::common::engine_object_get_orientation(self)
    }
    fn set_transform(&self, transform: Transform) {
        crate::common::engine_object_set_transform(self, transform)
    }
    fn get_transform(&self) -> Transform {
        crate::common::engine_object_get_transform(self)
    }
    fn joint_changed(&self) -> bool {
        crate::common::engine_object_joint_changed(self)
    }
}

impl IPhysicsObjectUser for Loot {
    fn has_part(&self, part: u32) -> bool {
        crate::common::game_object_has_part(self, part)
    }
}

impl IWatchable for Loot {
    fn watchable_state(&self) -> Rc<WatchableState> {
        crate::common::simple_object_watchable_state(self)
    }
}

#[derive(Default)]
pub struct LootCreateParameters {
    pub this: Weak<Self>,
    pub base: SimpleObjectCreateParametersBase,
    pub owner: Cell<ObjectId>,
    pub ids_name: Cell<StringId>,
    pub contents: RefCell<Option<Rc<dyn ArchetypeEquipment>>>,
    pub units: Cell<u32>,
    pub contents_hit_points: Cell<f32>,
    pub can_ai_tractor: Cell<bool>,
    pub temporary: Cell<bool>,
}

impl LootCreateParameters {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: SimpleObjectCreateParametersBase::new(),
            owner: Cell::new(ObjectId::default()),
            ids_name: Cell::new(StringId::default()),
            contents: RefCell::new(None),
            units: Cell::new(0),
            contents_hit_points: Cell::new(0.0),
            can_ai_tractor: Cell::new(false),
            temporary: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl SimpleObjectCreateParameters for LootCreateParameters {
    fn simple_object_create_parameters_base(&self) -> &SimpleObjectCreateParametersBase {
        &self.base
    }
    fn simple_object_create_parameters_rc(&self) -> Rc<dyn SimpleObjectCreateParameters> {
        self.rc()
    }
}
