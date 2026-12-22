use crate::common::ActivateResult;
use crate::common::ArchetypeEquipment;
use crate::common::ArchetypeEquippedObject;
use crate::common::BaseId;
use crate::common::CacheString;
use crate::common::CollisionGroupManager;
use crate::common::CollisionGroupState;
use crate::common::ControlExclusion;
use crate::common::Costume;
use crate::common::DamageEntrySubObjectFate;
use crate::common::DamageList;
use crate::common::Equip;
use crate::common::EquipManager;
use crate::common::EquipType;
use crate::common::EquipmentItem;
use crate::common::EquipmentItemList;
use crate::common::EquipmentItemVector;
use crate::common::ExternalEquip;
use crate::common::GameObject;
use crate::common::GameObjectClass;
use crate::common::GeometrySphere;
use crate::common::ICommonObjectLink;
use crate::common::INotify;
use crate::common::SimpleObject;
use crate::common::SimpleObjectBase;
use crate::common::SimpleObjectCreateParameters;
use crate::common::SimpleObjectCreateParametersBase;
use crate::common::SpaceObject;
use crate::common::SpaceObjectDatabase;
use crate::common::StringId;
use crate::common::SubObjectIds;
use crate::common::UpdateLevel;
use crate::common::ai::BehaviorManager;
use crate::common::ai::BehaviorType;
use crate::common::notifications::Notification;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::animation::AnimationTime;
use liberty_engine::scene::animation::ScriptInstance;
use liberty_engine::scene::animation::{AnimationOptions, ScriptStart};
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct EquippedObjectBase {
    pub base: SimpleObjectBase,
    pub equip_manager: Rc<EquipManager>,
    pub vibe: Cell<i32>,
    pub comm_costume: RefCell<Costume>,
    pub voice_id: Cell<u32>,
    pub cloak_percentage: Cell<f32>,
    pub collision_group_manager: Rc<CollisionGroupManager>,
    pub recovers: Cell<bool>,
    pub base_2: Cell<BaseId>,
    pub dock_target: Cell<BaseId>,
    pub notifier: RefCell<Option<Rc<dyn INotify>>>,
    pub explosion_sphere_valid: Cell<bool>,
    pub explosion_radius: Cell<f32>,
    pub explosion_center: Cell<Vector>,
    pub dock_animations: RefCell<Vec<Rc<EquippedObjectDockAnimation>>>,
    pub control_exclusion: Cell<ControlExclusion>,
    pub behavior_manager: RefCell<Option<Rc<BehaviorManager>>>,
    pub power: Cell<f32>,
    pub max_power: Cell<f32>,
    pub own_behavior: Cell<BehaviorType>,
}

impl EquippedObjectBase {
    pub const HEALTH_EQUIP_TYPES: EquipType = EquipType(7904);
    pub fn new(object_class: GameObjectClass, owner: Weak<dyn EquippedObject>) -> Self {
        let equip_manager = EquipManager::new();
        if equip_manager.owner.borrow().is_none() {
            *equip_manager.owner.borrow_mut() = Some(owner.clone());
        }
        Self {
            base: SimpleObjectBase::new(object_class),
            equip_manager,
            vibe: Cell::new(-1),
            comm_costume: RefCell::new(Costume::default()),
            voice_id: Cell::new(0),
            cloak_percentage: Cell::new(0.0),
            collision_group_manager: CollisionGroupManager::new_weak(owner),
            recovers: Cell::new(false),
            base_2: Cell::new(BaseId::default()),
            dock_target: Cell::new(BaseId::default()),
            notifier: RefCell::new(None),
            explosion_sphere_valid: Cell::new(false),
            explosion_radius: Cell::new(0.0),
            explosion_center: Cell::new(Vector::default()),
            dock_animations: RefCell::new(Vec::new()),
            control_exclusion: Cell::new(ControlExclusion::default()),
            behavior_manager: RefCell::new(None),
            power: Cell::new(0.0),
            max_power: Cell::new(0.0),
            own_behavior: Cell::new(BehaviorType::None),
        }
    }
    pub fn cast_game_object(object: Option<&Rc<dyn GameObject>>) -> Option<Rc<dyn EquippedObject>> {
        object.and_then(|object| object.as_equipped_object())
    }
    pub fn cast_i_common_object_link(
        base: Option<&Rc<dyn ICommonObjectLink>>,
    ) -> Option<Rc<dyn EquippedObject>> {
        match base {
            Some(base) => EquippedObjectBase::cast_game_object(base.common_object().as_ref()),
            None => None,
        }
    }
}

