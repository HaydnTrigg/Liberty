use crate::common::ArchetypeEngine;
use crate::common::ArchetypeEquipment;
use crate::common::CacheString;
use crate::common::EngineConstants;
use crate::common::Equip;
use crate::common::EquipBase;
use crate::common::EquipType;
use crate::common::EquipmentItem;
use crate::common::EquippedObject;
use crate::common::ExhaustNozzleInfo;
use crate::common::GameObject;
use crate::common::Hierarchy;
use crate::common::ISwitchableController;
use crate::common::InternalEquip;
use crate::common::InternalEquipBase;
use crate::common::PhysicsSystemControllerState;
use crate::common::PhysicsSystemIController;
use crate::common::Ship;
use crate::common::StringCache;
use crate::common::SwitchableControllerState;
use crate::common::UpdateLevel;
use crate::common::equip_activate;
use crate::common::equip_is_functioning;
use crate::common::equip_update;
use crate::common::equipment_archetype_as;
use crate::common::internal_equip_destruct;
use crate::common::notifications::CollisionGroupDestroyedNotification;
use crate::common::notifications::CruiseStateNotification;
use crate::common::notifications::Notification;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::HardpointInfo;
use liberty_engine::scene::IInstanceHandler;
use liberty_physics::world::IPhysicsControllerUser;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct EngineEquip {
    pub this: Weak<Self>,
    pub base: InternalEquipBase,
    pub nozzles: RefCell<Vec<Rc<ExhaustNozzleInfo>>>,
    pub last_throttle: Cell<f32>,
    pub cruise_acceleration_time_elapsed: Cell<f32>,
    pub cruise_charge_time_elapsed: Cell<f32>,
    pub cruise_engaged: Cell<bool>,
    pub switchable_controller_state: Rc<SwitchableControllerState>,
    pub controller_state: Rc<PhysicsSystemControllerState>,
}

