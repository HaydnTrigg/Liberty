use crate::common::ArchetypeCounterMeasure;
use crate::common::ClientId;
use crate::common::CounterMeasureDropperEquip;
use crate::common::Equip;
use crate::common::FireResult;
use crate::common::INotify;
use crate::common::LauncherEquip;
use crate::common::notifications::CountermeasureAutoFireNotification;
use crate::common::notifications::Notification;
use crate::server::space::CounterMeasureLaunch;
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

pub struct ServerCounterMeasureDropper {
    pub this: Weak<Self>,
    pub base: ServerLauncherBase,
}

impl ServerCounterMeasureDropper {
    pub fn new(equipment: &Rc<dyn Equip>, owner: &Rc<dyn ServerEquippedObject>) -> Rc<Self> {
        let dropper = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ServerLauncherBase::new(equipment, owner),
        });
        connect_server_equipment(dropper.clone());
        dropper
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn launch(&self, target: Vector) {
        let dropper = self.dropper_equipment();
        let owner = self.base.base.owner.clone();

        let projectile = (dropper.required_projectile() as Rc<dyn Any>)
            .downcast::<ArchetypeCounterMeasure>()
            .expect("Unable to cast the projectile archetype.");
        let launch_object = CounterMeasureLaunch::new_counter_measure(projectile);
        launch_object.owner_id.set(owner.get_id());
        launch_object
            .launcher_id
            .set(self.required_equipment().get_id());

        let launcher: Rc<dyn LauncherEquip> = dropper;
        for launch in ServerLauncherBase::launch_info(&launcher, target) {
            ServerLauncherBase::fill_launch(&launch_object, &launch);
            owner
                .required_system()
                .launch_countermeasure(&launch_object);
        }
    }
    fn dropper_equipment(&self) -> Rc<CounterMeasureDropperEquip> {
        (self.required_equipment() as Rc<dyn Any>)
            .downcast::<CounterMeasureDropperEquip>()
            .expect("Unable to cast the equipment to a dropper.")
    }
}

impl ServerEquipment for ServerCounterMeasureDropper {
    fn server_equipment_base(&self) -> &ServerEquipmentBase {
        &self.base.base
    }
    fn server_equipment_rc(&self) -> Rc<dyn ServerEquipment> {
        self.rc()
    }
}

impl ServerLauncher for ServerCounterMeasureDropper {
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

        let dropper = self.dropper_equipment();
        if dropper.fire(target) != FireResult::Success {
            return false;
        }
        dropper.consume_fire_resources();
        self.launch(target);
        true
    }
    fn fire_remote(&self, target: Vector) -> bool {
        if !self.can_fire_remote() {
            return false;
        }
        self.launch(target);
        true
    }
}

impl INotify for ServerCounterMeasureDropper {
    fn notify(&self, notification: &Rc<dyn Notification>) {
        if (notification.clone() as Rc<dyn Any>)
            .downcast::<CountermeasureAutoFireNotification>()
            .is_err()
        {
            crate::server::space::server_equipment_notify(self, notification);
            return;
        }

        let owner = self.base.base.owner.clone();
        if owner.common_simple_object().get_owner_player() == ClientId::none() {
            let id = self.required_equipment().get_id();
            owner.fire_weapons(&[id], 1, None, ClientId::local());
        }
    }
}