pub trait EquippedObject: SimpleObject {
    fn equipped_object_base(&self) -> &EquippedObjectBase;
    fn equipped_object_rc(&self) -> Rc<dyn EquippedObject>;
    fn is_cloaked(&self) -> bool {
        self.equipped_object_base().cloak_percentage.get() >= 1.0
    }
    fn equipped_archetype(&self) -> Rc<dyn ArchetypeEquippedObject> {
        let any: Rc<dyn Any> = self.get_archetype();
        let any = match any.downcast::<crate::common::ArchetypeShip>() {
            Ok(value) => return value,
            Err(any) => any,
        };
        match any.downcast::<crate::common::ArchetypeSolar>() {
            Ok(value) => value,
            Err(_) => panic!("Unable to cast the archetype to Archetype.EquippedObject."),
        }
    }
    fn is_base(&self) -> bool {
        self.equipped_object_base().base_2.get() != BaseId::none()
    }
    fn get_base(&self) -> BaseId {
        self.equipped_object_base().base_2.get()
    }
    fn get_dock_target(&self) -> BaseId {
        self.equipped_object_base().dock_target.get()
    }
    fn get_power_ratio(&self) -> f32 {
        let base = self.equipped_object_base();
        if base.max_power.get() <= 0.0 {
            return 0.0;
        }
        base.power.get() / base.max_power.get()
    }
    fn get_vibe(&self) -> i32 {
        self.equipped_object_base().vibe.get()
    }
    fn connect_i_notify(&self, notify: Option<Rc<dyn INotify>>) {
        equipped_object_connect_i_notify(self, notify)
    }
    fn disconnect_default(&self) {
        equipped_object_disconnect_default(self)
    }
    fn notify(&self, notification: &Rc<dyn Notification>) {
        equipped_object_notify(self, notification)
    }
    fn initialize_create_parameters(&self, parameters: &Rc<dyn EquippedObjectCreateParameters>) {
        equipped_object_initialize_create_parameters(self, parameters)
    }
    fn load_collision_groups(&self, groups: &mut Vec<CollisionGroupState>) {
        let owner = self.equipped_object_rc();
        for state in groups.iter() {
            let archetype_group = self
                .equipped_archetype()
                .get_group_by_id(state.id)
                .expect("The archetype has no collision group of the id.");
            let group = crate::common::CollisionGroupInstance::new(archetype_group, owner.clone());
            group.set_relative_health(state.health);
            if state.health == 0.0 {
                group.kill(crate::common::DamageEntrySubObjectFate::Disappear);
            }
            self.equipped_object_base()
                .collision_group_manager
                .add_group(&group);
        }
        self.equipped_object_base()
            .collision_group_manager
            .destroy_dead_groups();
    }
    fn get_collision_group_states(&self, groups: &mut Vec<CollisionGroupState>) {
        let traverser = crate::common::CollisionGroupTraverser::new();
        while let Some(group) = self
            .equipped_object_base()
            .collision_group_manager
            .traverse(&traverser)
        {
            let mut state = CollisionGroupState::default();
            group.get_collision_group_state(&mut state);
            groups.push(state);
        }
    }
    fn is_damaged_object_attached(&self, hardpoint: &CacheString) -> bool {
        self.simple_object_base()
            .damaged_hardpoints
            .borrow()
            .contains(&hardpoint.value)
    }
    fn attaching_damaged_object(&self, hardpoint: &CacheString) {
        self.simple_object_base()
            .damaged_hardpoints
            .borrow_mut()
            .insert(hardpoint.value.clone());
    }
    fn load_equip_and_cargo(&self, equipment: &Rc<EquipmentItemVector>, clear: bool) {
        equipped_object_load_equip_and_cargo(self, equipment, clear)
    }
    fn clear_equip_and_cargo(&self) {
        equipped_object_clear_equip_and_cargo(self)
    }
    fn add_item(&self, item: &Rc<EquipmentItem>) -> bool {
        equipped_object_add_item(self, item)
    }
    fn add_equipped_item(&self, item: &Rc<EquipmentItem>) -> bool {
        let Some(equipment_archetype) =
            crate::common::Archetype::get_equipment(item.get_archetype_id())
        else {
            liberty_platform::Log::warning(&format!(
                "Object({}) missing equipment archetype({:X})",
                self.get_archetype()
                    .archetype_root_base()
                    .nickname
                    .get()
                    .get_string(),
                item.get_archetype_id().value
            ));
            return false;
        };
        let Some(equip) =
            self.alloc_equip(item.get_id(), &equipment_archetype, item.temporary.get())
        else {
            return false;
        };
        equip.set_hit_points(
            item.get_status() * equipment_archetype.archetype_root_base().hit_points.get(),
        );
        if !item.is_internal() {
            let external = equip.as_external_equip();
            if let Some(external) = external {
                external.connect(&item.get_hardpoint().get_string());
            } else {
                liberty_platform::Log::warning(&format!(
                    "Object({}) tried to connect internal type({}) to hardpoint({}). Ignorable.",
                    self.get_archetype()
                        .archetype_root_base()
                        .nickname
                        .get()
                        .get_string(),
                    equipment_archetype
                        .archetype_root_base()
                        .nickname
                        .get()
                        .get_string(),
                    item.get_hardpoint().get_string()
                ));
            }
        }
        self.equipped_object_base()
            .equip_manager
            .add_new_equipment(&equip);
        true
    }
    fn add_cargo_item(&self, item: &Rc<EquipmentItem>) -> bool {
        let Some(equipment_archetype) =
            crate::common::Archetype::get_equipment(item.get_archetype_id())
        else {
            liberty_platform::Log::warning(&format!(
                "Object({}) missing equipment archetype({:X})",
                self.get_archetype()
                    .archetype_root_base()
                    .nickname
                    .get()
                    .get_string(),
                item.get_archetype_id().value
            ));
            return false;
        };
        let cargo = crate::common::CargoEquip::new(
            &self.equipped_object_rc(),
            item.get_id(),
            &equipment_archetype,
            item.temporary.get(),
        );
        cargo.initialize(
            item.get_status(),
            item.get_count() as u32,
            &item.get_hardpoint(),
        );
        let cargo: Rc<dyn Equip> = cargo;
        self.equipped_object_base()
            .equip_manager
            .add_new_equipment(&cargo);
        true
    }
    fn sync_cargo(&self, list: &Rc<EquipmentItemList>) {
        let manager = self.equipped_object_base().equip_manager.clone();
        for equip in manager.equipment(EquipType::Cargo, false) {
            let cargo = equip
                .downcast::<crate::common::CargoEquip>()
                .expect("Unable to cast the equipment to CargoEquip.");
            let item = list.find_equipment_item_id(cargo.get_id());
            if let Some(item) = item {
                cargo.set_count(item.get_count() as u32);
                cargo.set_hit_points(item.get_status() * cargo.get_max_hit_points());
            } else {
                cargo.set_count(0);
            }
        }
        let items = list.equip.borrow().clone();
        for item in &items {
            if !item.is_equipped() && manager.find_by_id(item.get_id()).is_none() {
                self.add_cargo_item(item);
            }
        }
    }
    fn alloc_equip(
        &self,
        id: u16,
        equipment_archetype: &Rc<dyn ArchetypeEquipment>,
        temporary: bool,
    ) -> Option<Rc<dyn Equip>> {
        equipped_object_alloc_equip(self, id, equipment_archetype, temporary)
    }
    fn get_equipment_items(&self, list: &Rc<EquipmentItemVector>) {
        equipped_object_get_equipment_items(self, list)
    }
    fn disconnect_object(&self, object: Option<&Rc<dyn SpaceObject>>) {
        equipped_object_disconnect_object(self, object)
    }
    fn attitude_towards_symmetrical(
        &self,
        attitude: &mut f32,
        other: &Rc<dyn EquippedObject>,
        other_attitude: &mut f32,
    ) {
        if !crate::common::ReputationVibe::attitude_towards_symmetrical(
            self.equipped_object_base().vibe.get(),
            other.equipped_object_base().vibe.get(),
            attitude,
            other_attitude,
        ) {
            *attitude = 0.0;
            *other_attitude = 0.0;
        }
    }
    fn attitude_towards(&self, other: &Rc<dyn EquippedObject>) -> f32 {
        let mut attitude = 0.0f32;
        if !crate::common::ReputationVibe::attitude_towards(
            self.equipped_object_base().vibe.get(),
            other.equipped_object_base().vibe.get(),
            &mut attitude,
        ) {
            return 0.0;
        }
        attitude
    }
    fn get_launch_point(&self, position: &mut Vector, orientation: &mut Matrix3, dock: i32) {
        let docks = self
            .equipped_archetype()
            .archetype_equipped_object_base()
            .dock_info
            .borrow()
            .clone();
        if dock != -1 && (dock as u32) < (docks.len() as u32) {
            let instance = self.engine_object_base().instance.borrow().clone();
            let hardpoint = docks[dock as usize].hardpoint.borrow().get_string();
            crate::common::Hierarchy::hardpoint_position_orientation(
                instance.as_ref(),
                Some(&hardpoint),
                position,
                orientation,
            );
            let rotation =
                Matrix3::from_quaternion(liberty_engine::mathematics::Quaternion::from_axis_angle(
                    orientation.get_j(),
                    liberty_engine::mathematics::MathConstants::PI,
                ));
            *orientation = rotation * *orientation;
            return;
        }
        *position = self.get_position();
        *orientation = self.get_orientation();
        orientation.y_rotate_left(liberty_engine::mathematics::MathConstants::PI);
    }
    fn update_docking_animations(&self) {
        let animations = self.equipped_object_base().dock_animations.borrow().clone();
        for animation in &animations {
            let script = animation.script.borrow().clone();
            let Some(script) = script else {
                continue;
            };
            let time = script.current_time();
            let duration = script.duration();
            if animation.active.get() {
                if time < duration {
                    if time == 0.0 {
                        let notification: Rc<dyn Notification> =
                            crate::common::notifications::DockAnimationNotification::new(true);
                        self.notify(&notification);
                        script.start(ScriptStart::new(
                            AnimationOptions::default(),
                            AnimationTime::BEGIN,
                        ));
                        crate::common::AnimationDatabase::add_script(Some(&script));
                    } else if time <= animation.time.get() {
                        script.start(ScriptStart::new(
                            AnimationOptions::default(),
                            AnimationTime::CURRENT,
                        ));
                    }
                }
            } else if time > 0.0 {
                if time >= duration {
                    let notification: Rc<dyn Notification> =
                        crate::common::notifications::DockAnimationNotification::new(false);
                    self.notify(&notification);
                    script.start(ScriptStart::new(
                        AnimationOptions {
                            backwards: true,
                            ..Default::default()
                        },
                        AnimationTime::END,
                    ));
                    crate::common::AnimationDatabase::add_script(Some(&script));
                } else if time >= animation.time.get() {
                    script.start(ScriptStart::new(
                        AnimationOptions {
                            backwards: true,
                            ..Default::default()
                        },
                        AnimationTime::CURRENT,
                    ));
                }
            }
            animation.time.set(time);
        }
    }
    fn flush_animations(&self) {
        equipped_object_flush_animations(self)
    }
    fn initialize_docking_points(&self, target: BaseId) {
        self.equipped_object_base().dock_target.set(target);
        let docks = self
            .equipped_archetype()
            .archetype_equipped_object_base()
            .dock_info
            .borrow()
            .clone();
        for dock in &docks {
            let animation = EquippedObjectDockAnimation::new();
            let name = dock.animation.borrow().get_string();
            if !name.is_empty() {
                let instance = self.engine_object_base().instance.borrow().clone();
                let script_set = self.equipped_archetype().get_script_set();
                let script = script_set.and_then(|set| {
                    set.borrow()
                        .create_instance(instance.as_ref(), Some(&name), None)
                });
                *animation.script.borrow_mut() = script;
                if animation.script.borrow().is_none() {
                    liberty_platform::Log::error(&format!(
                        "failed to find animation ({}) in object ({})",
                        name,
                        self.get_archetype()
                            .archetype_root_base()
                            .nickname
                            .get()
                            .get_string()
                    ));
                }
            } else {
                *animation.script.borrow_mut() = None;
            }
            self.equipped_object_base()
                .dock_animations
                .borrow_mut()
                .push(animation);
        }
    }
    fn activate(&self, activate: bool, index: u32) -> ActivateResult {
        equipped_object_activate(self, activate, index)
    }
    fn get_activate_state(&self, states: &mut Vec<bool>) -> bool {
        equipped_object_get_activate_state(self, states)
    }
    fn get_sub_object_velocity(&self, sub_object_id: u16, velocity: &mut Vector) -> bool {
        equipped_object_get_sub_object_velocity(self, sub_object_id, velocity)
    }
    fn get_sub_object_center_of_mass(&self, sub_object_id: u16, center: &mut Vector) -> bool {
        equipped_object_get_sub_object_center_of_mass(self, sub_object_id, center)
    }
    fn get_total_max_hit_points(&self) -> f32 {
        equipped_object_get_total_max_hit_points(self)
    }
    fn get_sub_object_hit_points(&self, sub_object_id: u16, hit_points: &mut f32) -> bool {
        equipped_object_get_sub_object_hit_points(self, sub_object_id, hit_points)
    }
    fn set_sub_object_hit_points(&self, sub_object_id: u16, hit_points: f32) {
        equipped_object_set_sub_object_hit_points(self, sub_object_id, hit_points)
    }
    fn get_sub_object_max_hit_points(&self, sub_object_id: u16, hit_points: &mut f32) {
        equipped_object_get_sub_object_max_hit_points(self, sub_object_id, hit_points)
    }
    fn get_sub_object_relative_health(&self, sub_object_id: u16, health: &mut f32) -> bool {
        equipped_object_get_sub_object_relative_health(self, sub_object_id, health)
    }
    fn instance_to_sub_object_id(&self, instance: Option<&Rc<EngineInstance>>) -> u16 {
        equipped_object_instance_to_sub_object_id(self, instance)
    }
    fn sub_object_id_to_instance(&self, sub_object_id: u16) -> Option<Rc<EngineInstance>> {
        equipped_object_sub_object_id_to_instance(self, sub_object_id)
    }
    fn destroy_sub_objects(&self, damage: &Rc<DamageList>, explode: bool) {
        equipped_object_destroy_sub_objects(self, damage, explode)
    }
    fn destroy_equipment(&self, damage: &Rc<DamageList>, explode: bool) {
        let entries = damage.damage_entries.borrow().clone();
        for entry in &entries {
            if entry.fate == DamageEntrySubObjectFate::Alive {
                continue;
            }
            if SubObjectIds::is_equipment_id(entry.sub_object_id) {
                let Some(equip) = self
                    .equipped_object_base()
                    .equip_manager
                    .find_by_id(entry.sub_object_id)
                else {
                    continue;
                };
                if damage.cause.get() == crate::common::DamageCause::Decay {
                    let notification: Rc<dyn Notification> = if equip.get_type() == EquipType::Cargo
                    {
                        crate::common::notifications::CargoDecayedNotification::new()
                    } else {
                        crate::common::notifications::EquipDecayedNotification::new()
                    };
                    self.notify(&notification);
                }
                if let Some(attached) = equip.as_attached_equip() {
                    if entry.fate == DamageEntrySubObjectFate::Debris && !explode {
                        attached.set_fate(DamageEntrySubObjectFate::Disappear);
                    } else {
                        attached.set_fate(entry.fate);
                    }
                }
                equip.destroy();
            } else if SubObjectIds::is_collision_group_id(entry.sub_object_id) {
                let manager = self.equipped_object_base().equip_manager.clone();
                for equip in manager.equipment(EquipType::All, false) {
                    equip.notify_collision_group_destroyed(entry.sub_object_id);
                }
            }
        }
    }
    fn link_shields(&self) {
        equipped_object_link_shields(self)
    }
    fn get_explosion_damage_bounding_sphere(&self, radius: &mut f32, center: &mut Vector) {
        let base = self.equipped_object_base();
        if !base.explosion_sphere_valid.get() {
            base.explosion_sphere_valid.set(true);
            let mut explosion_radius = base.explosion_radius.get();
            let mut explosion_center = base.explosion_center.get();
            self.compute_explosion_damage_bounding_sphere(
                &mut explosion_radius,
                &mut explosion_center,
            );
            base.explosion_radius.set(explosion_radius);
            base.explosion_center.set(explosion_center);
        }
        *radius = base.explosion_radius.get();
        *center = self.get_transform() * base.explosion_center.get();
    }
    fn compute_explosion_damage_bounding_sphere(&self, radius: &mut f32, center: &mut Vector) {
        let root = self.engine_object_base().instance.borrow().clone();
        let mut root_radius = -1.0f32;
        let mut root_center = Vector::default();
        if let Some(root) = &root {
            let (sphere_radius, sphere_center) = root.get_bounding_sphere(false);
            root_radius = sphere_radius;
            root_center = sphere_center;
        }
        root_center = self.get_transform() * root_center;
        let mut min_x = root_center.x - root_radius;
        let mut max_x = root_center.x + root_radius;
        let mut min_y = root_center.y - root_radius;
        let mut max_y = root_center.y + root_radius;
        let mut min_z = root_center.z - root_radius;
        let mut max_z = root_center.z + root_radius;
        let mut spheres: Vec<GeometrySphere> = Vec::new();
        if let Some(root) = &root {
            for instance in root.descendants() {
                if self.instance_to_sub_object_id(Some(&instance)) != SubObjectIds::ROOT {
                    continue;
                }
                let (part_radius, part_center) = instance.get_bounding_sphere(false);
                let sphere = GeometrySphere::new_sphere_center_sphere_radius(
                    instance.transform() * part_center,
                    part_radius,
                );
                spheres.push(sphere);
                min_x = dotnet_min(min_x, sphere.center.x - sphere.radius);
                max_x = dotnet_max(max_x, sphere.center.x + sphere.radius);
                min_y = dotnet_min(min_y, sphere.center.y - sphere.radius);
                max_y = dotnet_max(max_y, sphere.center.y + sphere.radius);
                min_z = dotnet_min(min_z, sphere.center.z - sphere.radius);
                max_z = dotnet_max(max_z, sphere.center.z + sphere.radius);
            }
        }
        *center = Vector::new(max_x + min_x, max_y + min_y, max_z + min_z) * 0.5;
        *radius = dotnet_max(dotnet_max(max_x - min_x, max_y - min_y), max_z - min_z) * 0.5;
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
        *center = self.get_transform().inverse_rotate_translate(*center);
    }
    fn required_behavior_interface(&self) -> Rc<BehaviorManager> {
        self.equipped_object_base()
            .behavior_manager
            .borrow()
            .clone()
            .expect("The object has no behavior manager.")
    }
    fn get_behavior_interface(&self) -> Option<Rc<BehaviorManager>> {
        self.equipped_object_base()
            .behavior_manager
            .borrow()
            .clone()
    }
    fn create_behavior_interface(
        &self,
        object: &Rc<dyn SpaceObject>,
        state_graph: i32,
    ) -> Option<Rc<BehaviorManager>> {
        let base = self.equipped_object_base();
        if base.behavior_manager.borrow().is_none() {
            *base.behavior_manager.borrow_mut() = Some(BehaviorManager::new(object));
        }
        let manager = base
            .behavior_manager
            .borrow()
            .clone()
            .expect("The behavior manager exists.");
        manager.connect(self.simple_object_base().object_database.borrow().clone());
        manager.set_state_graph(state_graph, false);
        Some(manager)
    }
}