impl EngineEquip {
    pub fn new(
        ship: &Rc<Ship>,
        id: u16,
        archetype: &Rc<ArchetypeEngine>,
        temporary: bool,
    ) -> Rc<Self> {
        let owner: Rc<dyn EquippedObject> = ship.clone();
        let equipment: Rc<dyn ArchetypeEquipment> = archetype.clone();
        let base = InternalEquipBase::new(EquipType::Engine, &owner, id, &equipment, temporary);
        let mut nozzles: Vec<Rc<ExhaustNozzleInfo>> = Vec::new();
        let mut hardpoint_name = CacheString::new();
        let mut hardpoint: Option<Rc<EngineInstance>> = None;
        let nozzle_count = ship.ship_archetype().exhaust_nozzle_count.get();
        let instance = owner.engine_object_base().instance.borrow().clone();
        for nozzle_number in 1..=nozzle_count {
            Self::build_nozzle_hardpoint_name(nozzle_number, &mut hardpoint_name);
            let mut hardpoint_info = HardpointInfo::default();
            if Hierarchy::find_hardpoint_in_object_space(
                instance.as_ref(),
                Some(&hardpoint_name.get_string()),
                &mut hardpoint,
                &mut hardpoint_info,
            ) {
                let nozzle = ExhaustNozzleInfo::new();
                nozzle
                    .sub_object_id
                    .set(ship.instance_to_sub_object_id(hardpoint.as_ref()));
                *nozzle.hardpoint.borrow_mut() = hardpoint.clone();
                nozzle.orientation.set(hardpoint_info.orientation);
                nozzle.position.set(hardpoint_info.point);
                nozzles.push(nozzle);
            }
        }
        let value = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            nozzles: RefCell::new(nozzles),
            last_throttle: Cell::new(0.0),
            cruise_acceleration_time_elapsed: Cell::new(0.0),
            cruise_charge_time_elapsed: Cell::new(0.0),
            cruise_engaged: Cell::new(false),
            switchable_controller_state: SwitchableControllerState::new(),
            controller_state: PhysicsSystemControllerState::new(),
        });
        value.activate(true);
        value
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn owning_ship(&self) -> Rc<Ship> {
        let owner: Rc<dyn GameObject> = self.get_owner();
        owner
            .downcast::<Ship>()
            .expect("The engine's owner is not a ship.")
    }
    pub fn is_cruise_engaged(&self) -> bool {
        self.cruise_engaged.get()
    }
    pub fn get_cruise_charge_time(&self) -> f32 {
        self.engine_archetype().cruise_charge_time.get()
    }
    pub fn engine_archetype(&self) -> Rc<ArchetypeEngine> {
        equipment_archetype_as::<ArchetypeEngine>(&self.equip_base().archetype)
    }
    pub fn cast(equip: Option<&Rc<dyn Equip>>) -> Option<Rc<EngineEquip>> {
        if let Some(equip) = equip.filter(|equip| equip.get_type() == EquipType::Engine) {
            return Some(
                equip
                    .downcast::<EngineEquip>()
                    .expect("The equipment is not an engine."),
            );
        }
        None
    }
    pub fn build_nozzle_hardpoint_name(number: i32, name: &mut CacheString) {
        name.set_value(StringCache::allocate(
            Some(&format!("HpEngine0{}", number)),
            false,
        ));
    }
    pub fn get_linear_drag(&self) -> f32 {
        self.engine_archetype().linear_drag.get()
    }
    pub fn get_thrust(&self, throttle: f32) -> f32 {
        let mut throttle = throttle;
        if throttle < 0.0 {
            throttle *= self.engine_archetype().reverse_fraction.get();
        }
        throttle * self.engine_archetype().max_force.get()
    }
    pub fn get_power_draw(&self, throttle: f32) -> f32 {
        if self.is_functioning() {
            return throttle.abs() * self.engine_archetype().power_usage.get();
        }
        0.0
    }
    pub fn get_cruise_drag(&self) -> f32 {
        self.get_linear_drag() + EngineConstants::cruise_drag()
    }
    pub fn get_cruise_thrust(&self, throttle: f32) -> f32 {
        self.owning_ship().get_linear_drag() * EngineConstants::cruising_speed() * throttle
    }
    pub fn get_cruise_power_draw(&self) -> f32 {
        self.engine_archetype().cruise_power_usage.get()
    }
    fn notify_cruise_state(&self, state: EngineEquipCruiseState) {
        let notification: Rc<dyn Notification> = CruiseStateNotification::new(state);
        self.notify(&notification);
    }
    pub fn engage_cruise(&self, engage: bool, instant: bool) {
        if !self.is_active() || self.cruise_engaged.get() == engage {
            return;
        }
        self.cruise_engaged.set(engage);
        if engage {
            self.owning_ship().set_throttle(1.0);
            if instant {
                self.cruise_charge_time_elapsed
                    .set(self.get_cruise_charge_time());
                self.notify_cruise_state(EngineEquipCruiseState::Charged);
                PhysicsSystemIController::wakeup(self);
                return;
            }
            let thrust = self.get_thrust(1.0);
            let cruise_thrust = self.get_cruise_thrust(1.0);
            self.cruise_acceleration_time_elapsed
                .set(EngineConstants::cruise_acceleration_time() * thrust / cruise_thrust);
            if self.cruise_charge_time_elapsed.get() >= 0.0 {
                self.notify_cruise_state(EngineEquipCruiseState::Charging);
                PhysicsSystemIController::wakeup(self);
                return;
            }
        } else {
            self.owning_ship().set_throttle(1.0);
            if instant {
                self.cruise_charge_time_elapsed
                    .set(-EngineConstants::cruise_disrupt_time());
                self.notify_cruise_state(EngineEquipCruiseState::Disrupted);
            } else {
                if self.cruise_charge_time_elapsed.get() > 0.0 {
                    self.cruise_charge_time_elapsed.set(0.0);
                }
                self.notify_cruise_state(EngineEquipCruiseState::Off);
            }
            self.cruise_acceleration_time_elapsed.set(0.0);
        }
        PhysicsSystemIController::wakeup(self);
    }
}

