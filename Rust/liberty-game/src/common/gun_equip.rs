use crate::GameRandom;
use crate::common::AnimationDatabase;
use crate::common::AnimationDatabaseManualChannel;
use crate::common::AnimationDatabaseManualChannelBase;
use crate::common::ArchetypeEquipment;
use crate::common::ArchetypeGun;
use crate::common::ArchetypeLauncher;
use crate::common::ArchetypeMunition;
use crate::common::ArchetypeMunitionSeekerType;
use crate::common::AttachedEquip;
use crate::common::AttachedEquipBase;
use crate::common::BaseWatcher;
use crate::common::Equip;
use crate::common::EquipBase;
use crate::common::EquipStatus;
use crate::common::EquipType;
use crate::common::EquipmentItem;
use crate::common::EquippedObject;
use crate::common::ExternalEquip;
use crate::common::ExternalEquipBase;
use crate::common::FireResult;
use crate::common::GameConstants;
use crate::common::GameObject;
use crate::common::GameObjectSlotTrait;
use crate::common::Hierarchy;
use crate::common::LauncherEquip;
use crate::common::LauncherEquipBase;
use crate::common::OrientationMatrices;
use crate::common::ProjectileLaunchInfo;
use crate::common::RandomPoints;
use crate::common::Ship;
use crate::common::SimpleObject;
use crate::common::SubObjectIds;
use crate::common::UpdateLevel;
use crate::common::Watcher;
use crate::common::equip_activate;
use crate::common::equipment_archetype_as;
use crate::common::launcher_equip_can_fire;
use crate::common::launcher_equip_compute_launch_info_one_barrel;
use crate::common::launcher_equip_connect;
use crate::common::launcher_equip_consume_fire_resources;
use crate::common::launcher_equip_destruct;
use crate::common::launcher_equip_disconnect;
use crate::common::launcher_equip_fire;
use crate::common::launcher_equip_update;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::JointType;
use liberty_platform::Log;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct GunEquip {
    pub this: Weak<Self>,
    pub base: LauncherEquipBase,
    pub yaw_joint: Rc<GunEquipJointChannel>,
    pub pitch_joint: Rc<GunEquipJointChannel>,
    pub turret_frame: Cell<Matrix3>,
    pub target: Rc<Watcher<Rc<dyn SimpleObject>>>,
    pub target_sub_object_id: Cell<u16>,
    pub target_point: Cell<Vector>,
    pub target_point_age: Cell<f32>,
    pub time_on_target: Cell<f32>,
}