pub fn equipped_object_is_targetable<This: EquippedObject + ?Sized>(this: &This) -> bool {
    this.simple_object_base().targetable.get() && !this.is_cloaked()
}

pub fn equipped_object_destruct<This: EquippedObject + ?Sized>(this: &This) {
    crate::common::PhysicsSystem::set_collision_state(&this.game_object_rc(), false);
    let base = this.equipped_object_base();
    for equip in base.equip_manager.equipment(EquipType::All, false) {
        equip.disable_controller();
    }
    let behavior_manager = base.behavior_manager.borrow().clone();
    if let Some(behavior_manager) = behavior_manager {
        behavior_manager.delete();
    }
    *base.behavior_manager.borrow_mut() = None;
    base.equip_manager.clear();
    base.collision_group_manager.clear();
    base.collision_group_manager.delete();
    base.equip_manager.delete();
    crate::common::simple_object_destruct(this);
}

pub fn equipped_object_connect_i_notify<This: EquippedObject + ?Sized>(
    this: &This,
    notify: Option<Rc<dyn INotify>>,
) {
    *this.equipped_object_base().notifier.borrow_mut() = notify;
}

pub fn equipped_object_disconnect_default<This: EquippedObject + ?Sized>(this: &This) {
    *this.equipped_object_base().notifier.borrow_mut() = None;
}

