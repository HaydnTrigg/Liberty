use crate::common::Archetype;
use crate::common::ArchetypeEquipment;
use crate::common::ArchetypeId;
use crate::common::ArchetypeLauncher;
use crate::common::ArchetypeProjectile;
use crate::common::AttachedEquip;
use crate::common::AttachedEquipBase;
use crate::common::CargoEquip;
use crate::common::Equip;
use crate::common::EquipStatus;
use crate::common::EquipType;
use crate::common::EquippedObject;
use crate::common::FireResult;
use crate::common::GameObject;
use crate::common::Hierarchy;
use crate::common::OrientationMatrices;
use crate::common::ProjectileLaunchInfo;
use crate::common::Ship;
use crate::common::UpdateLevel;
use crate::common::attached_equip_connect;
use crate::common::attached_equip_destruct;
use crate::common::attached_equip_disconnect;
use crate::common::attached_equip_update;
use crate::common::equip_get_status;
use crate::common::launcher_archetype_of;
use crate::common::projectile_archetype_of;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::HardpointInfo;
use liberty_platform::Log;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct LauncherEquipBase {
    pub base: AttachedEquipBase,
    pub projectile: Option<Rc<dyn ArchetypeProjectile>>,
    pub time_since_fire: Cell<f32>,
    pub barrels: RefCell<Vec<Rc<LauncherEquipBarrel>>>,
}