impl GunEquip {
    pub const TARGET_POINT_VALID_TIME: f32 = 2.0;
    pub const AIM_TOLERANCE: f32 = 0.05235988;
    pub fn new(
        owner: &Rc<dyn EquippedObject>,
        id: u16,
        archetype: &Rc<ArchetypeGun>,
        temporary: bool,
    ) -> Rc<Self> {
        let launcher: Rc<dyn ArchetypeLauncher> = archetype.clone();
        let base = LauncherEquipBase::new(EquipType::Gun, owner, id, &launcher, temporary);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            yaw_joint: GunEquipJointChannel::new(),
            pitch_joint: GunEquipJointChannel::new(),
            turret_frame: Cell::new(Matrix3::identity()),
            target: Watcher::new(None),
            target_sub_object_id: Cell::new(SubObjectIds::NONE),
            target_point: Cell::new(Vector::default()),
            target_point_age: Cell::new(f32::MAX),
            time_on_target: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn current_target(&self) -> Option<Rc<dyn SimpleObject>> {
        self.target.get()
    }
    pub fn is_guided(&self) -> bool {
        self.munition_archetype().is_guided()
    }
    pub fn gun_archetype(&self) -> Rc<ArchetypeGun> {
        equipment_archetype_as::<ArchetypeGun>(&self.equip_base().archetype)
    }
    pub fn munition_archetype(&self) -> Rc<ArchetypeMunition> {
        let projectile: Rc<dyn ArchetypeEquipment> = self.required_projectile();
        equipment_archetype_as::<ArchetypeMunition>(&projectile)
    }
    pub fn cast_equip_3(equip: Option<&Rc<dyn Equip>>) -> Option<Rc<GunEquip>> {
        if let Some(equip) = equip.filter(|equip| equip.get_type() == EquipType::Gun) {
            return Some(
                equip
                    .downcast::<GunEquip>()
                    .expect("The equipment is not a gun."),
            );
        }
        None
    }
    pub fn is_joint_in_motion(&self) -> bool {
        !self.yaw_joint.settled.get() || !self.pitch_joint.settled.get()
    }
    pub fn get_turret_origin(&self) -> Vector {
        let pitch = self.pitch_joint.joint.borrow().clone();
        if let Some(pitch) = pitch {
            let orientation = pitch.orientation();
            let position = pitch.position();
            let pitch_joint_info = Hierarchy::require_joint(Some(&pitch));
            return position - orientation * pitch_joint_info.child_point;
        }
        let yaw = self.yaw_joint.joint.borrow().clone();
        if let Some(yaw) = yaw {
            return yaw.position();
        }
        self.get_root_instance()
            .map_or(Vector::default(), |root| root.position())
    }
    pub fn is_movable(&self) -> bool {
        self.pitch_joint.joint.borrow().is_some() || self.yaw_joint.joint.borrow().is_some()
    }
    pub fn compute_turret_frame(&self) {
        let root = self.get_root_instance();
        let parent = self
            .get_parent_connector(false)
            .map_or(Matrix3::identity(), |connector| connector.orientation());

        let root_joint_info = Hierarchy::require_joint(root.as_ref());
        let yaw_axis = if self.yaw_joint.joint.borrow().is_some() {
            parent * root_joint_info.axis
        } else {
            parent * (root_joint_info.relative_orientation * Vector::new(0.0, 1.0, 0.0))
        };
        let pitch_axis;
        let pitch = self.pitch_joint.joint.borrow().clone();
        if let Some(pitch) = pitch {
            let orientation = pitch
                .parent()
                .map_or(Matrix3::identity(), |parent| parent.orientation());
            let pitch_joint_info = Hierarchy::require_joint(Some(&pitch));
            pitch_axis = orientation * pitch_joint_info.axis;
        } else {
            pitch_axis = root
                .as_ref()
                .map_or(Matrix3::identity(), |root| root.orientation())
                * Vector::new(1.0, 0.0, 0.0);
        }
        let cross_axis = Vector::cross(pitch_axis, yaw_axis);
        let frame = Matrix3::new(
            [pitch_axis.x, yaw_axis.x, cross_axis.x],
            [pitch_axis.y, yaw_axis.y, cross_axis.y],
            [pitch_axis.z, yaw_axis.z, cross_axis.z],
        );
        self.turret_frame.set(parent.transpose() * frame);
    }
    pub fn decompose_joint_motion(&self, direction: Vector, yaw: &mut f32, pitch: &mut f32) {
        let parent = self
            .get_parent_connector(false)
            .map_or(Matrix3::identity(), |connector| connector.orientation());
        let frame = parent * self.turret_frame.get();
        let local = frame.transpose() * direction;
        *yaw = local.x.atan2(-local.z);
        *pitch = (local.y / (local.x * local.x + local.z * local.z).sqrt()).atan();
    }
    pub fn locate_joints(&self) {
        let root = self
            .get_root_instance()
            .expect("The engine instance has no joint.");
        if Hierarchy::require_joint(Some(&root)).r#type == JointType::Revolute {
            self.yaw_joint.initialize(self.rc(), root.clone());
        }
        for child in root.children() {
            if let Some(child_joint_info) = child.joint_info()
                && child_joint_info.r#type == JointType::Revolute
            {
                self.pitch_joint.initialize(self.rc(), child.clone());
            }
        }
        self.compute_turret_frame();
    }
    pub fn lose_joints(&self) {
        self.yaw_joint.lose();
        self.pitch_joint.lose();
    }
    pub fn set_target(
        &self,
        new_target: Option<&Rc<dyn SimpleObject>>,
        sub_object_id: u16,
    ) -> bool {
        let current = self.current_target();
        let same = match (new_target, current.as_ref()) {
            (Some(left), Some(right)) => Rc::ptr_eq(left, right),
            (None, None) => true,
            _ => false,
        };
        let changed = !same || sub_object_id != self.target_sub_object_id.get();
        if changed {
            self.time_on_target.set(0.0);
            self.target.copy_from(new_target);
            self.target_sub_object_id.set(sub_object_id);
            if self.is_movable()
                && self.current_target().is_some()
                && self.target_point_age.get() > Self::TARGET_POINT_VALID_TIME
            {
                let mut lead = Vector::default();
                self.compute_target_lead_position(&mut lead);
                let mut yaw = 0.0;
                let mut pitch = 0.0;
                self.decompose_joint_motion(lead - self.get_turret_origin(), &mut yaw, &mut pitch);
                self.yaw_joint.set_target_angle(-yaw);
                self.pitch_joint.set_target_angle(pitch);
            }
        }
        changed
    }
    pub fn get_target(
        &self,
        current_target: &mut Option<Rc<dyn SimpleObject>>,
        sub_object_id: &mut u16,
    ) {
        *current_target = self.current_target();
        *sub_object_id = self.target_sub_object_id.get();
    }
    pub fn set_target_point(&self, point: Vector) {
        self.target_point.set(point - self.get_turret_origin());
        self.target_point_age.set(0.0);
    }
    pub fn can_see_target_point(&self, point: Vector, angle: f32) -> bool {
        let mut direction = point - self.get_barrel_world_position(0);
        direction.normalize();
        Vector::dot(self.get_barrel_world_direction(0), direction) > angle.cos()
    }
    pub fn can_see_target_object(&self, angle: f32) -> bool {
        if self.current_target().is_none() {
            return false;
        }
        if self.is_movable() && self.target_point_age.get() > Self::TARGET_POINT_VALID_TIME {
            return self.yaw_joint.is_aligned(angle) && self.pitch_joint.is_aligned(angle);
        }
        let mut lead = Vector::default();
        if self.compute_target_lead_position(&mut lead) {
            return self.can_see_target_point(lead, angle);
        }
        false
    }
    pub fn can_point_at(&self, point: Vector, tolerance: f32) -> bool {
        if self.is_destroyed() {
            return false;
        }
        let mut yaw = 0.0;
        let mut pitch = 0.0;
        self.decompose_joint_motion(point - self.get_turret_origin(), &mut yaw, &mut pitch);
        let mut low = -tolerance;
        let mut high = tolerance;
        self.yaw_joint.add_limits(&mut low, &mut high);
        Self::wrap_limits(&mut low, &mut high);
        if !(low <= -yaw && -yaw <= high) {
            return false;
        }
        low = -tolerance;
        high = tolerance;
        self.pitch_joint.add_limits(&mut low, &mut high);
        Self::wrap_limits(&mut low, &mut high);
        low <= pitch && pitch <= high
    }
    pub fn compute_target_lead_position(&self, lead: &mut Vector) -> bool {
        let simple = self.current_target();
        let Some(simple) = simple.filter(|_| !self.is_destroyed()) else {
            return false;
        };
        let mut position = Vector::default();
        let mut velocity = Vector::default();
        let simple_object: Rc<dyn GameObject> = simple.clone();
        let equipped_target = simple_object.as_equipped_object();
        let target_sub_object_id = self.target_sub_object_id.get();
        match equipped_target.filter(|_| target_sub_object_id != SubObjectIds::NONE) {
            Some(equipped_target) => {
                if !equipped_target
                    .get_sub_object_center_of_mass(target_sub_object_id, &mut position)
                {
                    position = simple.get_center_of_mass();
                }
                if !equipped_target.get_sub_object_velocity(target_sub_object_id, &mut velocity) {
                    velocity = simple.get_velocity();
                }
            }
            None => {
                position = simple.get_center_of_mass();
                velocity = simple.get_velocity();
            }
        }
        let mut shooter: Option<Rc<dyn GameObject>> = None;
        let first_barrel = self.launcher_equip_base().barrels.borrow().first().cloned();
        if let Some(first_barrel) = first_barrel {
            shooter = first_barrel.hardpoint.owner();
        }
        let shooter = match shooter {
            Some(shooter) => shooter,
            None => self.get_owner(),
        };
        let relative_position = position - shooter.get_position();
        let relative_velocity = velocity - shooter.get_velocity();
        let mut speed = self.gun_archetype().base.muzzle_velocity.get();
        if self.munition_archetype().seeker.get() == ArchetypeMunitionSeekerType::Lock {
            speed = 1000000000.0;
        }
        let mut time = 0.0;
        if Self::compute_time_to_target(relative_position, relative_velocity, speed, &mut time) {
            *lead = position + relative_velocity * time;
        } else {
            *lead = position;
        }
        true
    }
    pub fn get_munition_range(&self) -> f32 {
        if self.is_destroyed() {
            return 0.0;
        }
        let munition = self.munition_archetype();
        if munition.seeker.get() == ArchetypeMunitionSeekerType::Lock
            && munition.seeker_range.get() > 0.0
            && munition.seeker_fov_cosine.get() < 1.0
        {
            return munition.seeker_range.get();
        }
        self.gun_archetype().get_munition_range()
    }
    pub fn get_seconds_till_lock(&self) -> f32 {
        if self.munition_archetype().seeker.get() != ArchetypeMunitionSeekerType::Lock {
            return 0.0;
        }
        let seconds = self.munition_archetype().time_to_lock.get() - self.time_on_target.get();
        if seconds < 0.0 { 0.0 } else { seconds }
    }
    pub fn compute_time_to_target(
        position: Vector,
        velocity: Vector,
        speed: f32,
        time: &mut f32,
    ) -> bool {
        let linear_term = Vector::dot(position, velocity);
        let quadratic_term = velocity.magnitude_squared() - speed * speed;
        let discriminant =
            linear_term * linear_term - position.magnitude_squared() * quadratic_term;
        if discriminant < 0.0 {
            return false;
        }
        let root = discriminant.sqrt();
        let inverse = 1.0 / quadratic_term;
        let time_adding_root = (root - linear_term) * inverse;
        let time_subtracting_root = (-linear_term - root) * inverse;
        if time_adding_root > 0.0 && time_subtracting_root > 0.0 {
            *time = if time_adding_root < time_subtracting_root {
                time_adding_root
            } else {
                time_subtracting_root
            };
        } else if time_adding_root > 0.0 {
            *time = time_adding_root;
        } else if time_subtracting_root > 0.0 {
            *time = time_subtracting_root;
        } else {
            return false;
        }
        true
    }
    pub fn wrap_limits(low: &mut f32, high: &mut f32) {
        while *low > 0.0 {
            *low -= MathConstants::TWO_PI;
        }
        while *high < 0.0 {
            *high += MathConstants::TWO_PI;
        }
    }
}