pub fn equipped_object_notify<This: EquippedObject + ?Sized>(
    this: &This,
    notification: &Rc<dyn Notification>,
) {
    let notifier = this.equipped_object_base().notifier.borrow().clone();
    if let Some(notifier) = notifier {
        notifier.notify(notification);
    }
}

pub fn equipped_object_initialize_create_parameters<This: EquippedObject + ?Sized>(
    this: &This,
    parameters: &Rc<dyn EquippedObjectCreateParameters>,
) {
    let simple: Rc<dyn SimpleObjectCreateParameters> = parameters.clone();
    crate::common::simple_object_initialize(this, &simple);
    let parameters = parameters.equipped_object_create_parameters_base();
    let base = this.equipped_object_base();
    base.vibe.set(parameters.vibe.get());
    *base.comm_costume.borrow_mut() = parameters.costume.borrow().clone();
    base.voice_id.set(parameters.voice_id.get());
    let mut groups = parameters.collision_groups.borrow().clone();
    this.load_collision_groups(&mut groups);
    this.load_equip_and_cargo(&parameters.equipment, true);
    if base
        .equip_manager
        .find_first(EquipType::ShieldGenerator)
        .is_some()
    {
        this.link_shields();
    }
    base.max_power.set(0.0);
    for equip in base.equip_manager.equipment(EquipType::Power, false) {
        let plant = equip
            .downcast::<crate::common::PowerEquip>()
            .expect("Unable to cast the equipment to PowerEquip.");
        base.max_power
            .set(base.max_power.get() + plant.get_capacity());
    }
    base.power.set(base.max_power.get());
}

