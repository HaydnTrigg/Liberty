use crate::common::Archetype;
use crate::common::ArchetypeCollisionGroup;
use crate::common::ArchetypeDamageObjectInfoList;
use crate::common::ArchetypeFuseIgnitionList;
use crate::common::ArchetypeId;
use crate::common::CacheString;
use crate::common::CollisionGroupState;
use crate::common::CollisionGroupStatus;
use crate::common::CollisionGroupType;
use crate::common::DamageEntrySubObjectFate;
use crate::common::EquipType;
use crate::common::EquippedObject;
use crate::common::ExplosiveImpulses;
use crate::common::GameObject;
use crate::common::GameObjectBase;
use crate::common::GameObjectClass;
use crate::common::GeometrySphere;
use crate::common::Hierarchy;
use crate::common::IdString;
use crate::common::PhysicsSystem;
use crate::common::PhysicsSystemCreateParameters;
use crate::common::PhysicsSystemDetachParameters;
use crate::common::notifications::CollisionGroupDamagedNotification;
use crate::common::notifications::CollisionGroupDetachedNotification;
use crate::common::notifications::CollisionGroupVanishedNotification;
use crate::common::notifications::Notification;
use liberty_engine::components::EngineHost;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::HardpointConnectResult;
use liberty_engine::scene::HardpointInfo;
use liberty_engine::scene::IInstanceHandler;
use liberty_engine::scene::PartName;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct CollisionGroupInstance {
    pub this: Weak<Self>,
    pub owner: Option<Weak<dyn EquippedObject>>,
    pub group: Rc<ArchetypeCollisionGroup>,
    pub root_instance: RefCell<Option<Rc<EngineInstance>>>,
    pub hit_points: Cell<f32>,
    pub state: Cell<CollisionGroupStatus>,
    pub fate: Cell<DamageEntrySubObjectFate>,
    pub debris_object: RefCell<Option<Rc<dyn GameObject>>>,
    pub sphere_cached: Cell<bool>,
    pub sphere_radius: Cell<f32>,
    pub sphere_center: Cell<Vector>,
}