impl Equip for GunEquip {
    fn equip_base(&self) -> &EquipBase {
        &self.base.base.base.base
    }
    fn equip_rc(&self) -> Rc<dyn Equip> {
        self.rc()
    }
    fn is_destroyed(&self) -> bool {
        crate::common::external_equip_is_destroyed(self)
    }
    fn destruct(&self) {
        self.destroy();
        BaseWatcher::delete(&*self.target);
        launcher_equip_destruct(self);
    }
    fn is_disabled(&self) -> bool {
        crate::common::launcher_equip_is_disabled(self)
    }
    fn update(&self, delta: f32, level: UpdateLevel) -> bool {
        if !launcher_equip_update(self, delta, level) {
            return false;
        }
        if self.is_movable() {
            let mut yaw = 0.0;
            let mut pitch = 0.0;
            self.target_point_age
                .set(self.target_point_age.get() + delta);
            if self.target_point_age.get() < Self::TARGET_POINT_VALID_TIME {
                self.decompose_joint_motion(self.target_point.get(), &mut yaw, &mut pitch);
            } else if self.current_target().is_some() {
                let mut lead = Vector::default();
                self.compute_target_lead_position(&mut lead);
                self.decompose_joint_motion(lead - self.get_turret_origin(), &mut yaw, &mut pitch);
            } else {
                yaw = 0.0;
                pitch = 0.0;
            }
            self.yaw_joint.set_target_angle(-yaw);
            self.pitch_joint.set_target_angle(pitch);
        }
        if self.current_target().is_some() && self.munition_archetype().time_to_lock.get() > 0.0 {
            if self.can_see_target_object(Self::AIM_TOLERANCE) {
                self.time_on_target.set(self.time_on_target.get() + delta);
            } else {
                self.time_on_target.set(0.0);
            }
        }
        true
    }
    fn get_equipment_item(&self, item: &Rc<EquipmentItem>) -> bool {
        crate::common::external_equip_get_equipment_item(self, item)
    }
    fn get_status(&self, status: &mut EquipStatus) {
        crate::common::launcher_equip_get_status(self, status)
    }
    fn activate(&self, activate: bool) -> bool {
        let was_active = self.is_active();
        let result = equip_activate(self, activate);
        if was_active != result {
            let owner: Rc<dyn GameObject> = self.get_owner();
            if let Some(ship) = owner.downcast::<Ship>() {
                ship.set_gun_stats_dirty();
            }
        }
        result
    }
    fn destroy(&self) {
        crate::common::external_equip_destroy(self)
    }
    fn get_hit_points(&self) -> f32 {
        crate::common::attached_equip_get_hit_points(self)
    }
    fn set_hit_points(&self, hit_points: f32) {
        crate::common::attached_equip_set_hit_points(self, hit_points)
    }
    fn get_connection_position_orientation(
        &self,
        position: &mut Vector,
        orientation: &mut Matrix3,
    ) {
        crate::common::external_equip_get_connection_position_orientation(
            self,
            position,
            orientation,
        )
    }
}

