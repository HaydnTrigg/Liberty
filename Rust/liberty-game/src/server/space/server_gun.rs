use crate::common::ArchetypeMunitionSeekerType;
use crate::common::ClientId;
use crate::common::Equip;
use crate::common::FireResult;
use crate::common::GameMode;
use crate::common::GunEquip;
use crate::common::INotify;
use crate::common::LauncherEquip;
use crate::common::ObjectId;
use crate::common::SimpleObject;
use crate::common::SubObjectIds;
use crate::common::notifications::Notification;
use crate::server::space::MunitionLaunch;
use crate::server::space::ProjectileLaunch;
use crate::server::space::ServerEquipment;
use crate::server::space::ServerEquipmentBase;
use crate::server::space::ServerEquippedObject;
use crate::server::space::ServerLauncher;
use crate::server::space::ServerLauncherBase;
use crate::server::space::connect_server_equipment;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::rc::Rc;
use std::rc::Weak;

pub struct ServerGun {
    pub this: Weak<Self>,
    pub base: ServerLauncherBase,
}

impl ServerGun {
    pub fn new(equipment: &Rc<dyn Equip>, owner: &Rc<dyn ServerEquippedObject>) -> Rc<Self> {
        let gun = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ServerLauncherBase::new(equipment, owner),
        });
        connect_server_equipment(gun.clone());
        gun
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn launch_munitions(&self, target: Vector) {
        let gun = self.gun_equipment();
        let owner = self.base.base.owner.clone();

        let munition = MunitionLaunch::new_munition(gun.munition_archetype());
        munition.owner_id.set(owner.get_id());
        munition.launcher_id.set(self.required_equipment().get_id());

        let launcher: Rc<dyn LauncherEquip> = gun;
        for launch in ServerLauncherBase::launch_info(&launcher, target) {
            ServerLauncherBase::fill_launch_munition_launch_projectile_launch_info(
                &munition, &launch,
            );
            munition.target_id.set(
                launch
                    .target
                    .borrow()
                    .as_ref()
                    .map(|target| target.get_id())
                    .unwrap_or(ObjectId::none()),
            );
            munition
                .target_sub_object
                .set(launch.target_sub_object_id.get());
            owner.required_system().launch_munition(&munition);
        }
    }
    pub fn launch_projectiles(&self, target: Vector) {
        let gun = self.gun_equipment();
        let owner = self.base.base.owner.clone();
        let projectile = ProjectileLaunch::new_munition(gun.munition_archetype());
        projectile.owner_id.set(owner.get_id());

        let launcher: Rc<dyn LauncherEquip> = gun;
        for launch in ServerLauncherBase::launch_info(&launcher, target) {
            ServerLauncherBase::fill_launch_projectile_launch_projectile_launch_info(
                &projectile,
                &launch,
            );
            owner.required_system().launch_projectiles(&projectile);
        }
    }
    fn gun_equipment(&self) -> Rc<GunEquip> {
        (self.required_equipment() as Rc<dyn Any>)
            .downcast::<GunEquip>()
            .expect("Unable to cast the equipment to a gun.")
    }
}

impl ServerEquipment for ServerGun {
    fn server_equipment_base(&self) -> &ServerEquipmentBase {
        &self.base.base
    }
    fn server_equipment_rc(&self) -> Rc<dyn ServerEquipment> {
        self.rc()
    }
}

impl ServerLauncher for ServerGun {
    fn server_launcher_base(&self) -> &ServerLauncherBase {
        &self.base
    }
    fn server_launcher_rc(&self) -> Rc<dyn ServerLauncher> {
        self.rc()
    }
    fn fire(&self, target: Vector) -> bool {
        let equipment = self.base.base.equipment.borrow().clone();
        match equipment {
            Some(equipment) if !equipment.is_destroyed() && !self.base.base.owner.is_dead() => {}
            _ => return false,
        }

        let gun = self.gun_equipment();
        if gun.fire(target) != FireResult::Success {
            return false;
        }
        gun.consume_fire_resources();

        if gun.munition_archetype().seeker.get() != ArchetypeMunitionSeekerType::None {
            self.launch_munitions(target);
        } else if !GameMode::is_single_player() {
            self.launch_projectiles(target);
        }
        true
    }
    fn fire_remote(&self, target: Vector) -> bool {
        if !self.can_fire_remote() {
            return false;
        }

        if self.gun_equipment().munition_archetype().seeker.get()
            != ArchetypeMunitionSeekerType::None
        {
            self.launch_munitions(target);
        }
        true
    }
    fn fire_forward(&self, client: ClientId) {
        let mut target = ServerLauncherBase::forward_target(&self.required_equipment());
        let fired = self.fire(target);

        let system = self.base.base.owner.get_system();
        if let Some(system) = system
            && fired
        {
            if !GameMode::is_single_player() {
                let mut object: Option<Rc<dyn SimpleObject>> = None;
                let mut part = SubObjectIds::NONE;
                self.gun_equipment().get_target(&mut object, &mut part);
                if let Some(object) = object {
                    target = object.get_transform().inverse_rotate_translate(target);
                }
            }

            let guns = vec![self.required_equipment().get_id()];
            system.guns_fired(self.base.base.owner.get_id(), &guns, target, client);
        }
    }
}

impl INotify for ServerGun {
    fn notify(&self, notification: &Rc<dyn Notification>) {
        crate::server::space::server_equipment_notify(self, notification)
    }
}
