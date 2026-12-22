use crate::common::ArchetypeEquipment;
use crate::common::ArchetypeShieldGenerator;
use crate::common::AttachedEquip;
use crate::common::AttachedEquipBase;
use crate::common::Equip;
use crate::common::EquipBase;
use crate::common::EquipType;
use crate::common::EquipmentItem;
use crate::common::EquippedObject;
use crate::common::ExternalEquip;
use crate::common::ExternalEquipBase;
use crate::common::ShieldEquip;
use crate::common::Timing;
use crate::common::UpdateLevel;
use crate::common::equip_is_functioning;
use crate::common::equipment_archetype_as;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ShieldGeneratorEquip {
    pub this: Weak<Self>,
    pub base: AttachedEquipBase,
    pub shield: RefCell<Option<Rc<ShieldEquip>>>,
    pub last_update_time: Cell<f64>,
}

impl ShieldGeneratorEquip {
    pub fn new(
        owner: &Rc<dyn EquippedObject>,
        id: u16,
        archetype: &Rc<ArchetypeShieldGenerator>,
        temporary: bool,
    ) -> Rc<Self> {
        let equipment: Rc<dyn ArchetypeEquipment> = archetype.clone();
        let base =
            AttachedEquipBase::new(EquipType::ShieldGenerator, owner, id, &equipment, temporary);
        let value = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            shield: RefCell::new(None),
            last_update_time: Cell::new(Timing::get_global_time()),
        });
        value.activate(true);
        value
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn is_linked(&self) -> bool {
        self.shield.borrow().is_some()
    }
    pub fn shield_generator_archetype(&self) -> Rc<ArchetypeShieldGenerator> {
        equipment_archetype_as::<ArchetypeShieldGenerator>(&self.equip_base().archetype)
    }
    pub fn cast_equip_2(equip: Option<&Rc<dyn Equip>>) -> Option<Rc<ShieldGeneratorEquip>> {
        if let Some(equip) = equip.filter(|equip| equip.get_type() == EquipType::ShieldGenerator) {
            return Some(
                equip
                    .downcast::<ShieldGeneratorEquip>()
                    .expect("The equipment is not a shield generator."),
            );
        }
        None
    }
    pub fn link_shield(&self, linked: Rc<ShieldEquip>) {
        *self.shield.borrow_mut() = Some(linked.clone());
        linked.add_generator(&self.rc());
    }
    pub fn unlink_shield(&self) {
        let shield = self.shield.borrow().clone();
        if let Some(shield) = shield {
            shield.remove_generator(Some(&self.rc()));
            *self.shield.borrow_mut() = None;
        }
    }
}

impl Equip for ShieldGeneratorEquip {
    fn equip_base(&self) -> &EquipBase {
        &self.base.base.base
    }
    fn equip_rc(&self) -> Rc<dyn Equip> {
        self.rc()
    }
    fn is_destroyed(&self) -> bool {
        crate::common::external_equip_is_destroyed(self)
    }
    fn is_functioning(&self) -> bool {
        equip_is_functioning(self) && self.is_linked()
    }
    fn destruct(&self) {
        self.destroy();
        crate::common::attached_equip_destruct(self);
    }
    fn update(&self, _delta: f32, level: UpdateLevel) -> bool {
        let delta = (Timing::get_global_time() - self.last_update_time.get()) as f32;
        self.last_update_time.set(Timing::get_global_time());
        let shield = self.shield.borrow().clone();
        if let Some(shield) = shield.filter(|_| self.is_functioning()) {
            let charging = shield.get_relative_health() < 1.0;
            let mut power = delta * self.shield_generator_archetype().constant_power_draw.get();
            if charging {
                power += delta * self.shield_generator_archetype().rebuild_power_draw.get();
            }
            let owner = self.get_owner();
            let available = owner.equipped_object_base().power.get();
            if power <= available {
                owner.equipped_object_base().power.set(available - power);
                if charging {
                    shield.set_hit_points(
                        shield.get_hit_points()
                            + delta * self.shield_generator_archetype().regeneration_rate.get(),
                    );
                }
            }
        }
        crate::common::attached_equip_update(self, delta, level)
    }
    fn get_equipment_item(&self, item: &Rc<EquipmentItem>) -> bool {
        crate::common::external_equip_get_equipment_item(self, item)
    }
    fn destroy(&self) {
        self.unlink_shield();
        crate::common::external_equip_destroy(self);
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

impl ExternalEquip for ShieldGeneratorEquip {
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

impl AttachedEquip for ShieldGeneratorEquip {
    fn attached_equip_base(&self) -> &AttachedEquipBase {
        &self.base
    }
    fn attached_equip_rc(&self) -> Rc<dyn AttachedEquip> {
        self.rc()
    }
}