pub fn equipped_object_load_equip_and_cargo<This: EquippedObject + ?Sized>(
    this: &This,
    equipment: &Rc<EquipmentItemVector>,
    clear: bool,
) {
    if clear {
        this.clear_equip_and_cargo();
    }
    let items = equipment.equip.borrow().clone();
    for item in &items {
        this.add_item(item);
    }
}

pub fn equipped_object_clear_equip_and_cargo<This: EquippedObject + ?Sized>(this: &This) {
    this.equipped_object_base().equip_manager.clear();
}

pub fn equipped_object_add_item<This: EquippedObject + ?Sized>(
    this: &This,
    item: &Rc<EquipmentItem>,
) -> bool {
    if item.is_equipped() {
        return this.add_equipped_item(item);
    }
    this.add_cargo_item(item)
}

pub fn equipped_object_alloc_equip<This: EquippedObject + ?Sized>(
    this: &This,
    id: u16,
    equipment_archetype: &Rc<dyn ArchetypeEquipment>,
    temporary: bool,
) -> Option<Rc<dyn Equip>> {
    use crate::common::*;
    let owner = this.equipped_object_rc();
    match equipment_archetype.get_class_type() {
        ArchetypeClassType::Light => Some(LightEquip::new(
            &owner,
            id,
            &equipment_archetype_as::<ArchetypeLight>(equipment_archetype),
            temporary,
        )),
        ArchetypeClassType::AttachedFxEquip => Some(AttachedFxEquip::new(
            &owner,
            id,
            &equipment_archetype_as::<ArchetypeAttachedFxEquip>(equipment_archetype),
            temporary,
        )),
        ArchetypeClassType::InternalFxEquip => Some(InternalFxEquip::new(
            &owner,
            id,
            &equipment_archetype_as::<ArchetypeInternalFxEquip>(equipment_archetype),
            temporary,
        )),
        ArchetypeClassType::Gun => Some(GunEquip::new(
            &owner,
            id,
            &equipment_archetype_as::<ArchetypeGun>(equipment_archetype),
            temporary,
        )),
        ArchetypeClassType::MineDropper => Some(MineDropperEquip::new(
            &owner,
            id,
            &equipment_archetype_as::<ArchetypeMineDropper>(equipment_archetype),
            temporary,
        )),
        ArchetypeClassType::CounterMeasureDropper => Some(CounterMeasureDropperEquip::new(
            &owner,
            id,
            &equipment_archetype_as::<ArchetypeCounterMeasureDropper>(equipment_archetype),
            temporary,
        )),
        ArchetypeClassType::ShieldGenerator => Some(ShieldGeneratorEquip::new(
            &owner,
            id,
            &equipment_archetype_as::<ArchetypeShieldGenerator>(equipment_archetype),
            temporary,
        )),
        ArchetypeClassType::CargoPod => Some(CargoPodEquip::new(
            &owner,
            id,
            &equipment_archetype_as::<ArchetypeCargoPod>(equipment_archetype),
            temporary,
        )),
        ArchetypeClassType::Power => Some(PowerEquip::new(
            &owner,
            id,
            &equipment_archetype_as::<ArchetypePower>(equipment_archetype),
            temporary,
        )),
        ArchetypeClassType::Scanner => Some(ScannerEquip::new(
            &owner,
            id,
            &equipment_archetype_as::<ArchetypeScanner>(equipment_archetype),
            temporary,
        )),
        ArchetypeClassType::RepairDroid => Some(RepairDroidEquip::new(
            &owner,
            id,
            &equipment_archetype_as::<ArchetypeRepairDroid>(equipment_archetype),
            temporary,
        )),
        ArchetypeClassType::CloakingDevice => Some(CloakingDeviceEquip::new(
            &owner,
            id,
            &equipment_archetype_as::<ArchetypeCloakingDevice>(equipment_archetype),
            temporary,
        )),
        ArchetypeClassType::Armor => Some(ArmorEquip::new(
            &owner,
            id,
            &equipment_archetype_as::<ArchetypeArmor>(equipment_archetype),
            temporary,
        )),
        _ => {
            liberty_platform::Log::warning(&format!(
                "AllocEquip: Archetype[{}] not supported/equippable!",
                equipment_archetype
                    .archetype_root_base()
                    .nickname
                    .get()
                    .get_string()
            ));
            None
        }
    }
}

