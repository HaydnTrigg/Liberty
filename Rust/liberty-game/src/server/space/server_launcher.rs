use crate::common::ClientId;
use crate::common::Equip;
use crate::common::GameMode;
use crate::common::LauncherEquip;
use crate::common::LauncherEquipBase;
use crate::common::ProjectileLaunchInfo;
use crate::server::ServerModule;
use crate::server::space::CounterMeasureLaunch;
use crate::server::space::MineLaunch;
use crate::server::space::MunitionLaunch;
use crate::server::space::ProjectileLaunch;
use crate::server::space::ServerEquipment;
use crate::server::space::ServerEquipmentBase;
use crate::server::space::ServerEquippedObject;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;

pub struct ServerLauncherBase {
    pub base: ServerEquipmentBase,
    pub last_damage_time: Cell<f64>,
}

impl ServerLauncherBase {
    pub fn new(equipment: &Rc<dyn Equip>, owner: &Rc<dyn ServerEquippedObject>) -> Self {
        Self {
            base: ServerEquipmentBase::new(equipment.clone(), owner.clone()),
            last_damage_time: Cell::new(0.0),
        }
    }
    pub fn forward_target(equipment: &Rc<dyn Equip>) -> Vector {
        let launcher = LauncherEquipBase::cast_equip_2(Some(equipment))
            .expect("Unable to cast the equipment to a launcher.");
        let mut direction = launcher.get_average_barrel_world_direction();
        direction.resize(1.0e10);
        launcher.get_average_barrel_world_position() + direction
    }
    pub fn launch_info(
        launcher: &Rc<dyn LauncherEquip>,
        target: Vector,
    ) -> Vec<Rc<ProjectileLaunchInfo>> {
        launcher.compute_launch_info(target)
    }
    pub fn fill_launch(launch: &Rc<CounterMeasureLaunch>, launch_info: &Rc<ProjectileLaunchInfo>) {
        launch.position.set(launch_info.position.get());
        launch.orientation.set(launch_info.orientation.get());
        launch.velocity.set(launch_info.velocity.get());
    }
    pub fn fill_launch_mine_launch_projectile_launch_info(
        launch: &Rc<MineLaunch>,
        launch_info: &Rc<ProjectileLaunchInfo>,
    ) {
        launch.position.set(launch_info.position.get());
        launch.orientation.set(launch_info.orientation.get());
        launch.velocity.set(launch_info.velocity.get());
    }
    pub fn fill_launch_munition_launch_projectile_launch_info(
        launch: &Rc<MunitionLaunch>,
        launch_info: &Rc<ProjectileLaunchInfo>,
    ) {
        launch.position.set(launch_info.position.get());
        launch.orientation.set(launch_info.orientation.get());
        launch.velocity.set(launch_info.velocity.get());
    }
    pub fn fill_launch_projectile_launch_projectile_launch_info(
        launch: &Rc<ProjectileLaunch>,
        launch_info: &Rc<ProjectileLaunchInfo>,
    ) {
        launch.position.set(launch_info.position.get());
        launch.orientation.set(launch_info.orientation.get());
        launch.velocity.set(launch_info.velocity.get());
    }
}

pub trait ServerLauncher: ServerEquipment {
    fn server_launcher_base(&self) -> &ServerLauncherBase;
    fn server_launcher_rc(&self) -> Rc<dyn ServerLauncher>;
    fn fire(&self, target: Vector) -> bool;
    fn fire_remote(&self, target: Vector) -> bool;
    fn fire_forward(&self, client: ClientId) {
        server_launcher_fire_forward(self, client)
    }
    fn can_fire_remote(&self) -> bool {
        let base = self.server_equipment_base();
        let equipment = base.equipment.borrow().clone();
        let Some(equipment) = equipment else {
            return false;
        };
        if equipment.is_destroyed() || base.owner.is_dead() {
            return false;
        }

        let launcher = LauncherEquipBase::cast_equip_2(Some(&equipment))
            .expect("Unable to cast the equipment to a launcher.");
        if !GameMode::is_single_player() {
            if !launcher.ammo_needs_met() {
                return false;
            }

            launcher.consume_fire_resources();
        }

        let client = base.owner.common_simple_object().get_owner_player();
        let ship = base.owner.get_id();
        let players = ServerModule::current().players.clone();
        if players.is_logged_in_ship_owner(client, ship) {
            let projectile = launcher.required_projectile();
            if projectile.archetype_projectile_base().requires_ammo.get() {
                let count = launcher.get_projectiles_per_fire();
                players
                    .get(client)
                    .remove_cargo(projectile.get_id(), count as i32, 1.0, false);
            }
        }
        true
    }
}

pub fn server_launcher_fire_forward<This: ServerLauncher + ?Sized>(this: &This, _client: ClientId) {
    this.fire(ServerLauncherBase::forward_target(
        &this.required_equipment(),
    ));
}