impl ExternalEquip for GunEquip {
    fn external_equip_base(&self) -> &ExternalEquipBase {
        &self.base.base.base
    }
    fn external_equip_rc(&self) -> Rc<dyn ExternalEquip> {
        self.rc()
    }
    fn is_connected(&self) -> bool {
        crate::common::attached_equip_is_connected(self)
    }
    fn connect(&self, hardpoint: &str) -> bool {
        if launcher_equip_connect(self, hardpoint) {
            self.locate_joints();
            return true;
        }
        false
    }
    fn disconnect(&self) {
        self.lose_joints();
        launcher_equip_disconnect(self);
    }
    fn get_velocity(&self, velocity: &mut Vector) -> bool {
        crate::common::attached_equip_get_velocity(self, velocity)
    }
    fn get_center_of_mass(&self, center: &mut Vector) -> bool {
        crate::common::attached_equip_get_center_of_mass(self, center)
    }
}

impl AttachedEquip for GunEquip {
    fn attached_equip_base(&self) -> &AttachedEquipBase {
        &self.base.base
    }
    fn attached_equip_rc(&self) -> Rc<dyn AttachedEquip> {
        self.rc()
    }
}

impl LauncherEquip for GunEquip {
    fn launcher_equip_base(&self) -> &LauncherEquipBase {
        &self.base
    }
    fn launcher_equip_rc(&self) -> Rc<dyn LauncherEquip> {
        self.rc()
    }
    fn fire(&self, target: Vector) -> FireResult {
        launcher_equip_fire(self, target)
    }
    fn consume_fire_resources(&self) {
        launcher_equip_consume_fire_resources(self);
        self.time_on_target.set(0.0);
    }
    fn compute_launch_info_one_barrel(
        &self,
        launch: &Rc<ProjectileLaunchInfo>,
        barrel: i32,
        target: Vector,
    ) {
        let aim = target;
        if !self.is_guided() {
            let owner_velocity = self.get_owner().get_velocity();
            let mut velocity = Vector::default();
            let mut position = launch.position.get();
            self.compute_projectile_position_and_velocity_one_barrel(
                &mut position,
                &mut velocity,
                barrel,
                aim,
            );
            launch.position.set(position);
            launch.velocity.set(owner_velocity + velocity);
            launch
                .orientation
                .set(OrientationMatrices::look(launch.velocity.get()));
        } else {
            launcher_equip_compute_launch_info_one_barrel(self, launch, barrel, aim);
        }
        if self.gun_archetype().dispersion_angle.get() > 0.0 {
            let mut axis =
                Vector::cross(RandomPoints::vector_of_length(1.0), launch.velocity.get());
            let dispersion = self.gun_archetype().dispersion_angle.get();
            let speed = launch.velocity.get().magnitude();
            let length = (GameRandom::next_single() * dispersion).tan() * speed;
            axis.resize(length);
            let mut velocity = launch.velocity.get();
            velocity += axis;
            velocity.resize(speed);
            launch.velocity.set(velocity);
            launch
                .orientation
                .set(OrientationMatrices::look(launch.velocity.get()));
        }
        if self.munition_archetype().seeker.get() == ArchetypeMunitionSeekerType::Lock
            && self.get_seconds_till_lock() <= 0.0
            && let Some(target) = self.current_target()
        {
            *launch.target.borrow_mut() = Some(target);
            launch
                .target_sub_object_id
                .set(self.target_sub_object_id.get());
        }
    }
    fn can_fire(&self, target: Vector) -> FireResult {
        let result = launcher_equip_can_fire(self, target);
        if result != FireResult::Success {
            return result;
        }
        if !self.can_see_target_point(
            target,
            GameConstants::muzzle_cone_angle() * MathConstants::DEGREES_TO_RADIANS,
        ) {
            return FireResult::GunAngle;
        }
        let owner: Rc<dyn GameObject> = self.get_owner();
        if let Some(ship) = owner.downcast::<Ship>()
            && ship.is_cruise_active()
        {
            return FireResult::CruiseActive;
        }
        FireResult::Success
    }
}

