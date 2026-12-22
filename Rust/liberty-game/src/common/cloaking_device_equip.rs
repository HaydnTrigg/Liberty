use crate::common::ArchetypeCloakingDevice;
use crate::common::ArchetypeEquipment;
use crate::common::AttachedEquip;
use crate::common::AttachedEquipBase;
use crate::common::Equip;
use crate::common::EquipBase;
use crate::common::EquipType;
use crate::common::EquipmentItem;
use crate::common::EquippedObject;
use crate::common::ExternalEquip;
use crate::common::ExternalEquipBase;
use crate::common::UpdateLevel;
use crate::common::equip_activate;
use crate::common::equipment_archetype_as;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct CloakingDeviceEquip {
    pub this: Weak<Self>,
    pub base: AttachedEquipBase,
    pub timer: Cell<f32>,
    pub cloaking: Cell<bool>,
    pub cloaked: Cell<bool>,
}

impl CloakingDeviceEquip {
    pub fn new(
        owner: &Rc<dyn EquippedObject>,
        id: u16,
        archetype: &Rc<ArchetypeCloakingDevice>,
        temporary: bool,
    ) -> Rc<Self> {
        let equipment: Rc<dyn ArchetypeEquipment> = archetype.clone();
        let base =
            AttachedEquipBase::new(EquipType::CloakingDevice, owner, id, &equipment, temporary);
        let value = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            timer: Cell::new(0.0),
            cloaking: Cell::new(false),
            cloaked: Cell::new(false),
        });
        value.activate_own(true);
        value
            .timer
            .set(value.cloaking_device_archetype().cloakout_time.get());
        value
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn cloaking_device_archetype(&self) -> Rc<ArchetypeCloakingDevice> {
        equipment_archetype_as::<ArchetypeCloakingDevice>(&self.equip_base().archetype)
    }
    pub fn cloak_percent(&self) -> f32 {
        if self.cloaking.get() == self.cloaked.get() {
            return if self.cloaked.get() { 1.0 } else { 0.0 };
        }
        if self.cloaking.get() {
            let cloak_out_time = self.cloaking_device_archetype().cloakout_time.get();
            let mut percent = 1.0;
            if cloak_out_time as f64 > 0.001 {
                percent = self.timer.get() / cloak_out_time;
            }
            return percent;
        }
        let cloak_in_time = self.cloaking_device_archetype().cloakin_time.get();
        let mut uncloaked_percent: f32 = 0.0;
        if cloak_in_time as f64 > 0.001 {
            uncloaked_percent = self.timer.get() / cloak_in_time;
        }
        (1.0 - uncloaked_percent as f64) as f32
    }
    fn activate_own(&self, activate: bool) -> bool {
        if self.is_active() == activate {
            return activate;
        }
        let result = equip_activate(self, activate);
        let active = self.equip_base().active.get();
        if self.cloaking.get() != active {
            if self.cloaking.get() == self.cloaked.get() {
                self.cloaking.set(active);
                self.timer.set(0.0);
            } else {
                let percent = self.cloak_percent();
                if self.cloaking.get() {
                    self.timer.set(
                        ((1.0 - percent as f64)
                            * self.cloaking_device_archetype().cloakin_time.get() as f64)
                            as f32,
                    );
                } else {
                    self.timer
                        .set(percent * self.cloaking_device_archetype().cloakout_time.get());
                }
                self.cloaking.set(active);
            }
        }
        result
    }
}

impl Equip for CloakingDeviceEquip {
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
        crate::common::external_equip_destroy(self);
        crate::common::attached_equip_destruct(self);
    }
    fn update(&self, delta: f32, level: UpdateLevel) -> bool {
        if !self.is_destroyed() && self.cloaking.get() != self.cloaked.get() {
            let duration = if self.cloaking.get() {
                self.cloaking_device_archetype().cloakout_time.get()
            } else {
                self.cloaking_device_archetype().cloakin_time.get()
            };
            self.timer.set(self.timer.get() + delta);
            if self.timer.get() > duration {
                self.cloaked.set(self.cloaking.get());
                self.timer.set(0.0);
            }
            if let Some(owner) = self.equip_base().owner.as_ref().and_then(Weak::upgrade) {
                owner
                    .equipped_object_base()
                    .cloak_percentage
                    .set(self.cloak_percent());
            }
        }
        crate::common::attached_equip_update(self, delta, level)
    }
    fn get_equipment_item(&self, item: &Rc<EquipmentItem>) -> bool {
        crate::common::external_equip_get_equipment_item(self, item)
    }
    fn activate(&self, activate: bool) -> bool {
        self.activate_own(activate)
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

impl ExternalEquip for CloakingDeviceEquip {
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

impl AttachedEquip for CloakingDeviceEquip {
    fn attached_equip_base(&self) -> &AttachedEquipBase {
        &self.base
    }
    fn attached_equip_rc(&self) -> Rc<dyn AttachedEquip> {
        self.rc()
    }
}
