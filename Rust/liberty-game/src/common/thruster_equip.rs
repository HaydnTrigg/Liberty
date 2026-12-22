use crate::common::ArchetypeEquipment;
use crate::common::ArchetypeThruster;
use crate::common::AttachedEquip;
use crate::common::AttachedEquipBase;
use crate::common::Equip;
use crate::common::EquipBase;
use crate::common::EquipType;
use crate::common::EquipmentItem;
use crate::common::EquippedObject;
use crate::common::ExternalEquip;
use crate::common::ExternalEquipBase;
use crate::common::GameObject;
use crate::common::ISwitchableController;
use crate::common::PhysicsSystemControllerState;
use crate::common::PhysicsSystemIController;
use crate::common::Ship;
use crate::common::SwitchableControllerState;
use crate::common::UpdateLevel;
use crate::common::equip_activate;
use crate::common::equipment_archetype_as;
use crate::common::notifications::NotEnoughPowerNotification;
use crate::common::notifications::Notification;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_physics::world::IPhysicsControllerUser;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ThrusterEquip {
    pub this: Weak<Self>,
    pub base: AttachedEquipBase,
    pub pushed_last_step: Cell<bool>,
    pub switchable_controller_state: Rc<SwitchableControllerState>,
    pub controller_state: Rc<PhysicsSystemControllerState>,
}

impl ThrusterEquip {
    pub fn new(
        owner: &Rc<dyn EquippedObject>,
        id: u16,
        archetype: &Rc<ArchetypeThruster>,
        temporary: bool,
    ) -> Rc<Self> {
        let equipment: Rc<dyn ArchetypeEquipment> = archetype.clone();
        let base = AttachedEquipBase::new(EquipType::Thruster, owner, id, &equipment, temporary);
        let value = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            pushed_last_step: Cell::new(false),
            switchable_controller_state: SwitchableControllerState::new(),
            controller_state: PhysicsSystemControllerState::new(),
        });
        Equip::enable_controller(&*value);
        value
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn thruster_archetype(&self) -> Rc<ArchetypeThruster> {
        equipment_archetype_as::<ArchetypeThruster>(&self.equip_base().archetype)
    }
    pub fn cast_equip_2(equip: Option<&Rc<dyn Equip>>) -> Option<Rc<ThrusterEquip>> {
        if let Some(equip) = equip.filter(|equip| equip.get_type() == EquipType::Thruster) {
            return Some(
                equip
                    .downcast::<ThrusterEquip>()
                    .expect("The equipment is not a thruster."),
            );
        }
        None
    }
    pub fn get_thrust(&self) -> f32 {
        self.thruster_archetype().max_force.get()
    }
    pub fn get_power_draw(&self) -> f32 {
        self.thruster_archetype().power_usage.get()
    }
    pub fn could_thrust(&self) -> bool {
        self.pushed_last_step.get()
    }
}

impl Equip for ThrusterEquip {
    fn equip_base(&self) -> &EquipBase {
        &self.base.base.base
    }
    fn equip_rc(&self) -> Rc<dyn Equip> {
        self.rc()
    }
    fn is_destroyed(&self) -> bool {
        crate::common::external_equip_is_destroyed(self)
    }
    fn destruct(&self) {
        self.destroy();
        let controller: Rc<dyn ISwitchableController> = self.rc();
        <dyn ISwitchableController>::destruct(&controller);
        self.controller_state.delete();
        crate::common::attached_equip_destruct(self);
    }
    fn update(&self, delta: f32, level: UpdateLevel) -> bool {
        crate::common::attached_equip_update(self, delta, level)
    }
    fn get_equipment_item(&self, item: &Rc<EquipmentItem>) -> bool {
        crate::common::external_equip_get_equipment_item(self, item)
    }
    fn activate(&self, activate: bool) -> bool {
        let result = equip_activate(self, activate);
        if result {
            PhysicsSystemIController::wakeup(self);
        } else {
            self.pushed_last_step.set(false);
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
    fn enable_controller(&self) {
        let owner: Rc<dyn GameObject> = self.get_owner();
        self.rc().control_object(&owner);
    }
    fn disable_controller(&self) {
        let controller: Rc<dyn ISwitchableController> = self.rc();
        <dyn ISwitchableController>::disable_controller_self(&controller);
    }
    fn is_controller_enabled(&self) -> bool {
        let controller: Rc<dyn ISwitchableController> = self.rc();
        <dyn ISwitchableController>::is_controller_enabled_self(&controller)
    }
}

impl ExternalEquip for ThrusterEquip {
    fn external_equip_base(&self) -> &ExternalEquipBase {
        &self.base.base
    }
    fn external_equip_rc(&self) -> Rc<dyn ExternalEquip> {
        self.rc()
    }
    fn is_connected(&self) -> bool {
        crate::common::attached_equip_is_connected(self)
    }
    fn connect(&self, hardpoint: &str) -> bool {
        crate::common::attached_equip_connect(self, hardpoint)
    }
    fn disconnect(&self) {
        crate::common::attached_equip_disconnect(self)
    }
    fn get_velocity(&self, velocity: &mut Vector) -> bool {
        crate::common::attached_equip_get_velocity(self, velocity)
    }
    fn get_center_of_mass(&self, center: &mut Vector) -> bool {
        crate::common::attached_equip_get_center_of_mass(self, center)
    }
}

impl AttachedEquip for ThrusterEquip {
    fn attached_equip_base(&self) -> &AttachedEquipBase {
        &self.base
    }
    fn attached_equip_rc(&self) -> Rc<dyn AttachedEquip> {
        self.rc()
    }
}

impl ISwitchableController for ThrusterEquip {
    fn switchable_controller_state(&self) -> Rc<SwitchableControllerState> {
        self.switchable_controller_state.clone()
    }
    fn is_controller_enabled(&self) -> bool {
        let controller: Rc<dyn ISwitchableController> = self.rc();
        <dyn ISwitchableController>::is_controller_enabled_self(&controller)
    }
    fn disable_controller(&self) {
        let controller: Rc<dyn ISwitchableController> = self.rc();
        <dyn ISwitchableController>::disable_controller_self(&controller);
    }
}

impl PhysicsSystemIController for ThrusterEquip {
    fn controller_state(&self) -> Rc<PhysicsSystemControllerState> {
        self.controller_state.clone()
    }
}

impl IPhysicsControllerUser for ThrusterEquip {
    fn simulate(&self, delta_time: f32) {
        self.pushed_last_step.set(false);
        if !self.is_functioning() {
            return;
        }
        let owner: Rc<dyn GameObject> = self.get_owner();
        let ship = owner
            .downcast::<Ship>()
            .expect("The thruster's owner is not a ship.");
        let power = self.get_power_draw() * delta_time;
        let available = ship.thrust_power.get();
        if power <= available {
            ship.thrust_power.set(available - power);
            PhysicsSystemIController::push(
                self,
                -self.get_owner().get_orientation().get_k(),
                self.get_thrust() * delta_time,
            );
            self.pushed_last_step.set(true);
        } else {
            let notification: Rc<dyn Notification> = NotEnoughPowerNotification::new();
            self.notify(&notification);
        }
    }
}