#[derive(Default)]
pub struct GunEquipJointChannel {
    pub this: Weak<Self>,
    pub base: AnimationDatabaseManualChannelBase,
    pub gun: RefCell<Option<Rc<GunEquip>>>,
    pub joint: RefCell<Option<Rc<EngineInstance>>>,
    pub limited: Cell<bool>,
    pub target: Cell<f32>,
    pub current: Cell<f32>,
    pub settled: Cell<bool>,
}

impl GunEquipJointChannel {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: AnimationDatabaseManualChannelBase::new(),
            gun: RefCell::new(None),
            joint: RefCell::new(None),
            limited: Cell::new(true),
            target: Cell::new(0.0),
            current: Cell::new(0.0),
            settled: Cell::new(true),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn lose(&self) {
        if self.joint.borrow().is_some() {
            let channel: Rc<dyn AnimationDatabaseManualChannel> = self.rc();
            AnimationDatabase::remove(Some(&channel));
        }
        *self.gun.borrow_mut() = None;
        *self.joint.borrow_mut() = None;
        self.limited.set(true);
        self.target.set(0.0);
        self.current.set(0.0);
        self.settled.set(true);
    }
    pub fn is_aligned(&self, tolerance: f32) -> bool {
        if self.joint.borrow().is_some() {
            let mut difference = (self.current.get() - self.target.get()).abs();
            if !self.limited.get() && difference > MathConstants::PI {
                difference = 2.0 * MathConstants::PI - difference;
            }
            return difference < tolerance;
        }
        true
    }
    pub fn set_target_angle(&self, angle: f32) {
        if self.joint.borrow().is_some()
            && (angle - self.current.get()).abs() > GunEquip::AIM_TOLERANCE * 0.1
        {
            AnimationDatabase::add(self.rc());
        }
        self.target.set(angle);
    }
    pub fn add_limits(&self, low: &mut f32, high: &mut f32) {
        let joint = self.joint.borrow().clone();
        if let Some(joint) = joint {
            let joint_info = Hierarchy::require_joint(Some(&joint));
            *low += joint_info.min0;
            *high += joint_info.max0;
        }
    }
    pub fn initialize(&self, owner_gun: Rc<GunEquip>, instance: Rc<EngineInstance>) {
        *self.gun.borrow_mut() = Some(owner_gun.clone());
        *self.joint.borrow_mut() = Some(instance.clone());
        let joint_info = instance.joint_info();
        if let Some(joint_info) = joint_info
            && (joint_info.min0 - joint_info.max0).abs() >= MathConstants::TWO_PI
        {
            self.limited.set(false);
        }
        let mut current = [self.current.get()];
        let found = instance.get_joint_state(&mut current);
        self.current.set(current[0]);
        if !found {
            Log::error(&format!(
                "ID(0x{:X}) Failed to get the joint state for gun. ARCH({}) FILE({})",
                owner_gun.get_owner().simple_object_base().id.get().value,
                owner_gun
                    .get_archetype()
                    .archetype_root_base()
                    .nickname
                    .get()
                    .get_string(),
                owner_gun
                    .get_archetype()
                    .archetype_root_base()
                    .archetype_file
                    .borrow()
                    .get_string()
            ));
        }
    }
}