pub fn equipped_object_get_equipment_items<This: EquippedObject + ?Sized>(
    this: &This,
    list: &Rc<EquipmentItemVector>,
) {
    let item = EquipmentItem::new();
    for equip in this
        .equipped_object_base()
        .equip_manager
        .equipment(EquipType::All, false)
    {
        if equip.get_equipment_item(&item) {
            list.equip
                .borrow_mut()
                .push(EquipmentItem::duplicate(&item));
        }
    }
}

pub fn equipped_object_connect<This: EquippedObject + ?Sized>(
    this: &This,
    database: Option<Rc<dyn SpaceObjectDatabase>>,
) {
    crate::common::simple_object_connect(this, database);
    let behavior_manager = this
        .equipped_object_base()
        .behavior_manager
        .borrow()
        .clone();
    if let Some(behavior_manager) = behavior_manager {
        behavior_manager.connect(this.simple_object_base().object_database.borrow().clone());
    }
}

pub fn equipped_object_disconnect<This: EquippedObject + ?Sized>(
    this: &This,
    database: Option<&Rc<dyn SpaceObjectDatabase>>,
) {
    let current = this.simple_object_base().object_database.borrow().clone();
    match (&current, database) {
        (Some(current), Some(database)) if Rc::ptr_eq(current, database) => {}
        _ => return,
    }
    let behavior_manager = this
        .equipped_object_base()
        .behavior_manager
        .borrow()
        .clone();
    if let Some(behavior_manager) = behavior_manager {
        behavior_manager.connect(None);
    }
    crate::common::simple_object_disconnect(this, database);
    let scanner = this
        .equipped_object_base()
        .equip_manager
        .find_first(EquipType::Scanner)
        .map(|equip| {
            equip
                .downcast::<crate::common::ScannerEquip>()
                .expect("Unable to cast the equipment to ScannerEquip.")
        });
    if let Some(scanner) = scanner {
        scanner.scan_list.reset();
        scanner.scanned_cargo.borrow_mut().clear();
    }
}

pub fn equipped_object_enable_controllers<This: EquippedObject + ?Sized>(this: &This) {
    for equip in this
        .equipped_object_base()
        .equip_manager
        .equipment(EquipType::All, false)
    {
        equip.enable_controller();
    }
}

pub fn equipped_object_disable_controllers<This: EquippedObject + ?Sized>(this: &This) {
    for equip in this
        .equipped_object_base()
        .equip_manager
        .equipment(EquipType::All, false)
    {
        equip.disable_controller();
    }
}

pub fn equipped_object_disconnect_object<This: EquippedObject + ?Sized>(
    this: &This,
    object: Option<&Rc<dyn SpaceObject>>,
) {
    let base = this.equipped_object_base();
    let behavior_manager = base.behavior_manager.borrow().clone();
    if let Some(behavior_manager) = behavior_manager {
        let owner = behavior_manager.owner.get();
        let same = match (owner.as_ref(), object) {
            (None, None) => true,
            (Some(left), Some(right)) => Rc::ptr_eq(left, right),
            _ => false,
        };
        if same {
            behavior_manager.delete();
            *base.behavior_manager.borrow_mut() = None;
        }
    }
}

pub fn equipped_object_get_name<This: EquippedObject + ?Sized>(this: &This) -> StringId {
    let name = crate::common::FormattedText::new();
    let second_name = crate::common::FormattedText::new();
    let mut text: Option<String> = None;
    crate::common::ReputationVibe::get_name(
        this.equipped_object_base().vibe.get(),
        &name,
        &second_name,
        &mut text,
    );
    name.string_id.get()
}

pub fn equipped_object_update<This: EquippedObject + ?Sized>(
    this: &This,
    delta: f32,
    level: UpdateLevel,
) -> i32 {
    crate::common::game_object_update(this, delta, level);
    let base = this.equipped_object_base();
    let dead = base.recovers.get() && (this.get_relative_health() as f64) <= 0.0;
    for equip in base.equip_manager.equipment(!EquipType::Passive, false) {
        equip.update(delta, level);
    }
    let behavior_manager = base.behavior_manager.borrow().clone();
    if let Some(behavior_manager) = behavior_manager
        && !dead
        && level != UpdateLevel::Dumb
        && !base.control_exclusion.get().behavior
    {
        behavior_manager.update(delta);
    }
    this.update_docking_animations();
    0
}

pub fn equipped_object_flush_animations<This: EquippedObject + ?Sized>(this: &This) {
    let animations = this.equipped_object_base().dock_animations.borrow().clone();
    for animation in &animations {
        let script = animation.script.borrow().clone();
        if let Some(script) = script {
            crate::common::AnimationDatabase::remove_script(Some(&script));
            script.dispose();
        }
    }
    this.equipped_object_base()
        .dock_animations
        .borrow_mut()
        .clear();
}