impl Equip for EngineEquip {
    fn equip_base(&self) -> &EquipBase {
        &self.base.base
    }
    fn equip_rc(&self) -> Rc<dyn Equip> {
        self.rc()
    }
    fn is_functioning(&self) -> bool {
        let thrust = if self.nozzles.borrow().is_empty() {
            self.engine_archetype().indestructible.get()
        } else {
            true
        };
        equip_is_functioning(self) && Equip::is_controller_enabled(self) && thrust
    }
    fn destruct(&self) {
        self.destroy();
        let controller: Rc<dyn ISwitchableController> = self.rc();
        <dyn ISwitchableController>::destruct(&controller);
        self.controller_state.delete();
        internal_equip_destruct(self);
    }
    fn notify_collision_group_destroyed(&self, group: u16) {
        let mut index = 0;
        while index < self.nozzles.borrow().len() {
            let sub_object_id = self.nozzles.borrow()[index].sub_object_id.get();
            if sub_object_id == group {
                self.nozzles.borrow_mut().remove(index);
                let notification: Rc<dyn Notification> =
                    CollisionGroupDestroyedNotification::new(group);
                self.notify(&notification);
            } else {
                index += 1;
            }
        }
    }
    fn update(&self, delta: f32, level: UpdateLevel) -> bool {
        if self.is_functioning() {
            let charge_time_elapsed = &self.cruise_charge_time_elapsed;
            if self.cruise_engaged.get() {
                if charge_time_elapsed.get() < self.engine_archetype().cruise_charge_time.get() {
                    let elapsed = charge_time_elapsed.get();
                    charge_time_elapsed.set(charge_time_elapsed.get() + delta);
                    if elapsed < 0.0 {
                        if charge_time_elapsed.get() >= 0.0 {
                            let state = if self.engine_archetype().cruise_charge_time.get() > 0.0 {
                                EngineEquipCruiseState::Charging
                            } else {
                                EngineEquipCruiseState::Charged
                            };
                            self.notify_cruise_state(state);
                        }
                    } else {
                        let charge_time = self.engine_archetype().cruise_charge_time.get();
                        if elapsed < charge_time && charge_time_elapsed.get() >= charge_time {
                            self.notify_cruise_state(EngineEquipCruiseState::Charged);
                        }
                    }
                }
            } else if charge_time_elapsed.get() < 0.0 {
                charge_time_elapsed.set(charge_time_elapsed.get() + delta);
                if charge_time_elapsed.get() > 0.0 {
                    charge_time_elapsed.set(0.0);
                }
            }
            if level != UpdateLevel::Dumb {
                let throttle = self.owning_ship().get_throttle();
                if throttle != self.last_throttle.get() && throttle != 0.0 {
                    PhysicsSystemIController::wakeup(self);
                    self.last_throttle.set(throttle);
                }
            }
        }
        equip_update(self, delta, level)
    }
    fn get_equipment_item(&self, item: &Rc<EquipmentItem>) -> bool {
        crate::common::internal_equip_get_equipment_item(self, item)
    }
    fn activate(&self, activate: bool) -> bool {
        if !activate {
            self.engage_cruise(false, false);
        }
        let active = equip_activate(self, activate);
        if active {
            Equip::enable_controller(self);
        } else {
            Equip::disable_controller(self);
        }
        active
    }
    fn enable_controller(&self) {
        if self.is_active() {
            let owner: Rc<dyn GameObject> = self.get_owner();
            self.rc().control_object(&owner);
        }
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

impl InternalEquip for EngineEquip {
    fn internal_equip_base(&self) -> &InternalEquipBase {
        &self.base
    }
    fn internal_equip_rc(&self) -> Rc<dyn InternalEquip> {
        self.rc()
    }
}

impl ISwitchableController for EngineEquip {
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

impl PhysicsSystemIController for EngineEquip {
    fn controller_state(&self) -> Rc<PhysicsSystemControllerState> {
        self.controller_state.clone()
    }
}

impl IPhysicsControllerUser for EngineEquip {
    fn simulate(&self, delta_time: f32) {
        let delta = delta_time;
        if !self.is_functioning() {
            return;
        }
        let ship = self.owning_ship();
        let thrust;
        let draw;
        if self.cruise_engaged.get() {
            if self.cruise_charge_time_elapsed.get()
                < self.engine_archetype().cruise_charge_time.get()
            {
                thrust = self.get_thrust(ship.get_throttle());
            } else {
                self.cruise_acceleration_time_elapsed
                    .set(self.cruise_acceleration_time_elapsed.get() + delta);
                let mut ramp = 1.0;
                if self.cruise_acceleration_time_elapsed.get()
                    < EngineConstants::cruise_acceleration_time()
                {
                    ramp = self.cruise_acceleration_time_elapsed.get()
                        / EngineConstants::cruise_acceleration_time();
                }
                thrust = self.get_cruise_thrust(ship.get_throttle()) * ramp;
            }
            draw = self.get_cruise_power_draw();
        } else {
            let throttle = ship.get_throttle();
            draw = self.get_power_draw(throttle);
            thrust = self.get_thrust(throttle);
        }
        let power = ship.equipped_object_base().power.get() - draw * delta;
        if power >= 0.0 {
            ship.equipped_object_base().power.set(power);
            if thrust != 0.0 {
                PhysicsSystemIController::push(
                    self,
                    ship.get_orientation().get_k(),
                    -(thrust * delta),
                );
            }
        }
    }
}

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum EngineEquipCruiseState {
    #[default]
    Off = 0,
    Disrupted = 1,
    Charging = 2,
    Charged = 3,
}