impl AnimationDatabaseManualChannel for GunEquipJointChannel {
    fn animation_database_manual_channel_base(&self) -> &AnimationDatabaseManualChannelBase {
        &self.base
    }
    fn animation_database_manual_channel_rc(&self) -> Rc<dyn AnimationDatabaseManualChannel> {
        self.rc()
    }
    fn update(&self, delta: f32) {
        let mut difference = self.target.get() - self.current.get();
        if !self.limited.get() {
            if difference > MathConstants::PI {
                difference -= MathConstants::TWO_PI;
            } else if difference < -MathConstants::PI {
                difference += MathConstants::TWO_PI;
            }
        }
        let mut angle = self.current.get();
        let gun = self.gun.borrow().clone();
        let step = gun.map_or(0.0, |gun| gun.gun_archetype().turn_rate.get()) * delta;
        if difference.abs() < step {
            angle += difference;
        } else if difference > 0.0 {
            angle += step;
        } else {
            angle -= step;
        }
        if angle > MathConstants::PI {
            angle -= MathConstants::TWO_PI;
        } else if angle < -MathConstants::PI {
            angle += MathConstants::TWO_PI;
        }
        let joint = self.joint.borrow().clone();
        if let Some(joint) = &joint {
            joint.set_joint_state(&[angle]);
        }
        if let Some(joint) = &joint {
            let mut state = [angle];
            joint.get_joint_state(&mut state);
            angle = state[0];
        }
        self.settled
            .set((((self.current.get() - angle).abs()) as f64) < 0.0001);
        self.current.set(angle);
    }
    fn get_instance(&self) -> Option<Rc<EngineInstance>> {
        self.joint.borrow().clone()
    }
}