pub fn equipped_object_activate<This: EquippedObject + ?Sized>(
    this: &This,
    activate: bool,
    index: u32,
) -> ActivateResult {
    let animations = this.equipped_object_base().dock_animations.borrow().clone();
    if index == u32::MAX || index >= animations.len() as u32 {
        return ActivateResult::NoDockingPoint;
    }
    let animation = &animations[index as usize];
    let changed = activate != animation.active.get();
    animation.active.set(activate);
    if changed {
        ActivateResult::Changed
    } else {
        ActivateResult::Unchanged
    }
}

pub fn equipped_object_get_activate_state<This: EquippedObject + ?Sized>(
    this: &This,
    states: &mut Vec<bool>,
) -> bool {
    let mut any = false;
    let animations = this.equipped_object_base().dock_animations.borrow().clone();
    for animation in &animations {
        states.push(animation.active.get());
        if animation.active.get() {
            any = true;
        }
    }
    any
}

pub fn equipped_object_get_sub_object_velocity<This: EquippedObject + ?Sized>(
    this: &This,
    sub_object_id: u16,
    velocity: &mut Vector,
) -> bool {
    *velocity = this.get_velocity();
    let mut own = Vector::default();
    if SubObjectIds::is_equipment_id(sub_object_id) {
        let external = this
            .equipped_object_base()
            .equip_manager
            .find_by_id(sub_object_id)
            .and_then(|equip| equip.as_external_equip());
        if let Some(external) = external
            && external.get_velocity(&mut own)
        {
            *velocity = own;
            return true;
        }
    } else if SubObjectIds::is_collision_group_id(sub_object_id) {
        let group = this
            .equipped_object_base()
            .collision_group_manager
            .find_by_id(sub_object_id);
        if let Some(group) = group
            && group.get_velocity(&mut own)
        {
            *velocity = own;
            return true;
        }
    }
    false
}

pub fn equipped_object_get_sub_object_center_of_mass<This: EquippedObject + ?Sized>(
    this: &This,
    sub_object_id: u16,
    center: &mut Vector,
) -> bool {
    let mut own = Vector::default();
    if SubObjectIds::is_equipment_id(sub_object_id) {
        let external = this
            .equipped_object_base()
            .equip_manager
            .find_by_id(sub_object_id)
            .and_then(|equip| equip.as_external_equip());
        if let Some(external) = external
            && external.get_center_of_mass(&mut own)
        {
            *center = own;
            return true;
        }
    } else if SubObjectIds::is_collision_group_id(sub_object_id) {
        let group = this
            .equipped_object_base()
            .collision_group_manager
            .find_by_id(sub_object_id);
        if let Some(group) = group
            && group.get_center_of_mass(&mut own)
        {
            *center = own;
            return true;
        }
    }
    false
}

pub fn equipped_object_get_total_max_hit_points<This: EquippedObject + ?Sized>(this: &This) -> f32 {
    let mut total = this.get_max_hit_points();
    for equip in this
        .equipped_object_base()
        .equip_manager
        .equipment(EquippedObjectBase::HEALTH_EQUIP_TYPES, false)
    {
        total += equip.get_max_hit_points();
    }
    let traverser = crate::common::CollisionGroupTraverser::new();
    while let Some(group) = this
        .equipped_object_base()
        .collision_group_manager
        .traverse(&traverser)
    {
        if !group.is_dead() {
            total += group.get_max_hit_points();
        }
    }
    total
}

pub fn equipped_object_get_sub_object_hit_points<This: EquippedObject + ?Sized>(
    this: &This,
    sub_object_id: u16,
    hit_points: &mut f32,
) -> bool {
    *hit_points = 0.0;
    if SubObjectIds::is_equipment_id(sub_object_id) {
        if let Some(equip) = this
            .equipped_object_base()
            .equip_manager
            .find_by_id(sub_object_id)
        {
            *hit_points = equip.get_hit_points();
            return true;
        }
    } else if SubObjectIds::is_collision_group_id(sub_object_id)
        && let Some(group) = this
            .equipped_object_base()
            .collision_group_manager
            .find_by_id(sub_object_id)
    {
        *hit_points = group.get_hit_points();
        return true;
    }
    false
}

pub fn equipped_object_set_sub_object_hit_points<This: EquippedObject + ?Sized>(
    this: &This,
    sub_object_id: u16,
    hit_points: f32,
) {
    if SubObjectIds::is_equipment_id(sub_object_id) {
        if let Some(equip) = this
            .equipped_object_base()
            .equip_manager
            .find_by_id(sub_object_id)
        {
            equip.set_hit_points(hit_points);
        }
    } else if SubObjectIds::is_collision_group_id(sub_object_id)
        && let Some(group) = this
            .equipped_object_base()
            .collision_group_manager
            .find_by_id(sub_object_id)
    {
        group.set_hit_points(hit_points);
    }
}

pub fn equipped_object_get_sub_object_max_hit_points<This: EquippedObject + ?Sized>(
    this: &This,
    sub_object_id: u16,
    hit_points: &mut f32,
) {
    *hit_points = 0.0;
    if SubObjectIds::is_equipment_id(sub_object_id) {
        if let Some(equip) = this
            .equipped_object_base()
            .equip_manager
            .find_by_id(sub_object_id)
        {
            *hit_points = equip.get_max_hit_points();
        }
    } else if SubObjectIds::is_collision_group_id(sub_object_id)
        && let Some(group) = this
            .equipped_object_base()
            .collision_group_manager
            .find_by_id(sub_object_id)
    {
        *hit_points = group.get_max_hit_points();
    }
}

pub fn equipped_object_get_sub_object_relative_health<This: EquippedObject + ?Sized>(
    this: &This,
    sub_object_id: u16,
    health: &mut f32,
) -> bool {
    *health = 0.0;
    if SubObjectIds::is_equipment_id(sub_object_id) {
        if let Some(equip) = this
            .equipped_object_base()
            .equip_manager
            .find_by_id(sub_object_id)
        {
            *health = equip.get_relative_health();
            return true;
        }
    } else if SubObjectIds::is_collision_group_id(sub_object_id) {
        if let Some(group) = this
            .equipped_object_base()
            .collision_group_manager
            .find_by_id(sub_object_id)
        {
            *health = group.get_relative_health();
            return true;
        }
    } else if sub_object_id == SubObjectIds::ROOT {
        *health = this.get_relative_health();
        return true;
    }
    false
}