impl LauncherEquipBase {
    const TIME_SINCE_FIRE_LIMIT: f32 = 10000.0;
    pub fn new(
        r#type: EquipType,
        owner: &Rc<dyn EquippedObject>,
        id: u16,
        archetype: &Rc<dyn ArchetypeLauncher>,
        temporary: bool,
    ) -> Self {
        let equipment: Rc<dyn ArchetypeEquipment> = archetype.clone();
        let base = AttachedEquipBase::new(r#type, owner, id, &equipment, temporary);
        let projectile_name = archetype
            .archetype_launcher_base()
            .projectile_archetype
            .get();
        let projectile = Archetype::get_equipment(ArchetypeId::new(projectile_name.get_id())).map(
            |projectile| {
                projectile_archetype_of(&projectile).expect("The archetype is not a projectile.")
            },
        );
        match &projectile {
            None => Log::error(&format!(
                "Failed to find projectile archetype for gun.  Archetype is \"{}\"",
                projectile_name.get_string()
            )),
            Some(projectile) => {
                projectile.load();
            }
        }
        Self {
            base,
            projectile,
            time_since_fire: Cell::new(0.0),
            barrels: RefCell::new(Vec::new()),
        }
    }
    pub fn cast_equip_2(equip: Option<&Rc<dyn Equip>>) -> Option<Rc<dyn LauncherEquip>> {
        if let Some(equip) = equip.filter(|equip| {
            equip.get_type() == EquipType::Gun
                || equip.get_type() == EquipType::MineDropper
                || equip.get_type() == EquipType::CountermeasureDropper
        }) {
            return Some(
                equip
                    .as_launcher_equip()
                    .expect("The equipment is not a launcher."),
            );
        }
        None
    }
}

pub trait LauncherEquip: AttachedEquip {
    fn launcher_equip_base(&self) -> &LauncherEquipBase;
    fn launcher_equip_rc(&self) -> Rc<dyn LauncherEquip>;
    fn projectile_archetype(&self) -> Option<Rc<dyn ArchetypeProjectile>> {
        self.launcher_equip_base().projectile.clone()
    }
    fn required_projectile(&self) -> Rc<dyn ArchetypeProjectile> {
        self.launcher_equip_base()
            .projectile
            .clone()
            .expect("The launcher has no projectile.")
    }
    fn launcher_archetype(&self) -> Rc<dyn ArchetypeLauncher> {
        launcher_archetype_of(&self.equip_base().archetype)
            .expect("The equipment archetype is not a launcher.")
    }
    fn get_power_draw_per_fire(&self) -> f32 {
        launcher_equip_get_power_draw_per_fire(self)
    }
    fn fire(&self, target: Vector) -> FireResult {
        launcher_equip_fire(self, target)
    }
    fn consume_fire_resources(&self) {
        launcher_equip_consume_fire_resources(self)
    }
    fn compute_launch_info(&self, target: Vector) -> Vec<Rc<ProjectileLaunchInfo>> {
        launcher_equip_compute_launch_info(self, target)
    }
    fn compute_launch_info_one_barrel(
        &self,
        launch: &Rc<ProjectileLaunchInfo>,
        barrel: i32,
        target: Vector,
    ) {
        launcher_equip_compute_launch_info_one_barrel(self, launch, barrel, target)
    }
    fn compute_projectile_position_and_velocity_one_barrel(
        &self,
        position: &mut Vector,
        velocity: &mut Vector,
        barrel: i32,
        target: Vector,
    ) {
        let barrel_position = self.get_barrel_world_position(barrel as u32);
        let mut direction = target - barrel_position;
        direction.resize(
            self.launcher_archetype()
                .archetype_launcher_base()
                .muzzle_velocity
                .get(),
        );
        *position = barrel_position;
        *velocity = direction;
    }
    fn get_ammo_count(&self) -> i32 {
        launcher_equip_get_ammo_count(self)
    }
    fn ammo_needs_met(&self) -> bool {
        launcher_equip_ammo_needs_met(self)
    }
    fn draw_ammo_from_cargo(&self, count: i32) {
        launcher_equip_draw_ammo_from_cargo(self, count)
    }
    fn power_needs_met(&self) -> bool {
        launcher_equip_power_needs_met(self)
    }
    fn draw_power(&self, count: i32) {
        launcher_equip_draw_power(self, count)
    }
    fn refire_delay_elapsed(&self) -> bool {
        launcher_equip_efire_delay_elapsed(self)
    }
    fn get_barrel_world_position(&self, barrel: u32) -> Vector {
        let barrels = self.launcher_equip_base().barrels.borrow().clone();
        if self.is_destroyed() || barrel >= barrels.len() as u32 {
            return Vector::new(0.0, 0.0, 0.0);
        }
        let transform = barrels[barrel as usize].hardpoint.transform();
        transform.rotate_translate(barrels[barrel as usize].position)
    }
    fn get_barrel_world_direction(&self, barrel: u32) -> Vector {
        let barrels = self.launcher_equip_base().barrels.borrow().clone();
        if self.is_destroyed() || barrel >= barrels.len() as u32 {
            return Vector::new(0.0, 0.0, 0.0);
        }
        let orientation =
            barrels[barrel as usize].hardpoint.orientation() * barrels[barrel as usize].orientation;
        -orientation.get_k()
    }
    fn get_average_barrel_world_position(&self) -> Vector {
        let mut sum = Vector::new(0.0, 0.0, 0.0);
        let count = self.get_projectiles_per_fire() as i32;
        for barrel in 0..count {
            sum += self.get_barrel_world_position(barrel as u32);
        }
        sum /= count as f32;
        sum
    }
    fn get_average_barrel_world_direction(&self) -> Vector {
        let mut sum = Vector::new(0.0, 0.0, 0.0);
        let count = self.get_projectiles_per_fire() as i32;
        for barrel in 0..count {
            sum += self.get_barrel_world_direction(barrel as u32);
        }
        sum /= count as f32;
        sum
    }
    fn get_projectiles_per_fire(&self) -> u32 {
        self.launcher_equip_base().barrels.borrow().len() as u32
    }
    fn can_fire(&self, target: Vector) -> FireResult {
        launcher_equip_can_fire(self, target)
    }
}

pub fn launcher_equip_destruct<This: LauncherEquip + ?Sized>(this: &This) {
    this.destroy();
    if let Some(projectile) = &this.launcher_equip_base().projectile {
        projectile.release();
    }
    attached_equip_destruct(this);
}

pub fn launcher_equip_update<This: LauncherEquip + ?Sized>(
    this: &This,
    delta: f32,
    level: UpdateLevel,
) -> bool {
    let time_since_fire = &this.launcher_equip_base().time_since_fire;
    if time_since_fire.get() < LauncherEquipBase::TIME_SINCE_FIRE_LIMIT {
        time_since_fire.set(time_since_fire.get() + delta);
    }
    attached_equip_update(this, delta, level)
}

pub fn launcher_equip_get_status<This: LauncherEquip + ?Sized>(
    this: &This,
    status: &mut EquipStatus,
) {
    equip_get_status(this, status);
    if !status.destroyed && !status.disabled {
        if this.get_ammo_count() == 0 {
            status.no_ammo = true;
        } else {
            if this.power_needs_met() {
                status.powered = true;
            }
            if this.refire_delay_elapsed() {
                status.refire_ready = true;
            }
        }
    }
}

pub fn launcher_equip_is_disabled<This: LauncherEquip + ?Sized>(this: &This) -> bool {
    if this.get_owner().equipped_object_base().recovers.get() {
        return this.get_relative_health() <= 0.0;
    }
    false
}

pub fn launcher_equip_connect<This: LauncherEquip + ?Sized>(this: &This, hardpoint: &str) -> bool {
    if !attached_equip_connect(this, hardpoint) {
        return false;
    }
    for barrel_number in 1u32..100 {
        let mut fire_hardpoint: Option<Rc<EngineInstance>> = None;
        let mut hardpoint_info = HardpointInfo::default();
        let barrel_name = format!("HPFire{:02}", barrel_number);
        let found = Hierarchy::find_hardpoint_in_object_space(
            this.get_root_instance().as_ref(),
            Some(&barrel_name),
            &mut fire_hardpoint,
            &mut hardpoint_info,
        );
        let Some(fire_hardpoint) = fire_hardpoint.filter(|_| found) else {
            if barrel_number == 1 {
                Log::error(&format!(
                    "{} has no HpFire01 hardpoint.",
                    this.equip_base()
                        .archetype
                        .archetype_root_base()
                        .archetype_file
                        .borrow()
                        .value
                ));
                return false;
            }
            break;
        };
        this.launcher_equip_base()
            .barrels
            .borrow_mut()
            .push(LauncherEquipBarrel::new(
                fire_hardpoint,
                hardpoint_info.orientation,
                hardpoint_info.point,
            ));
    }
    true
}

pub fn launcher_equip_disconnect<This: LauncherEquip + ?Sized>(this: &This) {
    this.launcher_equip_base().barrels.borrow_mut().clear();
    attached_equip_disconnect(this);
}

pub fn launcher_equip_get_power_draw_per_fire<This: LauncherEquip + ?Sized>(this: &This) -> f32 {
    this.get_projectiles_per_fire() as f32
        * this
            .launcher_archetype()
            .archetype_launcher_base()
            .power_usage
            .get()
}

pub fn launcher_equip_fire<This: LauncherEquip + ?Sized>(
    this: &This,
    target: Vector,
) -> FireResult {
    let result = this.can_fire(target);
    if result != FireResult::RefireDelay {
        this.launcher_equip_base().time_since_fire.set(0.0);
    }
    result
}

pub fn launcher_equip_consume_fire_resources<This: LauncherEquip + ?Sized>(this: &This) {
    let count = this.get_projectiles_per_fire();
    this.draw_ammo_from_cargo(count as i32);
    this.draw_power(count as i32);
}

pub fn launcher_equip_compute_launch_info<This: LauncherEquip + ?Sized>(
    this: &This,
    target: Vector,
) -> Vec<Rc<ProjectileLaunchInfo>> {
    let count = this.get_projectiles_per_fire();
    let mut launches: Vec<Rc<ProjectileLaunchInfo>> = Vec::new();
    for barrel in 0..count {
        let launch = ProjectileLaunchInfo::new();
        launches.push(launch.clone());
        this.compute_launch_info_one_barrel(&launch, barrel as i32, target);
    }
    launches
}

pub fn launcher_equip_compute_launch_info_one_barrel<This: LauncherEquip + ?Sized>(
    this: &This,
    launch: &Rc<ProjectileLaunchInfo>,
    barrel: i32,
    target: Vector,
) {
    let owner_velocity = this.get_owner().get_velocity();
    let mut velocity = Vector::default();
    let mut position = launch.position.get();
    this.compute_projectile_position_and_velocity_one_barrel(
        &mut position,
        &mut velocity,
        barrel,
        target,
    );
    launch.position.set(position);
    launch.velocity.set(owner_velocity + velocity);
    launch.orientation.set(OrientationMatrices::look(velocity));
}

pub fn launcher_equip_get_ammo_count<This: LauncherEquip + ?Sized>(this: &This) -> i32 {
    let Some(projectile) = &this.launcher_equip_base().projectile else {
        return 0;
    };
    if !projectile.archetype_projectile_base().requires_ammo.get() {
        return -1;
    }
    let projectile_id = projectile.archetype_root_base().nickname.get().get_id();
    let manager = this
        .get_owner()
        .equipped_object_base()
        .equip_manager
        .clone();
    for equip in manager.equipment(EquipType::Cargo, false) {
        if equip
            .get_archetype()
            .archetype_root_base()
            .nickname
            .get()
            .get_id()
            == projectile_id
        {
            return equip
                .downcast::<CargoEquip>()
                .expect("The equipment is not cargo.")
                .get_count() as i32;
        }
    }
    0
}

pub fn launcher_equip_ammo_needs_met<This: LauncherEquip + ?Sized>(this: &This) -> bool {
    let count = this.get_ammo_count();
    count < 0 || count as u32 >= this.get_projectiles_per_fire()
}

pub fn launcher_equip_draw_ammo_from_cargo<This: LauncherEquip + ?Sized>(this: &This, count: i32) {
    let projectile = match &this.launcher_equip_base().projectile {
        Some(projectile) if projectile.archetype_projectile_base().requires_ammo.get() => {
            projectile.clone()
        }
        _ => return,
    };
    let projectile_id = projectile.archetype_root_base().nickname.get().get_id();
    let manager = this
        .get_owner()
        .equipped_object_base()
        .equip_manager
        .clone();
    for equip in manager.equipment(EquipType::Cargo, false) {
        if equip
            .get_archetype()
            .archetype_root_base()
            .nickname
            .get()
            .get_id()
            == projectile_id
        {
            equip
                .downcast::<CargoEquip>()
                .expect("The equipment is not cargo.")
                .remove_from_stack(count as u32);
            return;
        }
    }
    Log::warning(&format!(
        "LauncherEquip.DrawAmmoFromCargo({}): ammo pack not found!",
        count
    ));
}

pub fn launcher_equip_power_needs_met<This: LauncherEquip + ?Sized>(this: &This) -> bool {
    this.get_owner().equipped_object_base().power.get() - this.get_power_draw_per_fire() >= 0.0
}

pub fn launcher_equip_draw_power<This: LauncherEquip + ?Sized>(this: &This, count: i32) {
    let draw = count as f32
        * this
            .launcher_archetype()
            .archetype_launcher_base()
            .power_usage
            .get();
    if draw > 0.0 {
        let owner = this.get_owner();
        let mut power = owner.equipped_object_base().power.get() - draw;
        if power < 0.0 {
            power = 0.0;
        }
        owner.equipped_object_base().power.set(power);
    }
}

pub fn launcher_equip_efire_delay_elapsed<This: LauncherEquip + ?Sized>(this: &This) -> bool {
    this.launcher_equip_base().time_since_fire.get()
        >= this
            .launcher_archetype()
            .archetype_launcher_base()
            .refire_delay
            .get()
}

pub fn launcher_equip_can_fire<This: LauncherEquip + ?Sized>(
    this: &This,
    _target: Vector,
) -> FireResult {
    if this.is_destroyed() {
        return FireResult::ObjectDestroyed;
    }
    if this.is_disabled() {
        return FireResult::ObjectDisabled;
    }
    if !this.refire_delay_elapsed() {
        return FireResult::RefireDelay;
    }
    if !this.power_needs_met() {
        return FireResult::PowerRequirements;
    }
    if !this.ammo_needs_met() {
        return FireResult::AmmoRequirements;
    }
    let owner = this.get_owner();
    if owner.is_cloaked() {
        return FireResult::CloakActive;
    }
    let object: Rc<dyn GameObject> = owner;
    if let Some(ship) = object.downcast::<Ship>()
        && ship.is_using_tradelane()
    {
        return FireResult::Tradelane;
    }
    FireResult::Success
}

pub struct LauncherEquipBarrel {
    pub this: Weak<Self>,
    pub hardpoint: Rc<EngineInstance>,
    pub orientation: Matrix3,
    pub position: Vector,
}

impl LauncherEquipBarrel {
    pub fn new(hardpoint: Rc<EngineInstance>, orientation: Matrix3, position: Vector) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            hardpoint,
            orientation,
            position,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