impl CollisionGroupInstance {
    pub fn new(group: Rc<ArchetypeCollisionGroup>, owner: Rc<dyn EquippedObject>) -> Rc<Self> {
        let instance = owner.engine_object_base().instance.borrow().clone();
        let root_instance =
            Hierarchy::find_child(instance.as_ref(), Some(&group.part.borrow().get_string()));
        let hit_points = group.hit_points.get() as f32;
        let value = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            owner: Some(Rc::downgrade(&owner)),
            group,
            root_instance: RefCell::new(root_instance),
            hit_points: Cell::new(hit_points),
            state: Cell::new(Default::default()),
            fate: Cell::new(DamageEntrySubObjectFate::Alive),
            debris_object: RefCell::new(None),
            sphere_cached: Cell::new(false),
            sphere_radius: Cell::new(0.0),
            sphere_center: Cell::new(Vector::default()),
        });
        value.load_damage_objects();
        value
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn owner_rc(&self) -> Rc<dyn EquippedObject> {
        self.owner
            .as_ref()
            .and_then(Weak::upgrade)
            .expect("The collision group's owner is gone.")
    }
    pub fn get_id(&self) -> u16 {
        self.group.id.get()
    }
    pub fn is_dead(&self) -> bool {
        self.state.get() == CollisionGroupStatus::Dead
            || self.state.get() == CollisionGroupStatus::Destroyed
    }
    pub fn is_destroyed(&self) -> bool {
        self.state.get() == CollisionGroupStatus::Destroyed
    }
    pub fn destruct(&self) {
        let debris = self.debris_object.borrow().clone();
        if let Some(debris) = debris {
            debris.release();
        }
        self.free_damage_objects();
    }
    pub fn delete(&self) {
        self.destruct()
    }
    pub fn get_max_hit_points(&self) -> f32 {
        self.group.hit_points.get() as f32
    }
    pub fn set_hit_points(&self, hit_points: f32) {
        let previous_hit_points = self.hit_points.get();
        self.hit_points.set(hit_points);
        if hit_points > 0.0 && hit_points < previous_hit_points {
            let notification: Rc<dyn Notification> =
                CollisionGroupDamagedNotification::new(&self.rc());
            self.owner_rc().notify(&notification);
        }
    }
    pub fn get_hit_points(&self) -> f32 {
        self.hit_points.get()
    }
    pub fn get_relative_health(&self) -> f32 {
        self.get_hit_points() / self.group.hit_points.get() as f32
    }
    pub fn set_relative_health(&self, health: f32) {
        self.hit_points
            .set(self.group.hit_points.get() as f32 * health);
    }
    pub fn get_collision_group_state(&self, state: &mut CollisionGroupState) {
        state.id = self.group.id.get();
        state.health = self.get_relative_health();
    }
    pub fn get_root_instance(&self) -> Option<Rc<EngineInstance>> {
        if self.state.get() != CollisionGroupStatus::Destroyed {
            return self.root_instance.borrow().clone();
        }
        None
    }
    pub fn is_instance_in_group(&self, instance: Option<&Rc<EngineInstance>>) -> bool {
        if self.state.get() != CollisionGroupStatus::Destroyed {
            let root = self.root_instance.borrow().clone();
            return Hierarchy::is_descendant(root.as_ref(), instance);
        }
        false
    }
    pub fn instance_depth_in_group(&self, instance: Option<&Rc<EngineInstance>>) -> i32 {
        if self.state.get() != CollisionGroupStatus::Destroyed {
            let root = self.root_instance.borrow().clone();
            return Hierarchy::get_depth(root.as_ref(), instance);
        }
        -1
    }
    pub fn kill(&self, how: DamageEntrySubObjectFate) {
        self.state.set(CollisionGroupStatus::Dead);
        self.fate.set(how);
    }
    pub fn take_debris_object(&self) -> Option<Rc<dyn GameObject>> {
        self.debris_object.borrow_mut().take()
    }
    pub fn get_velocity(&self, velocity: &mut Vector) -> bool {
        *velocity = Vector::new(0.0, 0.0, 0.0);
        let root = self.root_instance.borrow().clone();
        if self.state.get() == CollisionGroupStatus::Destroyed || root.is_none() {
            return false;
        }
        *velocity = PhysicsSystem::get_velocity(&Hierarchy::require_object(root.as_ref()));
        true
    }
    pub fn get_center_of_mass(&self, center: &mut Vector) -> bool {
        *center = Vector::new(0.0, 0.0, 0.0);
        let Some(root) = self.get_root_instance() else {
            return false;
        };
        if !self.sphere_cached.get() {
            self.sphere_cached.set(true);
            let mut radius = self.sphere_radius.get();
            let mut sphere_center = self.sphere_center.get();
            self.get_bounding_sphere(&root, &mut radius, &mut sphere_center);
            self.sphere_radius.set(radius);
            self.sphere_center.set(sphere_center);
        }
        *center = root.transform().rotate_translate(self.sphere_center.get());
        true
    }
    pub fn get_radius(&self, radius: &mut f32) {
        *radius = 0.0;
        let root = self.root_instance.borrow().clone();
        let Some(root) = root.filter(|_| self.state.get() != CollisionGroupStatus::Destroyed)
        else {
            return;
        };
        if !self.sphere_cached.get() {
            self.sphere_cached.set(true);
            let mut sphere_radius = self.sphere_radius.get();
            let mut sphere_center = self.sphere_center.get();
            self.get_bounding_sphere(&root, &mut sphere_radius, &mut sphere_center);
            self.sphere_radius.set(sphere_radius);
            self.sphere_center.set(sphere_center);
        }
        *radius = self.sphere_radius.get();
    }
    pub fn destroy(&self) {
        let root = self.root_instance.borrow().clone();
        if let Some(root) = root.filter(|_| self.group.separable.get()) {
            let owner = self.owner_rc();
            let owner_object: Rc<dyn GameObject> = owner.clone();
            self.attach_damage_objects(&owner_object, &self.group.parent_damage_objects);
            let fate = self.fate.get();
            if fate == DamageEntrySubObjectFate::Debris {
                let mut parent_impulse = Vector::default();
                let mut group_impulse = Vector::default();
                let mut point = Vector::default();
                ExplosiveImpulses::compute(
                    Some(&root),
                    &mut parent_impulse,
                    &mut group_impulse,
                    &mut point,
                );
                parent_impulse *= self.group.parent_impulse.get();
                group_impulse *= self.group.child_impulse.get();
                let parameters = PhysicsSystemDetachParameters::new();
                parameters.mass.set(self.group.mass.get());
                if self.group.has_rotation_inertia.get() {
                    parameters.inertia.set(self.group.rotation_inertia.get());
                    parameters.has_inertia.set(true);
                }
                parameters.linear_damping.set(0.0);
                parameters.angular_damping.set(Vector::new(0.0, 0.0, 0.0));
                parameters
                    .collision_group
                    .set(PhysicsSystem::collision_group_of(
                        owner.simple_object_base().id.get(),
                    ));
                let debris = PhysicsSystem::detach_part(&root, &parameters);
                *self.debris_object.borrow_mut() = debris.clone();
                if let Some(debris) = debris {
                    self.attach_damage_objects(&debris, &self.group.group_damage_objects);
                    if debris.game_object_base().physical.borrow().is_some() {
                        PhysicsSystem::add_impulse_at_point(&debris, group_impulse, point);
                    }
                    if owner.game_object_base().physical.borrow().is_some() {
                        PhysicsSystem::add_impulse_at_point(&owner_object, parent_impulse, point);
                    }
                    let notification: Rc<dyn Notification> =
                        CollisionGroupDetachedNotification::new(&self.rc());
                    owner.notify(&notification);
                }
            } else if fate == DamageEntrySubObjectFate::Disappear
                || fate == DamageEntrySubObjectFate::Loot
                || fate == DamageEntrySubObjectFate::LootSilent
            {
                let notification: Rc<dyn Notification> =
                    CollisionGroupVanishedNotification::new(&self.rc());
                owner.notify(&notification);
                PhysicsSystem::destroy_part(&root);
            }
            *self.root_instance.borrow_mut() = None;
        }
        self.state.set(CollisionGroupStatus::Destroyed);
    }
    pub fn name(&self) -> CacheString {
        self.group.part.borrow().clone()
    }
    pub fn get_collision_group_type(&self) -> CollisionGroupType {
        self.group.r#type.get()
    }
    pub fn is_engine(&self) -> bool {
        let r#type = self.group.r#type.get();
        r#type >= CollisionGroupType::Engine && r#type <= CollisionGroupType::BottomEngine
    }
    pub fn destroys_parent(&self) -> bool {
        self.group.destroy_parent.get()
    }
    pub fn is_root_health_proxy(&self) -> bool {
        self.group.root_health_proxy.get()
    }
    pub fn explosion_type_name(&self) -> IdString {
        self.group.separation_explosion.get()
    }
    pub fn debris_type_name(&self) -> IdString {
        self.group.debris_type.get()
    }
    pub fn fuse_ignitions(&self) -> Rc<ArchetypeFuseIgnitionList> {
        self.group.fuses.clone()
    }
    pub fn linked_equipment_type(&self) -> EquipType {
        self.group.linked_equipment_type.get()
    }
    pub fn linked_equipment_damage(&self) -> f32 {
        self.group.linked_equipment_damage.get()
    }
    pub fn explosion_resistance(&self) -> f32 {
        self.group.explosion_resistance.get()
    }
    pub fn get_bounding_sphere(
        &self,
        root: &Rc<EngineInstance>,
        radius: &mut f32,
        center: &mut Vector,
    ) {
        let (root_radius, mut root_center) = root.get_bounding_sphere(false);
        let root_transform = root.transform();
        root_center = root_transform.rotate_translate(root_center);
        let mut min_x = root_center.x - root_radius;
        let mut max_x = root_center.x + root_radius;
        let mut min_y = root_center.y - root_radius;
        let mut max_y = root_center.y + root_radius;
        let mut min_z = root_center.z - root_radius;
        let mut max_z = root_center.z + root_radius;
        let owner = self.owner_rc();
        let mut spheres: Vec<GeometrySphere> = Vec::new();
        for child in root.descendants() {
            if owner.instance_to_sub_object_id(Some(&child)) != self.group.id.get() {
                continue;
            }
            let (child_radius, child_center) = child.get_bounding_sphere(false);
            let sphere = GeometrySphere {
                center: child.transform().rotate_translate(child_center),
                radius: child_radius,
            };
            spheres.push(sphere);
            min_x = net_min(min_x, sphere.center.x - sphere.radius);
            max_x = net_max(max_x, sphere.center.x + sphere.radius);
            min_y = net_min(min_y, sphere.center.y - sphere.radius);
            max_y = net_max(max_y, sphere.center.y + sphere.radius);
            min_z = net_min(min_z, sphere.center.z - sphere.radius);
            max_z = net_max(max_z, sphere.center.z + sphere.radius);
        }
        *center = Vector::new(max_x + min_x, max_y + min_y, max_z + min_z) * 0.5;
        *radius = net_max(net_max(max_x - min_x, max_y - min_y), max_z - min_z) * 0.5;
        let mut reach = (*center - root_center).magnitude() + root_radius;
        if reach > *radius {
            *radius = reach;
        }
        for sphere in &spheres {
            reach = (sphere.center - *center).magnitude() + sphere.radius;
            if reach > *radius {
                *radius = reach;
            }
        }
        *center = root_transform.inverse_rotate_translate(*center);
    }
    pub fn attach_damage_objects(
        &self,
        object: &Rc<dyn GameObject>,
        list: &Rc<ArchetypeDamageObjectInfoList>,
    ) {
        let owner = self.owner_rc();
        let entries = list.base.borrow().clone();
        for entry in entries {
            let mut parent: Option<Rc<EngineInstance>> = None;
            let mut hardpoint = HardpointInfo::default();
            let instance = object.engine_object_base().instance.borrow().clone();
            let hardpoint_name = entry.hardpoint.borrow().clone();
            if !Hierarchy::find_hardpoint_in_parent_space(
                instance.as_ref(),
                Some(&hardpoint_name.get_string()),
                &mut parent,
                &mut hardpoint,
            ) || owner.is_damaged_object_attached(&hardpoint_name)
            {
                continue;
            }
            let Some(archetype) = Archetype::get_simple_by_name(entry.archetype_nickname.get())
            else {
                continue;
            };
            owner.attaching_damaged_object(&hardpoint_name);
            archetype.load();
            let client_object = archetype
                .archetype_root_base()
                .client_object
                .borrow()
                .clone();
            if let Some(client_object) = client_object {
                client_object.load();
            }
            let damage_object = GameObjectBase::alloc(GameObjectClass::Object);
            let handler: Rc<dyn IInstanceHandler> = damage_object.clone();
            archetype.create_instance(Some(&handler));
            damage_object.open(archetype.clone());
            let damage_instance = damage_object.engine_object_base().instance.borrow().clone();
            if EngineHost::engine().hardpoints().connect(
                parent.as_ref(),
                &PartName::from_name(&hardpoint_name.get_string()),
                damage_instance.as_ref(),
                &PartName::from_name("DpConnect"),
            ) == HardpointConnectResult::Ok
            {
                if let Some(damage_instance) =
                    damage_object.engine_object_base().instance.borrow().clone()
                {
                    damage_instance.update_joints();
                }
                let parameters = PhysicsSystemCreateParameters::new();
                parameters.unmovable.set(false);
                parameters
                    .mass
                    .set(archetype.archetype_root_base().mass.get());
                parameters.collision_state.set(true);
                parameters.system.set(owner.game_object_base().system.get());
                parameters
                    .collision_group
                    .set(PhysicsSystem::get_collision_group(object));
                PhysicsSystem::make_physical(damage_object.clone(), &parameters);
                PhysicsSystem::attach(object, &damage_object);
            }
            archetype.release();
        }
    }
    pub fn load_damage_objects(&self) {
        Self::load_damage_object_archetypes(&self.group.parent_damage_objects, true);
        Self::load_damage_object_archetypes(&self.group.group_damage_objects, true);
    }
    pub fn free_damage_objects(&self) {
        Self::load_damage_object_archetypes(&self.group.parent_damage_objects, false);
        Self::load_damage_object_archetypes(&self.group.group_damage_objects, false);
    }
    pub fn load_damage_object_archetypes(list: &Rc<ArchetypeDamageObjectInfoList>, load: bool) {
        let entries = list.base.borrow().clone();
        for entry in entries {
            let Some(archetype) =
                Archetype::get_simple(ArchetypeId::new(entry.archetype_nickname.get().get_id()))
            else {
                continue;
            };
            if load {
                archetype.load();
            } else {
                archetype.release();
            }
        }
    }
}

fn net_min(x: f32, y: f32) -> f32 {
    if x != y {
        if !x.is_nan() {
            return if x < y { x } else { y };
        }
        return x;
    }
    if x.is_sign_negative() { x } else { y }
}

fn net_max(x: f32, y: f32) -> f32 {
    if x != y {
        if !x.is_nan() {
            return if y < x { x } else { y };
        }
        return x;
    }
    if y.is_sign_negative() { x } else { y }
}