pub fn equipped_object_instance_to_sub_object_id<This: EquippedObject + ?Sized>(
    this: &This,
    instance: Option<&Rc<EngineInstance>>,
) -> u16 {
    let own = this.engine_object_base().instance.borrow().clone();
    let same = match (instance, own.as_ref()) {
        (None, None) => true,
        (Some(left), Some(right)) => Rc::ptr_eq(left, right),
        _ => false,
    };
    if same {
        return SubObjectIds::ROOT;
    }
    let mut id = this
        .equipped_object_base()
        .equip_manager
        .instance_to_sub_object_id(instance);
    if id == SubObjectIds::NONE {
        id = this
            .equipped_object_base()
            .collision_group_manager
            .instance_to_sub_object_id(instance);
        if id == SubObjectIds::NONE {
            id = SubObjectIds::ROOT;
        }
    }
    id
}

pub fn equipped_object_sub_object_id_to_instance<This: EquippedObject + ?Sized>(
    this: &This,
    sub_object_id: u16,
) -> Option<Rc<EngineInstance>> {
    if SubObjectIds::is_equipment_id(sub_object_id) {
        let equip = this
            .equipped_object_base()
            .equip_manager
            .find_by_id(sub_object_id)?;
        let Some(attached) = equip.as_attached_equip() else {
            liberty_platform::Log::warning("Tried to get inst for non-attached equipment.");
            return None;
        };
        return attached.get_root_instance();
    }
    if SubObjectIds::is_collision_group_id(sub_object_id) {
        let group = this
            .equipped_object_base()
            .collision_group_manager
            .find_by_id(sub_object_id);
        return group.and_then(|group| group.get_root_instance());
    }
    if sub_object_id == SubObjectIds::ROOT {
        return this.engine_object_base().instance.borrow().clone();
    }
    None
}

pub fn equipped_object_destroy_sub_objects<This: EquippedObject + ?Sized>(
    this: &This,
    damage: &Rc<DamageList>,
    explode: bool,
) {
    this.destroy_equipment(damage, explode);
    this.equipped_object_base()
        .collision_group_manager
        .destroy_groups(damage);
}

pub fn equipped_object_link_shields<This: EquippedObject + ?Sized>(this: &This) {
    let links = this
        .equipped_archetype()
        .archetype_equipped_object_base()
        .shield_links
        .borrow()
        .clone();
    for link in &links {
        let mut shield: Option<Rc<crate::common::ShieldEquip>> = None;
        let hardpoints = link.linked_hardpoints.borrow().clone();
        for hardpoint in &hardpoints {
            let found = this
                .equipped_object_base()
                .equip_manager
                .find_by_hardpoint(hardpoint)
                .map(|external| {
                    let equip: Rc<dyn Equip> = external;
                    equip
                });
            let generator = crate::common::ShieldGeneratorEquip::cast_equip_2(found.as_ref());
            let Some(generator) = generator else {
                continue;
            };
            if generator.is_linked() {
                continue;
            }
            if shield.is_none() {
                let shield_archetype =
                    crate::common::Archetype::get_equipment_by_name(link.shield_archetype.get())
                        .map(|archetype| {
                            crate::common::equipment_archetype_as::<crate::common::ArchetypeShield>(
                                &archetype,
                            )
                        });
                let Some(shield_archetype) = shield_archetype else {
                    liberty_platform::Log::error(&format!(
                        "Failed to create shield({}) on hardpoint({}). (Ignorable)",
                        link.shield_archetype.get().get_string(),
                        link.hardpoint.borrow().get_string()
                    ));
                    return;
                };
                let created = crate::common::ShieldEquip::new(
                    &this.equipped_object_rc(),
                    link.shield_id.get(),
                    &shield_archetype,
                    false,
                );
                created.connect(&link.hardpoint.borrow().get_string());
                let equip: Rc<dyn Equip> = created.clone();
                this.equipped_object_base()
                    .equip_manager
                    .add_new_equipment(&equip);
                shield = Some(created);
            }
            generator.link_shield(shield.clone().expect("The shield exists."));
        }
    }
}

pub struct EquippedObjectCreateParametersBase {
    pub base: SimpleObjectCreateParametersBase,
    pub base_2: Cell<BaseId>,
    pub vibe: Cell<i32>,
    pub costume: RefCell<Costume>,
    pub voice_id: Cell<u32>,
    pub equipment: Rc<EquipmentItemVector>,
    pub collision_groups: RefCell<Vec<CollisionGroupState>>,
}

impl EquippedObjectCreateParametersBase {
    pub fn new() -> Self {
        Self {
            base: SimpleObjectCreateParametersBase::new(),
            base_2: Cell::new(BaseId::default()),
            vibe: Cell::new(-1),
            costume: RefCell::new(Costume::default()),
            voice_id: Cell::new(0),
            equipment: EquipmentItemVector::new(),
            collision_groups: RefCell::new(Vec::new()),
        }
    }
}

impl Default for EquippedObjectCreateParametersBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait EquippedObjectCreateParameters: SimpleObjectCreateParameters {
    fn equipped_object_create_parameters_base(&self) -> &EquippedObjectCreateParametersBase;
    fn equipped_object_create_parameters_rc(&self) -> Rc<dyn EquippedObjectCreateParameters>;
}

#[derive(Default)]
pub struct EquippedObjectDockAnimation {
    pub this: Weak<Self>,
    pub active: Cell<bool>,
    pub script: RefCell<Option<Rc<ScriptInstance>>>,
    pub time: Cell<f32>,
}

impl EquippedObjectDockAnimation {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            active: Cell::new(Default::default()),
            script: RefCell::new(Default::default()),
            time: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

fn dotnet_min(left: f32, right: f32) -> f32 {
    if left < right || left.is_nan() {
        return left;
    }
    if left == right {
        return if left.is_sign_negative() { left } else { right };
    }
    right
}

fn dotnet_max(left: f32, right: f32) -> f32 {
    if left > right || left.is_nan() {
        return left;
    }
    if left == right {
        return if left.is_sign_negative() { right } else { left };
    }
    right
}
